<#
.SYNOPSIS
  Thử thật trình cài đặt trên máy Windows dùng một lần (runner GitHub Actions): cập nhật từ bản đã phát hành rồi app tự mở
  lại (HD-0214), gỡ bản theo người dùng, gỡ bản theo máy (LO-0040), bản theo máy ngoài Program Files (SEC-GO), liên kết đặt sẵn và DLL của Setup (SEC-UP). Khác build-installer.ps1 -CheckOnly (sandbox, app giả):
  ở đây là registry, thư mục và tiến trình thật.

.DESCRIPTION
  CHỈ chạy trên runner: script cài và gỡ TsuFiles thật, nên từ chối khi không phải runner của GitHub.

.PARAMETER Previous
  Bộ cài của bản đã phát hành gần nhất (N-1).

.PARAMETER Setup
  Bộ cài vừa dựng từ mã nguồn, số phiên bản cao hơn N-1.

.PARAMETER Version
  Phiên bản của -Setup.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Previous,
    [Parameter(Mandatory)][string]$Setup,
    [Parameter(Mandatory)][string]$Version,
    [string]$Logs = (Join-Path $PWD 'nhat-ky-cai-dat')
)

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Script này cài và gỡ TsuFiles thật: chỉ chạy trên runner dùng một lần của GitHub.' }
New-Item -ItemType Directory -Force -Path $Logs | Out-Null

$perUser = Join-Path $env:LOCALAPPDATA 'Programs\TsuMIND\TsuFiles'
$data = Join-Path $env:APPDATA 'TsuMIND\TsuFiles'
# UpdateService.InstallerArguments của mã hiện tại. Updater 26.12.1401 chưa biết /RELAUNCH: nó chạy đúng $quiet, app được mở
# lại vì Setup đã đóng app đang chạy (UpdateRelaunch.Plan).
$updater = '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/RELAUNCH'
$quiet = '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART'

function Confirm-That([bool]$ok, [string]$what) {
    if (-not $ok) { throw "TRƯỢT: $what" }
    Write-Host "ĐẠT: $what"
}

function Invoke-Program([string]$exe, [string[]]$arguments, [string]$log) {
    $process = Start-Process -FilePath $exe -ArgumentList ($arguments + "/LOG=`"$(Join-Path $Logs $log)`"") -PassThru
    if (-not $process.WaitForExit(300000)) { throw "$(Split-Path $exe -Leaf) không kết thúc sau 5 phút ($log)" }
    if ($process.ExitCode -ne 0) { throw "$(Split-Path $exe -Leaf) thoát mã $($process.ExitCode) ($log)" }
}

function Get-App { @(Get-CimInstance Win32_Process -Filter "Name = 'TsuFiles.exe'") }

function Wait-Until([scriptblock]$condition, [int]$seconds) {
    $until = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $until) {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 500
    }
    return [bool](& $condition)
}

function Stop-App {
    Get-App | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    if (-not (Wait-Until { (Get-App).Count -eq 0 } 20)) { throw 'TsuFiles không đóng' }
}

function Get-UninstallEntry([string]$hive) {
    Get-ChildItem "$hive`:\Software\Microsoft\Windows\CurrentVersion\Uninstall" -ErrorAction SilentlyContinue |
        Where-Object PSChildName -like '*C8686E06-8327-40A2-B0F7-3DEDD61D9248*'
}

Write-Host '== 1. Cập nhật từ bản đã phát hành: app tự mở lại (HD-0214)'
Invoke-Program $Previous $quiet '1-cai-ban-truoc.log'
$app = Join-Path $perUser 'TsuFiles.exe'
Confirm-That (Test-Path $app) 'bản trước cài theo người dùng'
Stop-App
Start-Process $app
Confirm-That (Wait-Until { (Get-App).Count -ge 1 } 60) 'bản trước mở được'
Start-Sleep -Seconds 15
# Trạng thái updater của app ghi ngay trước khi chạy Setup (UpdateResume): đang mở cửa sổ ở trang Công cụ chuyển đổi
# (khoá và thứ tự trang: MainWindowViewModel.Items).
New-Item -ItemType Directory -Force -Path $data | Out-Null
$resume = Join-Path $data 'update-resume.json'
@{ v = 1; page = 'engines'; shown = $true; at = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() } | ConvertTo-Json -Compress | Set-Content $resume -Encoding utf8NoBOM
$before = @(Get-ChildItem $data -File | Where-Object Name -ne 'update-resume.json' | ForEach-Object Name)
Confirm-That ($before.Count -gt 0) "bản trước đã ghi dữ liệu người dùng ($($before -join ', '))"
$mark = Join-Path $data 'moc-thu-cai-dat.txt'
$content = [Guid]::NewGuid().ToString()
Set-Content $mark $content -NoNewline
Invoke-Program $Setup $quiet '2-cap-nhat.log'
Confirm-That (Wait-Until { (Get-App).Count -ge 1 } 60) 'app tự mở lại sau cập nhật'
Start-Sleep -Seconds 15
$running = Get-App
$running | ForEach-Object { Write-Host "   $($_.CommandLine)" }
Confirm-That ($running.Count -eq 1) 'đúng một tiến trình TsuFiles'
Confirm-That ($running[0].CommandLine -match '--whats-new') 'Setup mở app với --whats-new'
Confirm-That ((Get-Item $app).VersionInfo.ProductVersion -like "$Version*") "app đang chạy là bản $Version"
Confirm-That (-not (Test-Path $resume)) 'app đã đọc trạng thái cần khôi phục (dùng đúng một lần)'
Confirm-That ((Get-Process -Id $running[0].ProcessId).MainWindowHandle -ne 0) 'cửa sổ chính mở lại'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$window = [System.Windows.Automation.AutomationElement]::FromHandle((Get-Process -Id $running[0].ProcessId).MainWindowHandle)
$isItem = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)
$selected = @(foreach ($item in $window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $isItem)) {
        $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected
    })
Write-Host "   Trang đang chọn: thứ $([Array]::IndexOf($selected, $true) + 1) trong $($selected.Count)"
Confirm-That ($selected.Count -ge 4 -and [Array]::IndexOf($selected, $true) -eq 2) 'mở lại đúng trang Công cụ chuyển đổi'
Confirm-That (@($before | Where-Object { -not (Test-Path (Join-Path $data $_)) }).Count -eq 0 -and (Get-Content $mark -Raw) -ceq $content) 'các tệp dữ liệu vẫn còn, tệp mốc không đổi nội dung'
try {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = New-Object System.Drawing.Bitmap $screen.Width, $screen.Height
    [System.Drawing.Graphics]::FromImage($picture).CopyFromScreen(0, 0, 0, 0, $picture.Size)
    $picture.Save((Join-Path $Logs 'sau-cap-nhat.png'))
}
catch { Write-Host "Không chụp được màn hình: $_" }

Write-Host '== 2. Người dùng tự chạy Setup ngầm khi app đang tắt: không bật app'
Stop-App
Invoke-Program $Setup $quiet '3-cai-lai-ngam.log'
Start-Sleep -Seconds 10
Confirm-That ((Get-App).Count -eq 0) 'app vẫn tắt'
Write-Host '== 2b. Updater của app chạy Setup (/RELAUNCH), app đã tắt: app được mở'
Invoke-Program $Setup $updater '3b-relaunch.log'
Confirm-That (Wait-Until { (Get-App).Count -eq 1 } 60) 'cờ /RELAUNCH mở app'
Stop-App

Write-Host '== 3. Gỡ bản theo người dùng'
Invoke-Program (Join-Path $perUser 'uninstall.exe') $quiet '4-go-theo-nguoi-dung.log'
Confirm-That (Wait-Until { -not (Test-Path $perUser) } 60) 'thư mục cài đã xoá'
Confirm-That ($null -eq (Get-UninstallEntry 'HKCU')) 'mục gỡ cài đặt (HKCU) đã xoá'
Confirm-That ((Get-Content $mark -Raw) -ceq $content) 'dữ liệu người dùng được giữ khi gỡ ngầm'

Write-Host '== 4. Cài rồi gỡ bản theo máy (LO-0040)'
Invoke-Program $Setup ($quiet + '/ALLUSERS') '5-cai-theo-may.log'
Stop-App
$entry = Get-UninstallEntry 'HKLM'
Confirm-That ($null -ne $entry) 'bản theo máy có mục gỡ cài đặt ở HKLM'
$machine = [IO.Path]::TrimEndingDirectorySeparator($entry.GetValue('InstallLocation'))
Confirm-That ($machine.StartsWith($env:ProgramFiles, [StringComparison]::OrdinalIgnoreCase)) "cài trong Program Files ($machine)"
$log = Join-Path $Logs '6-go-theo-may.log'
$process = Start-Process (Join-Path $machine 'uninstall.exe') -ArgumentList ($quiet + "/LOG=`"$log`"") -PassThru
# Bản sao chạy từ đây: chỉ quản trị ghi được, không nằm trong %TEMP%.
$writable = $null
$copies = 0
while (-not $process.HasExited) {
    $folders = @(Get-ChildItem $env:ProgramData -Directory -Filter 'TsuFiles-Uninstall-*' -ErrorAction SilentlyContinue)
    foreach ($copy in $folders + @($folders | ForEach-Object { Get-Item (Join-Path $_.FullName 'uninstall.exe') -ErrorAction SilentlyContinue })) {
        try { $acl = Get-Acl -LiteralPath $copy.FullName } catch { continue }
        $copies++
        $others = $acl.Access | Where-Object {
            $_.AccessControlType -eq 'Allow' -and ($_.FileSystemRights -band [System.Security.AccessControl.FileSystemRights]'WriteData, AppendData, WriteAttributes, WriteExtendedAttributes, Delete, DeleteSubdirectoriesAndFiles, ChangePermissions, TakeOwnership') -and
            $_.IdentityReference.Translate([System.Security.Principal.SecurityIdentifier]).Value -notin 'S-1-5-18', 'S-1-5-32-544'
        }
        if ($others) { $writable = "$($copy.FullName): $($others.IdentityReference -join ', ')" }
    }
    Start-Sleep -Milliseconds 100
}
Confirm-That ($process.ExitCode -eq 0) 'trình gỡ thoát mã 0'
Confirm-That ($copies -gt 0 -and (Select-String -Path $log -SimpleMatch "Continuing from $(Join-Path $env:ProgramData 'TsuFiles-Uninstall-')" -Quiet)) 'trình gỡ chạy từ bản sao trong %ProgramData%'
Confirm-That ($null -eq $writable) "chỉ quản trị ghi được vào thư mục và tệp bản sao $writable"
Confirm-That (@(Get-ChildItem $env:TEMP -Directory -Filter 'TsuFiles-Uninstall-*').Count -eq 0) 'không có bản sao trong %TEMP%'
Confirm-That (Wait-Until { -not (Test-Path $machine) } 60) 'thư mục cài theo máy đã xoá'
Confirm-That ($null -eq (Get-UninstallEntry 'HKLM')) 'mục gỡ cài đặt (HKLM) đã xoá'
Confirm-That (Wait-Until { @(Get-ChildItem $env:ProgramData -Directory -Filter 'TsuFiles-Uninstall-*').Count -eq 0 } 60) 'bản sao trong %ProgramData% đã tự xoá'

Write-Host '== 5. Bản theo máy ngoài Program Files: chỉ quản trị sửa được (SEC-GO)'
$writeRights = [System.Security.AccessControl.FileSystemRights]'WriteData, AppendData, WriteAttributes, WriteExtendedAttributes, Delete, DeleteSubdirectoriesAndFiles, ChangePermissions, TakeOwnership'
function Get-OtherWriter([string]$path) {
    (Get-Acl -LiteralPath $path).Access | Where-Object {
        $_.AccessControlType -eq 'Allow' -and ($_.FileSystemRights -band $writeRights) -and
        $_.IdentityReference.Translate([System.Security.Principal.SecurityIdentifier]).Value -notin 'S-1-5-18', 'S-1-5-32-544'
    }
}
# Thư mục cha ai cũng sửa được: từ chối, không để lại gì.
$open = Join-Path $env:SystemDrive 'TsuFiles-Thu-Mo'
New-Item -ItemType Directory -Force -Path $open | Out-Null
icacls $open /grant '*S-1-5-11:(OI)(CI)M' | Out-Null
$process = Start-Process $Setup -ArgumentList ($quiet + '/ALLUSERS' + "/DIR=`"$open\TsuFiles`"" + "/LOG=`"$(Join-Path $Logs '7-thu-muc-mo.log')`"") -PassThru
if (-not $process.WaitForExit(300000)) { throw 'Setup không kết thúc' }
Confirm-That ($process.ExitCode -ne 0) "Setup từ chối thư mục mà tài khoản thường sửa được (mã $($process.ExitCode))"
Confirm-That (-not (Test-Path "$open\TsuFiles") -and $null -eq (Get-UninstallEntry 'HKLM')) 'không cài gì vào đó'
# Thư mục mới ngay dưới ổ đĩa: tạo với quyền hạn chế, cả thư mục cha mới. Không có /LOG: nhật ký nằm ở thư mục chỉ quản trị ghi.
$parent = Join-Path $env:SystemDrive 'TsuFiles-Thu-Kin'
$own = Join-Path $parent 'TsuFiles'
$logsBefore = @(Get-ChildItem $env:ProgramData -Directory -Filter 'TsuFiles-Log-*').Count
$process = Start-Process $Setup -ArgumentList ($quiet + '/ALLUSERS' + '/NOLAUNCH' + "/DIR=`"$own`"") -PassThru
if (-not $process.WaitForExit(300000)) { throw 'Setup không kết thúc' }
$newLogs = @(Get-ChildItem $env:ProgramData -Directory -Filter 'TsuFiles-Log-*')
Get-ChildItem $newLogs.FullName -File -ErrorAction SilentlyContinue | Copy-Item -Destination $Logs
Confirm-That ($process.ExitCode -eq 0) "Setup cài vào $own"
Confirm-That ($newLogs.Count -eq $logsBefore + 1 -and $null -eq ($newLogs | ForEach-Object { Get-OtherWriter $_.FullName })) 'nhật ký của Setup nâng quyền nằm ở thư mục chỉ quản trị ghi được'
foreach ($path in $parent, $own, (Join-Path $own 'TsuFiles.exe'), (Join-Path $own 'uninstall.exe')) {
    Confirm-That ($null -eq (Get-OtherWriter $path)) "chỉ quản trị sửa được $path"
}
# Bản cũ nằm ở thư mục ai cũng sửa được: cập nhật không bị chặn và siết quyền thư mục cài.
icacls $own /grant '*S-1-5-11:(OI)(CI)M' | Out-Null
Confirm-That ($null -ne (Get-OtherWriter $own)) 'nới quyền thư mục cài để thử'
Invoke-Program $Setup ($quiet + '/NOLAUNCH') '8-cap-nhat-siet-quyen.log'
Confirm-That ($null -eq (Get-OtherWriter $own) -and $null -eq (Get-OtherWriter (Join-Path $own 'uninstall.exe'))) 'bản cập nhật siết lại quyền thư mục cài'
Invoke-Program (Join-Path $own 'uninstall.exe') $quiet '9-go-thu-muc-rieng.log'
Confirm-That (Wait-Until { -not (Test-Path $own) } 60) 'thư mục cài riêng đã xoá'
# Nhật ký do Setup không nâng quyền giao lại (/USERLOG): ghi dưới quyền người đang đăng nhập (tiến trình của màn hình Explorer).
$userLog = Join-Path $env:TEMP "TsuFiles-Thu-$([Guid]::NewGuid()).log"
$process = Start-Process $Setup -ArgumentList ($quiet + '/CURRENTUSER' + '/NOLAUNCH' + "/LOG=`"$userLog`"" + '/USERLOG') -PassThru
if (-not $process.WaitForExit(300000)) { throw 'Setup không kết thúc' }
Confirm-That ($process.ExitCode -eq 0) 'Setup chạy xong với /USERLOG'
if (Get-Process explorer -ErrorAction SilentlyContinue) {
    Confirm-That ((Test-Path $userLog) -and (Select-String -Path $userLog -SimpleMatch 'Exit code 0' -Quiet)) 'nhật ký /USERLOG ghi được vào thư mục người dùng'
    Copy-Item $userLog (Join-Path $Logs '10-userlog.log')
}
else { Confirm-That (-not (Test-Path $userLog)) 'không có người đăng nhập: không ghi vào thư mục người dùng' }
Invoke-Program (Join-Path $perUser 'uninstall.exe') $quiet '11-go-sau-userlog.log'

Write-Host '== 6. Setup nâng quyền: không xoá xuyên junction, không nạp DLL từ thư mục người dùng (SEC-UP)'
# /SILENT mở cửa sổ tiến trình nên Setup phải nạp Skia/HarfBuzz; /VERYSILENT thì không.
$window = '/SILENT', '/SUPPRESSMSGBOXES', '/NORESTART'
$target = Join-Path $env:SystemDrive 'TsuFiles-Thu-Moc'
$canary = Join-Path $target 'moc.txt'
New-Item -ItemType Directory -Force -Path $target | Out-Null
Set-Content $canary 'con' -NoNewline
$old = Join-Path $env:LOCALAPPDATA 'Filee'  # TMNC-EXCEPTION: thư mục Velopack của bản 1.1 dự án gốc (GHSA-x2fp)
New-Item -ItemType Directory -Force -Path (Join-Path $old 'current') | Out-Null
Set-Content (Join-Path $old 'Update.exe') 'gia' -NoNewline
New-Item -ItemType Junction -Path (Join-Path $old 'current\lien-ket') -Target $target | Out-Null
$unpacked = Join-Path $env:TEMP '.net'
Remove-Item $unpacked -Recurse -Force -ErrorAction SilentlyContinue
function Invoke-Watched([string]$exe, [string[]]$arguments, [string]$log) {
    $process = Start-Process $exe -ArgumentList ($arguments + "/LOG=`"$(Join-Path $Logs $log)`"") -PassThru
    $seen = 0
    $until = (Get-Date).AddMinutes(5)
    while (-not $process.HasExited) {
        if ((Get-Date) -gt $until) { throw "$(Split-Path $exe -Leaf) không kết thúc sau 5 phút ($log)" }
        foreach ($folder in @(Get-ChildItem $env:ProgramData -Directory -Filter 'TsuFiles-Native-*' -ErrorAction SilentlyContinue)) {
            foreach ($item in @($folder) + @(Get-ChildItem $folder.FullName -ErrorAction SilentlyContinue)) {
                try { $other = Get-OtherWriter $item.FullName } catch { continue }
                $seen++
                if ($other) { throw "TRƯỢT: tài khoản thường sửa được $($item.FullName)" }
            }
        }
        Start-Sleep -Milliseconds 100
    }
    Confirm-That ($process.ExitCode -eq 0) "$(Split-Path $exe -Leaf) thoát mã 0 ($log)"
    Confirm-That ($seen -gt 0 -and (Select-String -Path (Join-Path $Logs $log) -SimpleMatch "Native libraries in $(Join-Path $env:ProgramData 'TsuFiles-Native-')" -Quiet)) 'DLL đồ hoạ nằm ở thư mục chỉ quản trị ghi được'
}
Invoke-Watched $Setup ($window + '/ALLUSERS' + '/NOLAUNCH') '12-cai-co-junction.log'
Confirm-That ((Test-Path $canary) -and (Get-Content $canary -Raw) -ceq 'con') 'tệp sau junction còn nguyên'
Confirm-That (-not (Test-Path (Join-Path $old 'current')) -and -not (Test-Path (Join-Path $old 'Update.exe'))) 'bản đời cũ đã dọn, junction chỉ mất chính nó'
$machine = [IO.Path]::TrimEndingDirectorySeparator((Get-UninstallEntry 'HKLM').GetValue('InstallLocation'))
Invoke-Watched (Join-Path $machine 'uninstall.exe') $window '13-go-co-cua-so.log'
Confirm-That (Wait-Until { -not (Test-Path $machine) } 60) 'thư mục cài đã xoá'
Confirm-That (-not (Test-Path $unpacked)) '.NET không giải nén gì ra %TEMP%\.net'
Confirm-That (Wait-Until { @(Get-ChildItem $env:ProgramData -Directory -Filter 'TsuFiles-Native-*').Count -eq 0 } 60) 'thư mục DLL đã tự xoá'

$os = Get-CimInstance Win32_OperatingSystem
Write-Host "THỬ THẬT ĐẠT: $(Get-Date -Format 'dd/MM/yyyy') - $($os.Caption) $($os.Version)"
