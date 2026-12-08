// TsuFiles (Phase CN2c-4, APP_INTEGRITY.md mục 2.7): bản cài qua Scoop hoặc winget (portable) được cập nhật bằng chính trình
// quản lý gói đó, không tự ghi đè thư mục của nó (sổ phiên bản của trình quản lý gói sẽ sai, lần nâng cấp sau hỏng).
// Trình quản lý gói tự kiểm SHA-256 theo manifest của kho. Các bước:
//   1. winget: hỏi kho đã có bản mới chưa (`winget list --upgrade-available`), chưa có ⇒ một câu "đang chờ kho winget" +
//      Thử lại, TsuFiles không đóng. Scoop không có câu hỏi rẻ tương đương: bước 3 nhận ra sau.
//   2. Hỏi lưu dữ liệu đang sửa (BeforeInstall, như Setup), rồi chạy một PowerShell ẩn, tách khỏi TsuFiles, và thoát.
//   3. PowerShell chờ TsuFiles thoát hẳn (tệp không còn bị khoá), chạy trình quản lý gói ẩn, ghi đầu ra vào nhật ký trong
//      %TEMP%\TsuFiles-update, rồi mở lại TsuFiles: thành công ⇒ `--background --whats-new=<bản cũ>` (mở lại đúng trang,
//      CN2c-2); không thành công ⇒ để dấu `.update-failed` (đường nhật ký, hoặc `pending` khi winget báo chưa có bản áp dụng)
//      rồi `--background`, bản cũ đọc dấu bằng CheckPendingFailure (CN2c-3).
// Giá trị (mã gói, đường dẫn) chỉ đi qua biến môi trường của tiến trình con, không ghép vào câu lệnh PowerShell.

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using TsuFiles.Core.Updates;

namespace TsuFiles.App.Services;

public sealed partial class UpdateService
{
    /// <summary>Trình quản lý gói đã cài bản này (Windows), null với Setup, bản di động, chạy từ mã nguồn.</summary>
    public static PackageManagerInstall? PackageInstall { get; } =
        OperatingSystem.IsWindows() ? PackageManagerInstall.Detect(AppContext.BaseDirectory) : null;

    /// <summary>Nút Cập nhật tự làm trọn (Setup hoặc trình quản lý gói), không chỉ mở trang tải.</summary>
    public static bool UpdatesItself => IsInstalled || PackageInstall is not null;

    /// <summary>Bản của trình quản lý gói mà <see cref="UpdateAsync"/> cập nhật qua (test đặt).</summary>
    internal PackageManagerInstall? Package { get; init; } = PackageInstall;

    /// <summary>Nội dung dấu <c>.update-failed</c> khi trình quản lý gói chưa có bản mới để cài.</summary>
    internal const string PendingMarker = "pending";

    /// <summary>Mã winget "không có bản cập nhật áp dụng được" (APPINSTALLER_CLI_ERROR_UPDATE_NOT_APPLICABLE, 0x8A15002B).</summary>
    internal const int WingetUpdateNotApplicable = unchecked((int)0x8A15002B);

    /// <summary>Thời gian tối đa cho câu hỏi winget ở bước 1 (lần đầu winget còn tải chỉ mục kho).</summary>
    private static readonly TimeSpan PackageCheckTimeout = TimeSpan.FromMinutes(2);

    /// <summary>Chạy một chương trình ẩn và trả mã thoát (test thay).</summary>
    internal Func<string, IReadOnlyList<string>, CancellationToken, Task<int>> RunHiddenAsync { get; init; } = RunHiddenProcessAsync;

    /// <summary>
    /// winget.exe theo đường tuyệt đối (bí danh App Installer của người dùng): gọi tên trần qua CreateProcess sẽ tìm cả thư mục
    /// hiện hành trước PATH, nơi có thể có một winget.exe lạ (vd. thư mục Tải về). Test thay.
    /// </summary>
    internal string WingetPath { get; init; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe");

    /// <summary>Kiểm tệp tồn tại (test thay).</summary>
    internal Func<string, bool> FileExists { get; init; } = File.Exists;

    private async Task UpdateThroughPackageManagerAsync(PackageManagerInstall package, CancellationToken cancellationToken)
    {
        // Bản Scoop cài chung cần quyền quản trị: PowerShell ẩn không nâng quyền được, nên chỉ nói lệnh cần chạy.
        if (package.Global)
        {
            Fail("manual", new InvalidOperationException($"{package.Command} needs administrator rights"));
            return;
        }
        Step = UpdateStep.Installing;
        if (package.Manager == PackageManager.Winget)
        {
            int exit;
            try
            {
                if (!FileExists(WingetPath))
                    throw new InvalidOperationException($"{WingetPath} is missing");
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(PackageCheckTimeout);
                exit = await RunHiddenAsync(WingetPath, PackageManagerInstall.WingetCheckArguments(package.PackageId), timeout.Token);
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or OperationCanceledException
                                       && !cancellationToken.IsCancellationRequested)
            {
                Fail("start", ex);
                return;
            }
            if (exit == PackageManagerInstall.WingetNoPackageFound)
            {
                _log.LogInformation("winget has no newer {Id} yet", package.PackageId);
                Fail("pending", new InvalidOperationException($"winget has no newer {package.PackageId} yet"));
                return;
            }
            if (exit != 0)
            {
                Fail("start", new InvalidOperationException($"winget list ended with exit code 0x{exit:X8}"));
                return;
            }
        }
        cancellationToken.ThrowIfCancellationRequested();

        if (BeforeInstall is { } before)
        {
            bool goOn;
            try
            {
                goOn = await before();
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _log.LogWarning(ex, "Preparing for the update failed: the update stops");
                goOn = false;
            }
            if (!goOn)
            {
                _log.LogInformation("Update stopped before the package manager: the user kept working");
                Step = UpdateStep.Idle;
                return;
            }
        }
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            Directory.CreateDirectory(WindowsUpdateFolder);
            var started = StartProcess(PackageUpdateStartInfo(package, Environment.ProcessId,
                Path.Combine(package.AppFolder, "TsuFiles.exe"), CurrentVersion,
                FailureMarkerPathOverride ?? Path.Combine(TsuFiles.Core.Settings.UserDataStore.DefaultDirectory, ".update-failed"),
                Path.Combine(WindowsUpdateFolder, "package-manager.log")));
            started?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Fail("start", ex);
            return;
        }
        _log.LogInformation("Started {Manager} to update {Id}; TsuFiles closes", package.ManagerName, package.PackageId);
        RequestApplicationShutdown?.Invoke();
    }

    /// <summary>
    /// PowerShell ẩn làm bước 3. Tên tệp và tham số cố định; mọi giá trị qua biến môi trường <c>TSUFILES_UPDATE_*</c>.
    /// </summary>
    internal static ProcessStartInfo PackageUpdateStartInfo(PackageManagerInstall package, int processId, string app,
        string currentVersion, string marker, string log)
    {
        var powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        var psi = new ProcessStartInfo(powershell)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetTempPath(),
        };
        foreach (var argument in (string[])["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                     "-WindowStyle", "Hidden", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(PackageUpdateScript))])
            psi.ArgumentList.Add(argument);
        psi.Environment["TSUFILES_UPDATE_PID"] = processId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        psi.Environment["TSUFILES_UPDATE_MANAGER"] = package.Manager.ToString();
        psi.Environment["TSUFILES_UPDATE_PACKAGE"] = package.PackageId;
        psi.Environment["TSUFILES_UPDATE_GLOBAL"] = package.Global ? "1" : "0";
        psi.Environment["TSUFILES_UPDATE_APP"] = app;
        psi.Environment["TSUFILES_UPDATE_FROM"] = IsPlainVersion(currentVersion) ? currentVersion : "";
        psi.Environment["TSUFILES_UPDATE_MARKER"] = marker;
        psi.Environment["TSUFILES_UPDATE_LOG"] = log;
        return psi;
    }

    /// <summary>Chỉ chữ số và dấu chấm (đi vào tham số <c>--whats-new=</c> như Setup làm).</summary>
    private static bool IsPlainVersion(string text) =>
        text.Length is > 0 and <= 32 && text.All(c => char.IsAsciiDigit(c) || c == '.');

    /// <summary>
    /// Bước 3 (chạy sau khi TsuFiles thoát). <c>pending</c> khi winget trả 0x8A15002B ("không có bản áp dụng") hoặc trình quản
    /// lý gói thoát 0 mà phiên bản tệp (ProductVersion) không đổi (Scoop: kho chưa có bản mới); đường nhật ký khi winget trả
    /// mã khác 0, khi tệp mất phiên bản, khi không đọc được phiên bản mà mã thoát khác 0, hoặc phiên bản không đổi kèm mã lỗi.
    /// Mã thoát của Scoop không đáng tin (có thể là của lệnh git bên trong), nên phiên bản trước/sau là thước đo chính.
    /// TsuFiles không thoát trong 120 s hoặc tệp chương trình mất sau cập nhật ⇒ để dấu, không mở thêm bản nào.
    /// </summary>
    internal const string PackageUpdateScript = """
        $ErrorActionPreference = 'Continue'
        $app = $env:TSUFILES_UPDATE_APP
        $log = $env:TSUFILES_UPDATE_LOG
        function Get-AppVersion { try { (Get-Item -LiteralPath $app -ErrorAction Stop).VersionInfo.ProductVersion } catch { '' } }
        function Set-Marker($text) {
            try {
                [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($env:TSUFILES_UPDATE_MARKER)) | Out-Null
                [IO.File]::WriteAllText($env:TSUFILES_UPDATE_MARKER + '.tmp', $text + "`n")
                Move-Item -LiteralPath ($env:TSUFILES_UPDATE_MARKER + '.tmp') -Destination $env:TSUFILES_UPDATE_MARKER -Force
            } catch { }
        }
        # TsuFiles chưa thoát sau 120 s (hộp thoại còn mở): không cập nhật (tệp còn bị khoá), không mở thêm bản thứ hai.
        if (Get-Process -Id ([int]$env:TSUFILES_UPDATE_PID) -ErrorAction SilentlyContinue) {
            Wait-Process -Id ([int]$env:TSUFILES_UPDATE_PID) -Timeout 120 -ErrorAction SilentlyContinue
            if (Get-Process -Id ([int]$env:TSUFILES_UPDATE_PID) -ErrorAction SilentlyContinue) {
                'TsuFiles did not exit within 120 s; nothing was updated.' | Out-File -LiteralPath $log -Encoding utf8
                Set-Marker $log
                exit 1
            }
        }
        $before = Get-AppVersion
        $code = 0
        try {
            if ($env:TSUFILES_UPDATE_MANAGER -eq 'Scoop') {
                $arguments = @('update', $env:TSUFILES_UPDATE_PACKAGE)
                if ($env:TSUFILES_UPDATE_GLOBAL -eq '1') { $arguments += '--global' }
                & scoop @arguments *> $log
            } else {
                & winget upgrade --id $env:TSUFILES_UPDATE_PACKAGE --exact --silent --accept-package-agreements --accept-source-agreements --disable-interactivity *> $log
            }
            if ($null -ne $LASTEXITCODE) { $code = $LASTEXITCODE }
        } catch {
            $_ | Out-File -LiteralPath $log -Append -Encoding utf8
            $code = 1
        }
        $after = Get-AppVersion
        $winget = $env:TSUFILES_UPDATE_MANAGER -eq 'Winget'
        $known = [bool]($before -or $after)
        $marker = $null
        if ($winget -and $code -eq -1978335189) { $marker = 'pending' }
        elseif (($winget -and $code -ne 0) -or ($before -and -not $after) -or (-not $known -and $code -ne 0)) { $marker = $log }
        elseif ($known -and $before -eq $after) { $marker = if ($code -eq 0) { 'pending' } else { $log } }
        if (-not (Test-Path -LiteralPath $app)) {
            # Không còn gì để mở lại (giải nén hỏng): để dấu cho lần người dùng mở TsuFiles kế tiếp.
            Set-Marker $log
            exit 1
        }
        if ($marker) {
            Set-Marker $marker
            Start-Process -FilePath $app -ArgumentList '--background'
        } elseif ($env:TSUFILES_UPDATE_FROM) {
            Start-Process -FilePath $app -ArgumentList '--background', ('--whats-new=' + $env:TSUFILES_UPDATE_FROM)
        } else {
            Start-Process -FilePath $app -ArgumentList '--background', '--whats-new'
        }
        """;

    /// <summary>Chạy ẩn, bỏ đầu ra (đọc hết để tiến trình không kẹt vì đầy bộ đệm), huỷ ⇒ dừng tiến trình.</summary>
    private static async Task<int> RunHiddenProcessAsync(string file, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var psi = new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
            psi.ArgumentList.Add(argument);
        using var process = Process.Start(psi) ?? throw new InvalidOperationException($"{file} did not start");
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
            await Task.WhenAll(output, errors);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
            }
            throw;
        }
        return process.ExitCode;
    }
}
