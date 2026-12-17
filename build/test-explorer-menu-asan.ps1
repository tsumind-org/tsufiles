<#
.SYNOPSIS
  Thử DLL menu File Explorer (C) dưới AddressSanitizer: dịch tests/TsuFiles.ExplorerMenu.Asan bằng MSVC rồi chạy.

.DESCRIPTION
  DLL phát hành vẫn do build/build-explorer-menu.ps1 dịch bằng Zig; bản ở đây chỉ để tìm lỗi bộ nhớ. Cần Visual Studio (hoặc Build
  Tools) có C++ và thành phần "C++ AddressSanitizer" - runner windows-latest của GitHub có sẵn. Không mở TsuFiles.exe, không
  đọc dữ liệu người dùng: chương trình thử thay các hàm đó bằng hàm giả.

.EXAMPLE
  pwsh build/test-explorer-menu-asan.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$out = Join-Path $PSScriptRoot '.cache\explorer-menu-asan'
New-Item -ItemType Directory -Force -Path $out | Out-Null

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path $vswhere)) { throw 'Không thấy Visual Studio (vswhere.exe).' }
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'Visual Studio không có bộ công cụ C++ x64.' }

# Lấy môi trường của vcvars64.bat: cl.exe, SDK và thư viện chạy của AddressSanitizer (nằm cạnh cl.exe, phải có trên PATH).
$before = $env:PATH
& $env:ComSpec /d /s /c "`"$vs\VC\Auxiliary\Build\vcvars64.bat`" >nul && set" | ForEach-Object {
    $name, $value = $_ -split '=', 2
    if ($name -in 'PATH', 'INCLUDE', 'LIB', 'LIBPATH') { Set-Item "env:$name" $value }
}
if ($env:PATH -eq $before) { throw 'vcvars64.bat không đặt được môi trường.' }

$exe = Join-Path $out 'ExplorerMenuAsan.exe'
Remove-Item $exe -ErrorAction SilentlyContinue
& cl.exe /nologo /std:c11 /utf-8 /W4 /WX /Od /Zi /MT /fsanitize=address `
    "/Fo$out\" "/Fd$out\" "/Fe$exe" (Join-Path $root 'tests\TsuFiles.ExplorerMenu.Asan\ExplorerMenuAsan.c') `
    /link /incremental:no kernel32.lib user32.lib ole32.lib shell32.lib shlwapi.lib uuid.lib
if ($LASTEXITCODE -ne 0) { throw "cl.exe lỗi, mã $LASTEXITCODE (nếu báo thiếu /fsanitize hoặc clang_rt.asan: cài thành phần 'C++ AddressSanitizer' của Visual Studio)" }

# Tràn bộ nhớ có chủ ý phải bị chặn; không chặn nghĩa là bản dịch không có AddressSanitizer và lượt thử bên dưới vô nghĩa.
$PSNativeCommandUseErrorActionPreference = $false
$report = (& $exe --tran-co-chu-y 2>&1 | Out-String)
if ($LASTEXITCODE -eq 0 -or $report -notmatch 'AddressSanitizer: heap-buffer-overflow') {
    throw "AddressSanitizer không hoạt động (mã $LASTEXITCODE): $report"
}

& $exe
if ($LASTEXITCODE -ne 0) { throw "Menu Explorer có lỗi dưới AddressSanitizer, mã $LASTEXITCODE" }
