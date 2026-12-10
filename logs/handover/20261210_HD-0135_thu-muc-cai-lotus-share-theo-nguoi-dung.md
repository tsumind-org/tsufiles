# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - Lotus Share đổi thư mục cài Windows sang theo người dùng `TsuMIND`

- **Mã phiếu**: HD-0135
- **Từ**: `tsumind-org/lotus-share` (Phase CN2, phiếu HD-0068) - **Đến**: `tsumind-org/tsufiles`
- **Thời điểm**: 10/12/2026
- **Trạng thái**: MỞ
- **Ưu tiên / hạn**: trước bản phát hành Lotus Share kế tiếp (bản có CN2)

## 1. Bối cảnh

Bộ quy ước 13.70.0 (`INSTALL_LOCATIONS.md` mục 2-3, cổng `check-install-update.sh`) bắt buộc cài theo người dùng vào thư mục `TsuMIND`.
Từ bản phát hành kế tiếp, bộ cài Windows của Lotus Share:

- cài vào `%LOCALAPPDATA%\Programs\TsuMIND\Lotus Share\lotus_share.exe`, khoá gỡ cài đặt CHỈ ở HKCU (AppId không đổi
  `{21D09887-EE8E-478B-B43F-BD492DE6EFE3}_is1`, `InstallLocation` vẫn có);
- tự gỡ bản cũ ở `%ProgramFiles%\Lotus Share\` (HKLM) và `%LOCALAPPDATA%\Programs\Lotus Share\`.

Hợp đồng: `docs/MO-KEM-TEP.md` mục 3 (lotus-share) đã cập nhật cùng PR.

## 2. Việc / đề xuất cụ thể

- [ ] `src/TsuFiles.Core/Share/LotusShare.cs`: giữ đọc `InstallLocation` trước (HKLM 64/32 + HKCU - không đổi); danh sách dự phòng
      thêm `Path.Combine(local, "Programs", "TsuMIND", "Lotus Share", WindowsExe)` ĐỨNG TRƯỚC hai chỗ cũ (giữ hai chỗ cũ cho máy
      chưa cập nhật).
- [ ] Test đơn vị cho thứ tự dự phòng.

## 3. Bằng chứng

- Bộ cài: `support/scripts/compile_windows_exe-inno.iss` (lotus-share, nhánh `feat/cn2-inno-theo-nguoi-dung`); kiểm cài thật +
  bước chuyển trên runner: `support/scripts/kiem-bo-cai-windows.ps1` (job CI `inno`).

## 4. Bài học rút ra

- Thứ tự tìm ứng dụng đã cài: khoá gỡ cài đặt (`InstallLocation`) trước, đường dẫn cứng chỉ là dự phòng - đổi thư mục cài
  không làm gãy ứng dụng gọi.

## 6. Tiêu chí xong

- TsuFiles tìm thấy Lotus Share ở chỗ mới khi chỉ có bản cài theo người dùng, và vẫn thấy bản cũ.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**:
- **Ngày**:
- **Ghi chú cho phiên gửi**:
