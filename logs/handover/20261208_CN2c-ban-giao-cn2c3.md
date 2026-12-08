# Bàn giao Phase CN2c - còn CN2c-3, CN2c-4

- **Trạng thái**: ĐÓNG (08/12/2026, CN2c-4 gộp #233)
- **Ngày**: 08/12/2026 - phiên tsufiles-8f (dừng ở ngưỡng ngữ cảnh)
- **Kế hoạch**: `docs/PLAN.md` Phase CN2 mục CN2c-1..4

## 1. Đã xong

- CN2c-1 gộp #229: `UpdateAsync(CancellationToken)` + `CancelUpdate()`, `UpdateFailure` (Download/Verify/Start/Install) ⇒ câu
  `update.failure.*`, Thử lại + liên kết Tải thủ công, không tự mở trình duyệt. Test `UpdateOneTouchTests` (b)-(e).
- CN2c-2 PR #230: `InstallerArguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART"`; móc `UpdateService.BeforeInstall`
  (`WindowService.PrepareForUpdateAsync`: hỏi khi Siêu dữ liệu chưa lưu / đang chuyển đổi, ghi `update-resume.json`), kiểm lại SHA-256 +
  Authenticode sau hộp hỏi; `ResumeAfterUpdate` lúc khởi động `--whats-new`. Test `UpdateResumeTests` (ca (a)).
- CN2c-3 gộp #231 (phiên tsufiles-8g): `InstallResult.ClosedApp`/`Reopen`, `FailedUpdate` (Plan + /LAUNCHFILE dòng 3
  `update-failed`), `UpdateFailureMarker`; App `SetupEnded`, bỏ `ShowUpdateRolledBackAsync`. Giới hạn: Setup tự chạy nâng quyền
  không qua /LAUNCHFILE chỉ ghi nhật ký (không ghi dấu vào thư mục người dùng).
- Cả ba PR làn C: rà độc lập subagent opus ĐẠT, mọi phát hiện Trung bình/Thấp đã sửa trong chính PR.

## 2. Việc tiếp (theo thứ tự)

1. ~~#230~~ đã gộp.
2. ~~CN2c-3~~ XONG #231: (`docs/PLAN.md`): `/VERYSILENT` thất bại ⇒ hiện app đã thoát (`Installer.CloseFilee` gọi `--quit`) mà không ai báo, Setup không mở lại
   bản cũ (`Program.cs` ~dòng 149-185 chỉ `StartApp` khi `Succeeded`). Sửa: là bản cập nhật + thất bại ⇒ ghi `.update-failed` vào thư mục dữ
   liệu (đường từ `SetupPaths`, định dạng như nhánh Linux trong `UpdateService`) rồi mở lại bản cũ `--background`; App:
   `CheckPendingFailure` đã đặt `Failure = Install`. Đổi luôn `WindowService.ShowUpdateRolledBackAsync` (còn tự mở trình duyệt) sang
   hộp tiến trình trạng thái Failed (Thử lại + Tải thủ công), bỏ `update.rolled_back_alert`. Test `TsuFiles.Setup.Tests` (sandbox).
3. ~~CN2c-4~~ XONG #233 (phiên tsufiles-8h): `PackageManagerInstall`, `UpdateService.PackageManager.cs`, CLI `tsufiles update`.
4. Phiếu KN-0035 (bộ quy ước v13.56.0, đã hẹn phiên tsudev-standards-f5): chạy lại tiêu chí HD-0009 với `NAMING_OLD` + thêm một dòng sai để
   chắc cổng đỏ, ghi kết quả vào phiếu HD-0009.

## 3. Bài học

- AKB `LES-20261208-1334-7691`: catch ngoài cùng khi có Huỷ phải là `catch (Exception) when (cts.IsCancellationRequested)`.
- `TsuFiles.Setup.Tests` dùng `SetupBench` chỉ chạy trên Windows (CI); tách logic thuần để kiểm cục bộ (AKB `LES-20261208-1725-ebc0`).
- `gh pr checks --watch` ngay sau push có thể thoát 0 khi mới có check GitGuardian: dùng `.standards/scripts/ci-cho.sh <PR>`.
- Test Avalonia dùng `AppHost` phải gọi `TestServices.EnsureInitialized(...)` + `[Collection("MainWindow")]`, không thì đỏ khi lọc chạy riêng.
- `ci-cho.sh` có thể chạy tới trần 5400 s dù check đã xong: dùng `gh pr checks <n> --watch --fail-fast` chạy nền.
- Script PowerShell sinh từ C#: kiểm cú pháp + chạy thật với scoop/winget giả qua `powershell.exe` của Windows từ WSL (AKB
  `LES-20261208-2036-6aa1`); test chạy script trên runner Windows không được đặt `WorkingDirectory` vào thư mục tạm của test
  (chương trình mở lại thừa hưởng và khoá thư mục, `Dispose` đỏ).
