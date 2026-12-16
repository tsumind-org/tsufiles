<#
.SYNOPSIS
  Thử thật cổng "cập nhật để tiếp tục dùng" trên máy Windows dùng một lần (runner GitHub Actions, phiếu HD-0211): cài bản đã
  phát hành CŨ, mở app, modal "Cần cập nhật ứng dụng" phải hiện (bản kê có chữ ký trên tsumind.com báo bản mới hơn), bấm
  "Cập nhật ngay" bằng UI Automation, app phải lên đúng bản mới nhất và không còn modal.

.DESCRIPTION
  Khác test đơn vị VersionGateModalTests (bản kê giả): ở đây là bản kê thật, bộ cài thật, updater thật của bản cũ. CHỈ chạy
  trên runner: script cài TsuFiles thật, nên từ chối khi không phải runner của GitHub. Ảnh chụp màn hình + nhật ký ở -Logs.

.PARAMETER Previous
  Bộ cài của một bản đã phát hành CŨ hơn bản mới nhất.

.PARAMETER Expected
  Phiên bản mới nhất (bản kê đang báo); app phải lên đúng bản này.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Previous,
    [Parameter(Mandatory)][string]$Expected,
    [string]$Logs = (Join-Path $PWD 'nhat-ky-cap-nhat-bat-buoc')
)

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Script này cài TsuFiles thật: chỉ chạy trên runner dùng một lần của GitHub.' }
New-Item -ItemType Directory -Force -Path $Logs | Out-Null
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms

# Chuỗi của modal: Core/Updates/GateSchedule.cs (UpdateRequiredText), giống nhau từ bản 26.12.1201.
$title = 'Cần cập nhật ứng dụng'
$primary = 'Cập nhật ngay'
$perUser = Join-Path $env:LOCALAPPDATA 'Programs\TsuMIND\TsuFiles'
$app = Join-Path $perUser 'TsuFiles.exe'
$data = Join-Path $env:APPDATA 'TsuMIND\TsuFiles'
$root = [System.Windows.Automation.AutomationElement]::RootElement

function Confirm-That([bool]$ok, [string]$what) {
    if (-not $ok) { Save-Screen 'truot'; throw "TRƯỢT: $what" }
    Write-Host "ĐẠT: $what"
}

function Save-Screen([string]$name) {
    try {
        $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bitmap = [System.Drawing.Bitmap]::new($bounds.Width, $bounds.Height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
        $bitmap.Save((Join-Path $Logs "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
        $graphics.Dispose(); $bitmap.Dispose()
    } catch { Write-Host "Không chụp được màn hình ($name): $($_.Exception.Message)" }
}

function Wait-Until([scriptblock]$condition, [int]$seconds) {
    $until = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $until) {
        $value = & $condition
        if ($value) { return $value }
        Start-Sleep -Milliseconds 1000
    }
    return (& $condition)
}

function Get-AppIds { @(Get-Process -Name TsuFiles -ErrorAction SilentlyContinue | ForEach-Object Id) }

# Cửa sổ modal của một tiến trình TsuFiles, tìm theo tên (AutomationProperties.Name = tiêu đề) trong mọi cửa sổ của app.
function Find-Modal {
    foreach ($id in Get-AppIds) {
        $condition = [System.Windows.Automation.AndCondition]::new(
            [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $id),
            [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $title))
        $found = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($found) { return $found }
    }
    return $null
}

# 1. Cài bản cũ (theo người dùng, như mặc định) rồi mở app.
$process = Start-Process -FilePath $Previous -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$(Join-Path $Logs '1-cai-ban-cu.log')`"" -PassThru
if (-not $process.WaitForExit(300000) -or $process.ExitCode -ne 0) { throw "Cài bản cũ lỗi (mã $($process.ExitCode))" }
Get-Process -Name TsuFiles -ErrorAction SilentlyContinue | Stop-Process -Force
$old = (Get-Item $app).VersionInfo.ProductVersion
Confirm-That ($old -notlike "$Expected*") "đã cài bản cũ $old (khác $Expected)"
Start-Process -FilePath $app | Out-Null

# 2. Modal phải hiện (kiểm bản kê khi mở, chờ tối đa 5 giây mạng + thời gian khởi động).
$modal = Wait-Until { Find-Modal } 180
Save-Screen '2-modal-ban-cu'
Confirm-That ($null -ne $modal) "bản $old hiện modal `"$title`""

# 3. Bấm "Cập nhật ngay".
$buttonCondition = [System.Windows.Automation.AndCondition]::new(
    [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button),
    [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $primary))
$button = $modal.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $buttonCondition)
Confirm-That ($null -ne $button) "modal có nút `"$primary`""
$button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
Write-Host "Đã bấm `"$primary`" lúc $(Get-Date -Format HH:mm:ss)"
Start-Sleep -Seconds 5
Save-Screen '3-dang-cap-nhat'

# 4. App phải lên đúng bản mới nhất (updater của bản cũ tải bộ cài từ Release, Setup thay tệp).
$updated = Wait-Until { ((Get-Item $app -ErrorAction SilentlyContinue).VersionInfo.ProductVersion -like "$Expected*") } 600
Confirm-That ([bool]$updated) "app được cập nhật lên $Expected (đang: $((Get-Item $app -ErrorAction SilentlyContinue).VersionInfo.ProductVersion))"

# 5. Bản mới mở lại (Setup tự mở lại app, HD-0214) hoặc mở tay; không còn modal vì đã là bản mới nhất.
# "Không có modal" chỉ có nghĩa khi bản mới đang chạy VÀ có cửa sổ chính hiển thị (UI Automation không thấy cửa sổ ẩn/khay).
function Find-MainWindow {
    foreach ($process in @(Get-Process -Name TsuFiles -ErrorAction SilentlyContinue)) {
        if ($process.Path -and (Get-Item $process.Path).VersionInfo.ProductVersion -like "$Expected*" -and $process.MainWindowHandle -ne 0) {
            return [System.Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
        }
    }
    return $null
}
$reopened = [bool](Wait-Until { Find-MainWindow } 60)
Write-Host "Bản mới tự mở lại với cửa sổ hiển thị: $reopened"
if (-not $reopened) {
    # Có thể đã mở xuống khay: mở tay (một phiên duy nhất đưa cửa sổ của phiên đang chạy lên).
    Start-Process -FilePath $app | Out-Null
}
$window = Wait-Until { Find-MainWindow } 90
Start-Sleep -Seconds 20
Save-Screen '5-ban-moi'
Confirm-That ($null -ne $window) "bản $Expected đang chạy và có cửa sổ chính hiển thị"
Confirm-That ($null -eq (Find-Modal)) "bản $Expected không hiện modal"

Get-Process -Name TsuFiles -ErrorAction SilentlyContinue | Stop-Process -Force
Get-ChildItem $data -Recurse -Filter '*.log' -ErrorAction SilentlyContinue | Copy-Item -Destination $Logs -ErrorAction SilentlyContinue
Write-Host "XONG: $old -> $Expected qua modal `"$title`" + `"$primary`"."
