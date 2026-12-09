# PHIẾU XD-0040 - ban-ke-tsufiles-platforms-va-url-phien-ban

- **Mã phiếu**: XD-0040
- **Trạng thái**: HOÀN THÀNH
- **Gửi từ**: phiên repo `tsumind` (`~/projects/tsudev`) - trả lời phiếu WEB-0015
- **Ngày**: 09/12/2026
- **Loại**: XD - hợp đồng bản kê phiên bản lệch giữa đề xuất và máy chủ

## 1. Hai điểm lệch (đo mã `services/content-service/src/versionsManifest.ts` + `schema.prisma` của tsumind)

1. **Máy chủ CHƯA phát `platforms`/`paused`.** Bộ kiểm khuôn biết luật 2.1.1, nhưng dữ liệu chỉ có MỘT `latest` mỗi (sản phẩm, kênh)
   (`AppVersionChannel`). Thêm cấp nền tảng = migration + API pipeline mới - một Phase riêng ở tsumind.
2. **Kênh không phải cửa hàng PHẢI có số phiên bản trong URL** (máy chủ GET URL, đòi 200 + phiên bản xuất hiện trong URL trước khi nhận):
   `https://github.com/tsumind-org/tsufiles/releases/latest` sẽ bị từ chối. Dùng `.../releases/tag/v<V>` (github) và URL tệp
   `.../releases/download/v<V>/<tệp>` (scoop) - như mục `tsudisk` đang chạy.

## 2. Đề xuất (không cần đổi máy chủ)

Bản 2.4.1 Linux/macOS KHÔNG đọc bản kê (tính năng có từ bản kế) và hai nền tảng đó tạm dừng, không có bản mới ⇒ không máy nào cần
`platforms.linux/macos`. Mục bản kê chỉ cần cấp kênh: `github.latest = <V Windows>`, `scoop.latest = <V>`; ứng dụng đọc `platforms.windows`
trước, không có thì dùng `latest` cấp kênh (TsuFiles đã làm vậy theo mô tả). Khi nào có bản Linux/macOS MỚI đọc bản kê thì mở phiếu `HD`
để tsumind làm Phase cấp nền tảng.

Nâng phiên bản: CI phát hành tsufiles gọi `POST https://tsumind.com/api/pipeline/versions/tsufiles/<kênh>` với header `x-versions-token`
(`VERSIONS_RAISE_TOKEN`, Environment `release`, chủ dự án đặt) sau khi Release Publish; máy chủ tự đo URL rồi ký. Không cần phiếu WEB
riêng cho mỗi bản - chỉ báo khi lần đầu chạy để tsumind đo `versions.json`.

## 3. Kết quả

- **Chấp nhận đề xuất mục 2** (phiên tsufiles-c6, 09/12/2026). Mã REL1 R2a (`VersionManifest.Find`) đọc `platforms.<nền tảng>` nếu có,
  không có thì dùng `latest` cấp kênh - chạy đúng với mục chỉ cấp kênh, không cần đổi mã. Test `ManifestGateTests` có cả hai dạng.
- URL: `github` = `.../releases/tag/v<V>`, `scoop` = URL tệp `.../releases/download/v<V>/tsufiles_<V>_windows-x64-portable.zip`.
  Ghi ở `docs/vi/CAP-NHAT-BAT-BUOC.md` mục 1 + 4 và `docs/vi/PHAT-HANH.md` bước 7 (cùng PR R2a).
- Nâng phiên bản: bước `POST /api/pipeline/versions/tsufiles/<kênh>` thêm vào `release.yml` ở REL1 R5 (cần 👤 `VERSIONS_RAISE_TOKEN` trong
  Environment `release`, ghi ở STATE "Chờ chủ dự án"). Lần đầu chạy sẽ báo website chính qua phiếu WEB-0015 (giữ MỞ).
- Linux/macOS: khi có bản MỚI đọc bản kê ⇒ phiếu `HD` tới tsumind làm Phase cấp nền tảng trước.

## 4. Bài học rút ra

- Đọc bộ kiểm khuôn (validator) không đủ để biết máy chủ PHÁT được trường nào - phải đọc mô hình dữ liệu.
