# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - Lotus Share đổi thư mục cài Windows sang theo người dùng `TsuMIND`

- **Mã phiếu**: HD-0135
- **Từ**: `tsumind-org/lotus-share` (Phase CN2, phiếu HD-0068) - **Đến**: `tsumind-org/tsufiles`
- **Thời điểm**: 10/12/2026
- **Trạng thái**: HOÀN THÀNH
- **Ưu tiên / hạn**: trước bản phát hành Lotus Share kế tiếp (bản có CN2)

## 1. Bối cảnh

Bộ quy ước 13.70.0 (`INSTALL_LOCATIONS.md` mục 2-3, cổng `check-install-update.sh`) bắt buộc cài theo người dùng vào thư mục `TsuMIND`.
Từ bản phát hành kế tiếp, bộ cài Windows của Lotus Share:

- cài vào `%LOCALAPPDATA%\Programs\TsuMIND\Lotus Share\lotus_share.exe`, khoá gỡ cài đặt CHỈ ở HKCU (AppId không đổi
  `{21D09887-EE8E-478B-B43F-BD492DE6EFE3}_is1`, `InstallLocation` vẫn có);
- tự gỡ bản cũ ở `%ProgramFiles%\Lotus Share\` (HKLM) và `%LOCALAPPDATA%\Programs\Lotus Share\`.

Hợp đồng: `docs/MO-KEM-TEP.md` mục 3 (lotus-share) đã cập nhật cùng PR.

## 2. Việc / đề xuất cụ thể

- [x] `src/TsuFiles.Core/Share/LotusShare.cs`: giữ đọc `InstallLocation` trước (HKLM 64/32 + HKCU - không đổi); danh sách dự phòng
      thêm `Path.Combine(local, "Programs", "TsuMIND", "Lotus Share", WindowsExe)` ĐỨNG TRƯỚC hai chỗ cũ (giữ hai chỗ cũ cho máy
      chưa cập nhật).
- [x] Test đơn vị cho thứ tự dự phòng.

## 3. Bằng chứng

- Bộ cài: `support/scripts/compile_windows_exe-inno.iss` (lotus-share, nhánh `feat/cn2-inno-theo-nguoi-dung`); kiểm cài thật +
  bước chuyển trên runner: `support/scripts/kiem-bo-cai-windows.ps1` (job CI `inno`).

## 4. Bài học rút ra

- Thứ tự tìm ứng dụng đã cài: khoá gỡ cài đặt (`InstallLocation`) trước, đường dẫn cứng chỉ là dự phòng - đổi thư mục cài
  không làm gãy ứng dụng gọi.

## 6. Tiêu chí xong

- TsuFiles tìm thấy Lotus Share ở chỗ mới khi chỉ có bản cài theo người dùng, và vẫn thấy bản cũ.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: `LotusShare.Candidates("windows", ...)`: `InstallLocation` (HKLM 64/32 + HKCU) vẫn đứng đầu; dự phòng mới
  `%LOCALAPPDATA%\Programs\TsuMIND\Lotus Share\lotus_share.exe` đứng trước `%ProgramFiles%\Lotus Share\` và
  `%LOCALAPPDATA%\Programs\Lotus Share\` (giữ cho máy chưa cập nhật). Test `LotusShareTests`: thứ tự đủ ba chỗ, có/không
  `InstallLocation`, thiếu `LOCALAPPDATA`. PR `feat/rel1-lotus-share-theo-nguoi-dung`, vào bản phát hành kế của TsuFiles (Phase REL1).
- **Ngày**: 10/12/2026
- **Ghi chú cho phiên gửi**: TsuFiles không tự dò PATH; nếu Lotus Share đổi tên tệp chạy hoặc AppId thì cần phiếu mới. Thử thật trên
  Windows (cài cả hai app) gom vào REL1 R4 của TsuFiles.
