# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - KN5R: một target Windows x64, ARM64 chỉ chạy tay, vòng Debug x64 (repo `tsufiles`)

- **Mã phiếu**: 20261203-KN5R-tsufiles (`HD` - quy tắc dùng chung mọi repo có bản Windows)
- **Từ**: `tsumind-org/tsumind-standards` (phiên điều phối, Phase KN5) - **Đến**: repo `tsufiles`
- **Thời điểm**: 03/12/2026
- **Trạng thái**: ĐÓNG (#221 gộp 04/12/2026)
- **Ưu tiên / hạn**: cao - chủ dự án yêu cầu MUST; sync bộ quy ước `13.10.0` và xử lý trong 7 ngày (10/12/2026)
- **Chuẩn**: bộ quy ước `v13.10.0` - ADR-0009 mục 2.2.1, `TESTING_QUALITY.md` v2.1.0 mục 9-11, `PRODUCT_POLICY.md` v5.4.0 mục 2.2,
  cổng `check-standards.sh` 5j (`scripts/check-kien-truc-phu.py`); nguồn: phiếu `20261203-KN5` (tsufiles)

## 1. Bối cảnh

Chủ dự án chốt 03/12/2026: ưu tiên thời gian xây dựng, không hạ độ chính xác. Job ARM64 chạy mỗi lần gộp mà không ra gói là thuần chi phí
(tsufiles đo 33,9 phút/lần); Windows 11 ARM chạy bản x64 qua Prism.

## 2. Việc cần làm (chỉ repo này)

- [ ] 1. Target phát hành Windows: chỉ `x64`. Cần ARM64 ⇒ chỉ khi ngoại lệ (a) driver, (b) thành phần nạp vào tiến trình ARM64 gốc,
      (c) tải nặng có số đo - lập ADR repo + chủ dự án duyệt + dòng `Ngoại lệ ARM64: (a|b|c) ... docs/adr/NNNN-....md` trong
      `docs/ARCHITECTURE.md`. Bỏ ARM64 đã phát hành ⇒ bản kê trỏ bản cài ARM64 sang gói x64.
- [ ] 2. Job ARM64 trong CI chỉ chạy tay: `workflow_dispatch` + `inputs.arm64` (mặc định `false`) + `if: ${{ inputs.arm64 }}`.
- [ ] 3. Workflow của nền tảng đã dừng (macOS/iOS/Linux trừ Lotus Share): xoá tệp, ghi lệnh `git show <commit>:<đường dẫn>` vào ADR repo.
- [ ] 4. Thêm `docs/vi/PHAT-TRIEN.md` theo mẫu `.standards/docs/templates/PHAT-TRIEN.md` (vòng Debug x64 theo stack).
- [ ] 5. Sản phẩm có chuyển đổi/xuất định dạng: bộ so sánh trước/sau trên tệp mẫu thật (`TESTING_QUALITY.md` mục 10); không có ⇒ ghi "không áp dụng".
- [ ] 6. Sync bộ quy ước `13.10.0`, `check-standards.sh` mục 5j đạt.

## 3. Kết quả chạy thử cổng 5j trên bản sao máy (03/12/2026, chỉ đọc)

  - TRƯỢT: .github/workflows/windows-arm64-native.yml job `build`: đích Windows ARM64 (win-arm64), tự chạy theo pull_request

- Ghi chú riêng: `windows-arm64-native.yml` còn trigger `pull_request` (theo `paths`) ⇒ cổng 5j TRƯỢT; bỏ `pull_request`, giữ `workflow_dispatch`.

## 4. Bài học rút ra

- Sync bằng `sync-standards.sh` cũ không kéo được script mới trong `sync-scripts.list`; sau khi chép bản `sync-standards.sh`
  mới phải chạy sync thêm một lượt (cổng 5k TRƯỢT "thiếu tsu-phieu.py" là dấu hiệu).

## 6. Tiêu chí xong

- Mục 2 xong (hoặc ghi lý do không áp dụng), cổng 5j đạt; ghi một dòng `logs/STATE.md`; điền mục 7.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**:
  1. Đã có: chỉ target `win-x64` ([ADR-0010](../../docs/adr/0010-chi-mot-target-windows-x64.md), #200); không cần ngoại lệ ARM64.
  2. PR #221: `windows-arm64-native.yml` bỏ `pull_request`, `inputs.arm64` mặc định `false`, `if: ${{ inputs.arm64 }}`.
  3. PR #221: xoá `portable.yml` (chỉ Linux, đã dừng); lệnh `git show 625d11b7:.github/workflows/portable.yml` ở ADR-0008 mục 2.1.
  4. Đã có: `docs/vi/PHAT-TRIEN.md` (vòng Debug x64, chạy tay ARM64).
  5. Đã có: bộ so sánh trước/sau `tools/do-chat-luong/` (`TESTING_QUALITY.md` mục 10).
  6. Sync v13.23.1 (PR sync bộ quy ước, gộp sau #221); cổng 5j thoát 0 trên nhánh #221.
- **Ngày**: 04/12/2026
- **Ghi chú cho phiên gửi**: sync cũ không tự kéo script mới (xem mục 4); cần chạy sync thêm một lượt sau khi chép `sync-standards.sh`.
