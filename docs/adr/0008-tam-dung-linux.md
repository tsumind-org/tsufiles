# ADR-0008: Tạm dừng phát triển và phát hành Linux (ADR-0009 của bộ quy ước)

- **Trạng thái**: Chấp nhận - chủ dự án chốt 02/12/2026 (phiếu `logs/handover/20261202-UT1_*.md`). Thay điểm "Linux vẫn
  build, kiểm thử và phát hành song song" của [ADR-0005](0005-tam-dung-phat-hanh-macos.md).
- **Phạm vi**: Linux x64, ARM64. Windows là nền tảng phát hành duy nhất. macOS vẫn tạm dừng theo ADR-0005.

## 1. Bối cảnh

- Bộ quy ước `v12.0.0`, ADR-0009 (thứ tự nền tảng TUYỆT ĐỐI): Website → Windows (`.exe` + lệnh cài qua terminal) →
  Android; iOS, macOS, Linux dừng ngay, thời điểm làm lại do chủ dự án ấn định. Chỉ Lotus Share được làm song song Linux.
- TsuFiles không có kế hoạch Android, nên tập trung còn lại là website + Windows.
- Job Linux (`portable.yml`: dựng rhwp gốc trên Ubuntu 22.04, đóng gói, thử trên 22.04, cả x64 và ARM64) làm mỗi lần
  CI dài thêm và tốn runner ARM.

## 2. Quyết định

1. `ci.yml` và `release.yml` không gọi `portable.yml` nữa; bản phát hành kế tiếp chỉ có tệp Windows. Cập nhật 04/12/2026
   (phiếu KN5R, bộ quy ước ADR-0009 mục 2.2.1): xoá hẳn `portable.yml` (trước đó chỉ còn chạy tay). Khôi phục:
   `git show 625d11b7:.github/workflows/portable.yml > .github/workflows/portable.yml`.
2. Job test chạy trên runner Linux (`metadata-linux` trong `ci.yml`, `fuzz.yml`) **giữ**: đó là môi trường kiểm thử,
   không phải nền tảng phát hành.
3. Mã `src/TsuFiles.Platform.Linux`, nhánh `linux-*` trong script build và tích hợp Nautilus/Nemo/Dolphin **giữ nguyên**;
   vẫn biên dịch trong `TsuFiles.slnx`.
4. Tệp Linux của `v2.4.1-vn.1` (và các bản trước) **giữ trên GitHub Releases**. Kho APT/RPM `pkg.tsudev.com` giữ gói
   đã có, không nhận bản mới: `packaging/package.json` bỏ asset `linux-*` và kênh `apt`, `rpm` (khối `linux` giữ làm dữ
   liệu khi bật lại).
5. `website/public/phien-ban.json` ghi `platforms.linux` và `platforms.macos` với `paused: true`, `moiNhat` = 2 (bản
   2.4.1). Bản đã cài đọc schema 1 bỏ qua khóa này (test `VersionGateTests`); `website/scripts/check-dist.mjs` kiểm
   `toiThieu` (khóa chặn của schema 1) không vượt `moiNhat` của nền tảng nào - quy tắc "nhỏ nhất" của
   `APP_INTEGRITY.md` 2.1.1; `moiNhat` cấp kênh vẫn tăng theo bản Windows.
6. README, trang chủ, trang Tải về và CHANGELOG ghi "Linux: tạm dừng phát triển".

## 3. Hệ quả

- Người đang dùng Linux 2.4.1 không nhận bản mới; thẻ cập nhật có thể báo có phiên bản mới nhưng bản đó không có tệp
  Linux. Nâng `toiThieu` trên **2** sẽ khóa bản Linux (và macOS) mà không có bản để cập nhật: cần chủ dự án duyệt riêng
  điểm này, như ADR-0005 mục 4. Khi INT1 đợt 2 (bản kê ký, `platforms` theo `APP_INTEGRITY.md` 2.1.1) xong, nền tảng
  `paused` không bị khóa.
- Lỗi chỉ xuất hiện trên Linux không được phát hiện trong thời gian tạm dừng (trừ phần test chạy trên runner Linux).
- Lỗi bảo mật mức cao ở bản Linux đã phát hành: báo chủ dự án, không tự dựng lại pipeline.

## 4. Điều kiện bật lại

Chủ dự án ấn định ngày (ADR-0009 của bộ quy ước: hỏi khi bản Windows đạt cổng, hoặc khi có lý do người dùng thật).
Khi đó:

1. Ghi `Lịch nền tảng (ADR-0009): Linux từ DD/MM/YYYY` vào `docs/ARCHITECTURE.md`, thêm Phase vào `docs/PLAN.md`.
2. Khôi phục `portable.yml` (lệnh `git show` ở mục 2.1), `workflow_call` của nó, job `portable` trong `ci.yml`, `release.yml` (lịch sử git của ADR này).
3. Khôi phục asset `linux-*`, kênh `apt`, `rpm` trong `packaging/package.json`; bỏ `paused` của `platforms.linux` khi
   bản mới đã tải được.
4. Sửa README, website, đánh dấu ADR này "Thay thế".
5. Phông người dùng (ghi 13/12/2026, TG5): gói `SkiaSharp.NativeAssets.Linux.NoDependencies` không dùng fontconfig, `RhwpFonts.Find`
   chỉ thấy phông ở `/usr/share/fonts` - phông cài ở `~/.local/share/fonts` không được tra bề rộng, đường rhwp → PDF mất bước bù
   khoảng chữ tiếng Việt. Sửa (vd. tra thêm thư mục phông người dùng qua `SKFontManager.CreateTypeface`) trước khi phát hành lại.
