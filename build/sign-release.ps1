<#
.SYNOPSIS
  Signs a release's Windows files and adds them to its draft on GitHub: run on a PC signed in to SimplySign Desktop
  once the release workflow of the tag has finished.

.DESCRIPTION
  The release workflow tests and builds the tag, keeps the unsigned Windows build (artifact windows-unsigned: the
  publish folder and the Setup program) and drafts the release with the Linux and macOS packages. This script:

  1. downloads that build, exactly as it was tested;
  2. checks out the tag in a worktree and runs its build-installer.ps1 with -CertificateThumbprint, which signs the
     unsigned programs and the Setup program, packs Setup.exe, signs it, zips the portable copy and writes the
     SHA-256 sums;
  3. installs the signed Setup into a sandbox (nothing on the PC is touched) and checks that TsuFiles.exe and
     uninstall.exe come out signed, then uninstalls it;
  4. signs every SHA256SUMS file of the release (Windows, and the Linux and macOS ones from the draft) with TsuFiles's
     update key (build/sign-checksums.ps1, -UpdateKey), which writes a .sig file next to each;
  5. uploads tsudev-files-<version>-win-Setup.exe, the portable zip, tsudev-files-<version>-SHA256SUMS.txt and the .sig files to
     the draft;
  6. (TsuFiles has no download mirror: the upstream copy to its own R2 bucket was removed; the Microsoft Store needs a
     non-redirecting URL for Setup.exe, which is to be decided when a Store listing is made);
  7. with -Publish, publishes the release.

  When the tag's Directory.Build.props carries an update key (TsuFilesUpdatePublicKey), its builds refuse an update
  without signed checksums: the script then stops early without -UpdateKey, checks that the private key belongs to
  that public key, and doesn't publish while a SHA256SUMS file on the draft has no .sig next to it.

  Needs gh (signed in), git and the .NET SDK. Output: build/.cache/release-<version>/out.

.EXAMPLE
  pwsh build/sign-release.ps1 -Version 2.1.0 -CertificateThumbprint <sha1> -UpdateKey D:\keys\tsufiles-update.pem
  pwsh build/sign-release.ps1 -Version 2.1.0 -Publish
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Version,
    # Defaults to $env:TSUFILES_SIGNING_CERT (see sign-windows.ps1).
    [string]$CertificateThumbprint = $env:TSUFILES_SIGNING_CERT,
    # The private update key (build/new-update-key.ps1). Defaults to $env:TSUFILES_UPDATE_KEY (the path, not the key).
    [string]$UpdateKey = $env:TSUFILES_UPDATE_KEY,
    [switch]$Publish,
    # No effect, kept so that older release commands still run: TsuFiles has no download mirror.
    [switch]$NoMirror
)

$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Windows releases are signed on Windows.' }
if (-not $CertificateThumbprint) { throw 'Pass -CertificateThumbprint or set TSUFILES_SIGNING_CERT.' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Version = $Version.TrimStart('v')
$tag = "v$Version"

function Invoke-Checked([string]$what, [scriptblock]$command) {
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what failed with exit code $LASTEXITCODE" }
}

# The draft and the run that made it.
$release = gh release view $tag --json isDraft | ConvertFrom-Json
if (-not $release.isDraft) { throw "$tag is already published." }
$run = gh run list --workflow release.yml --branch $tag --limit 1 --json databaseId,status,conclusion | ConvertFrom-Json | Select-Object -First 1
if (-not $run) { throw "No release workflow run for $tag." }
if ($run.status -ne 'completed' -or $run.conclusion -ne 'success') { throw "The release run $($run.databaseId) is $($run.status) ($($run.conclusion))." }

# The update key the tag's builds carry: their updater refuses checksum files that aren't signed with it.
Invoke-Checked 'git fetch' { git -C $root fetch --quiet origin "refs/tags/${tag}:refs/tags/$tag" }
$props = [xml](git -C $root show "${tag}:Directory.Build.props" | Out-String)
$publicKey = @($props.Project.PropertyGroup | ForEach-Object { $_.TsuFilesUpdatePublicKey } | Where-Object { $_ -is [string] -and $_.Trim() }) |
    Select-Object -First 1
if ($publicKey -and -not $UpdateKey) {
    throw "$tag carries an update key (TsuFilesUpdatePublicKey): pass -UpdateKey <private key file> or set TSUFILES_UPDATE_KEY."
}
if ($UpdateKey -and -not (Test-Path -LiteralPath $UpdateKey -PathType Leaf)) { throw "No private update key at $UpdateKey." }

$work = Join-Path $PSScriptRoot ".cache\release-$Version"
$source = Join-Path $work 'source'
if (Test-Path $source) { Invoke-Checked 'git worktree remove' { git -C $root worktree remove --force $source } }
Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $work | Out-Null

Write-Host "download the unsigned build of run $($run.databaseId)"
Invoke-Checked 'gh run download' { gh run download $run.databaseId --name windows-unsigned --dir (Join-Path $work 'unsigned') }

Invoke-Checked 'git worktree add' { git -C $root worktree add --detach $source $tag }
try {
    $out = Join-Path $work 'out'
    & (Join-Path $source 'build\build-installer.ps1') -Version $Version -Portable -OutputDir $out `
        -PublishDir (Join-Path $work 'unsigned\app') -SetupProgram (Join-Path $work 'unsigned\TsuFiles.Setup.exe') `
        -CertificateThumbprint $CertificateThumbprint
}
finally {
    git -C $root worktree remove --force $source
}

# TsuFiles: tệp phát hành mang tên hiển thị (ForkDefaults.ReleaseFilePrefix).
$setup = Join-Path $out "tsudev-files-$Version-win-Setup.exe"
# REL1 R0: cùng bộ tên khuôn mới mà build-installer.ps1 chép ra (src/TsuFiles.Core/ReleaseNames.cs).
$files = @($setup, (Join-Path $out "tsudev-files-$Version-win-Portable.zip"), (Join-Path $out "tsudev-files-$Version-SHA256SUMS.txt"),
    (Join-Path $out "tsufiles_$($Version)_windows-x64-setup.exe"), (Join-Path $out "tsufiles_$($Version)_windows-x64-portable.zip"),
    (Join-Path $out 'SHA256SUMS.txt'))
foreach ($file in $files) { if (-not (Test-Path $file)) { throw "$file was not written." } }

# The signed Setup still finds its payload, and what it installs is signed, the uninstaller too.
$sandbox = Join-Path $work 'sandbox'
function Invoke-Setup([string]$exe) {
    $process = Start-Process -FilePath $exe -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', "/SANDBOX=`"$sandbox`"") -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$(Split-Path $exe -Leaf) failed in the sandbox with exit code $($process.ExitCode) (logs: $sandbox\Temp)" }
}
Write-Host 'install the signed Setup into a sandbox'
Invoke-Setup $setup
$installed = Join-Path $sandbox 'LocalAppData\Programs\TsuMIND\TsuFiles' # Phase CN2a: theo người dùng
foreach ($file in 'TsuFiles.exe', 'tsufiles-cli.exe', 'uninstall.exe', 'engines\rhwp\rhwp.exe') {
    $signature = Get-AuthenticodeSignature (Join-Path $installed $file)
    if ($signature.Status -ne 'Valid') { throw "$file is not signed after installing ($($signature.Status))." }
}
Invoke-Setup (Join-Path $installed 'uninstall.exe')
Remove-Item $sandbox -Recurse -Force -ErrorAction SilentlyContinue

# Every SHA256SUMS file of the release, signed: the Linux and macOS ones the workflow put on the draft, and the new
# Windows one.
$signatures = @()
if ($UpdateKey) {
    $sums = Join-Path $work 'sums'
    New-Item -ItemType Directory -Force -Path $sums | Out-Null
    Invoke-Checked 'gh release download' { gh release download $tag --pattern '*SHA256SUMS.txt' --dir $sums --clobber }
    Copy-Item (Join-Path $out "tsudev-files-$Version-SHA256SUMS.txt"), (Join-Path $out 'SHA256SUMS.txt') $sums -Force
    $signatures = @(& (Join-Path $PSScriptRoot 'sign-checksums.ps1') -Folder $sums -PrivateKeyPath $UpdateKey -PublicKey $publicKey)
}

Write-Host "upload to the draft of $tag"
Invoke-Checked 'gh release upload' { gh release upload $tag @files @signatures --clobber }

# A build with an update key installs nothing whose checksum file isn't signed: don't publish one without.
if ($publicKey) {
    $assets = @((gh release view $tag --json assets | ConvertFrom-Json).assets.name)
    $unsigned = @($assets | Where-Object { $_ -like '*SHA256SUMS.txt' -and "$_.sig" -notin $assets })
    if ($unsigned.Count) { throw "Not signed on the draft of ${tag}: $($unsigned -join ', '). Run again with -UpdateKey." }
}
if ($Publish) {
    # Bản thử (-beta.N/-rc.N) không được thành Latest: updater đọc /releases/latest (VERSIONING.md 2.2).
    $latest = if ($Version -like '*-*') { '--prerelease' } else { '--latest' }
    Invoke-Checked 'gh release edit' { gh release edit $tag --draft=false $latest }
    Write-Host "published $tag"
}
else {
    Write-Host "$tag is still a draft: check it on GitHub, then publish it there or run again with -Publish."
}
