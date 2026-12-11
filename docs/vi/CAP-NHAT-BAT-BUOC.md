# Bắt buộc cập nhật (cổng phiên bản)

Chuẩn: bộ quy ước `APP_INTEGRITY.md` mục 2 (nguyên tắc vàng I2: có bản mới trên kênh của người dùng ⇒ bản cũ bị khoá ngay
bằng modal, không hạn chờ, không nút bỏ qua). TsuFiles có hai cơ chế, theo bản đã cài:

| Bản đã cài | Đọc gì | Mục |
| --- | --- | --- |
| Từ bản đầu khuôn `26.M.DDNN` (Phase REL1 R2) | Bản kê chung có chữ ký `tsumind.com/.well-known/tsudev/versions.json` | 1, 2 |
| 2.4.1-vn.1 (số build 2) | Cơ chế riêng cũ `files.tsumind.com/phien-ban.json` - giữ phục vụ theo mục 2.5 | 3 |
| 2.4.0-vn.1 | Không có cơ chế - chỉ hướng dẫn được trên website, ghi chú phát hành, Scoop/winget | - |

## 1. Bản kê chung có chữ ký

Một tệp cho cả hệ, do repo website chính `tsumind-org/tsumind` ký (Ed25519, chữ ký tách `versions.json.sig`, JWS `EdDSA`).
Mục của TsuFiles (chốt với website chính ở phiếu `XD-0040`, 09/12/2026 - máy chủ có MỘT `latest` mỗi kênh, URL phải chứa số bản):

```json
"tsufiles": { "channels": {
  "github": { "latest": "26.12.1501", "recent": ["26.12.1501"], "url": "https://github.com/tsumind-org/tsufiles/releases/tag/v26.12.1501" },
  "scoop":  { "latest": "26.12.1501", "recent": ["26.12.1501"],
              "url": "https://github.com/tsumind-org/tsufiles/releases/download/v26.12.1501/tsufiles_26.12.1501_windows-x64-portable.zip" }
} }
```

- Ứng dụng đọc `platforms.<nền tảng>` nếu bản kê có (mục 2.1.1, `paused` không bao giờ khoá), không có thì dùng `latest` cấp kênh.
  Hiện chỉ cấp kênh là đủ: Linux/macOS 2.4.1 không đọc bản kê và đang tạm dừng. Khi có bản Linux/macOS MỚI đọc bản kê ⇒ phiếu `HD` tới
  `tsumind-org/tsumind` để máy chủ phát cấp nền tảng TRƯỚC khi phát hành bản đó.
- Kênh của bản đang chạy: `scoop`/`winget` khi trình quản lý gói cài nó (`PackageManagerInstall`), còn lại (Setup, bản di
  động) là `github`. Nền tảng: `windows` (Linux/macOS tạm dừng, ADR-0008/0005 - mục `paused` không bao giờ khoá).
- `latest` của một kênh chỉ được nâng **sau khi** bản đó tải được thật trên kênh đó (Release đã Publish, Scoop bucket đã lên,
  winget đã duyệt). Nâng sớm ⇒ người dùng bị khoá mà không có gì để cập nhật.
- Khoá công khai ghim trong mã (`ManifestKeys.Production`, `kid` `tsu-versions-2026` + `tsu-versions-2026b`); không có biến
  môi trường, tham số hay cài đặt nào đổi địa chỉ hoặc khoá.

## 2. Hành vi của ứng dụng

Mã: `src/TsuFiles.Core/Updates/` (`DetachedJws`, `VersionManifest`, `ManifestGate`, `GateSchedule`, `DataExport`) và
`src/TsuFiles.App/Services/ForcedUpdateService.cs` (modal). Test: `ManifestGateTests`, `DataExportTests`,
`VersionGateModalTests` (test cổng phát hành "bản cũ thấy yêu cầu cập nhật", khai ở `app-integrity.json`).

- Kiểm khi mở, mỗi 6 giờ, và khi cửa sổ chính được kích hoạt lại sau ≥ 30 phút ở nền. Hai GET tới `tsumind.com` (đường E1),
  thời hạn 5 giây, không theo chuyển hướng, chỉ gửi header `X-Tsu-App: tsufiles/<phiên bản>/<kênh>/<nền tảng>`. Luôn chạy,
  không phụ thuộc cài đặt "Kiểm tra cập nhật" (cài đặt đó chỉ điều khiển thẻ nhắc của GitHub).
- Kiểm theo thứ tự: cỡ ≤ 256 KB → chữ ký → JSON `v` = 1 → `expires_at - issued_at` ≤ 7 ngày, chưa hết hạn → `issued_at` không
  cũ hơn bản đã đệm (chống phát lại). Đạt ⇒ đệm vào `<thư mục dữ liệu>\ban-ke\`.
- Mất mạng ⇒ dùng bản đệm còn hạn; không có bản đệm hợp lệ ⇒ không khoá (ADR-0008: ứng dụng chạy đủ tính năng ngoại tuyến).
- Có bản mới hơn ⇒ dừng trình kích hoạt, thư mục theo dõi, chia sẻ điện thoại; ẩn mọi cửa sổ khác; hiện modal cửa sổ cỡ vừa giữa màn hình,
  KHÔNG luôn-trên-cùng, không che phần mềm khác, thu nhỏ được, X/Alt+F4 chỉ ẩn vào khay (HD-0202), nội dung nguyên văn `APP_INTEGRITY.md` 2.2, đúng hai nút:
  - **Cập nhật ngay**: cập nhật một chạm (mục 2.7) ngay trong modal - thanh tiến trình, **Huỷ** khi đang tải, lỗi ⇒ một câu +
    **Thử lại** + **Tải thủ công**. Bản di động không tự cài được nên mở trang tải.
  - **Xuất dữ liệu**: gói `settings.json`, `presets.json`, `profiles.json`, `history.json` + `manifest.json` (SHA-256 từng
    tệp) vào một tệp zip người dùng chọn nơi lưu.
- Đang chuyển đổi tệp ⇒ giữ quyết định khoá, hiện modal khi hàng đợi xong (không cắt ngang tệp đang ghi).
- Huy hiệu "bản cũ" vàng/đỏ (mục 2.6): mức tính từ `recent` (`GateDecision.Badge`); phần hiển thị làm ở REL1 R2b.

## 3. Đường cũ cho bản 2.4.1 (`phien-ban.json`)

`https://files.tsumind.com/phien-ban.json` (nguồn `website/public/phien-ban.json`) phải phục vụ được, không đổi định dạng,
tới khi Phase TM11 gỡ tài nguyên cũ (`APP_INTEGRITY.md` 2.5):

```json
{"schema":1,"phienBan":"2.4.1","moiNhat":2,"toiThieu":1}
```

| Trường | Ý nghĩa với bản 2.4.1 đã cài |
| --- | --- |
| `phienBan` | Chỉ để hiển thị (2.4.1 chỉ nhận khuôn `x.y.z` ≤ 4 chữ số mỗi phần, nên `26.12.1501` vẫn đọc được) |
| `moiNhat` | Số build bản mới nhất (`ForkDefaults.BuildNumber`); lớn hơn 2 ⇒ thẻ nhắc có "Để sau" |
| `toiThieu` | Số build thấp nhất còn dùng; bản thấp hơn bị chặn (2.4.1 lưu mức cao nhất từng thấy, chỉ tăng) |

Build website kiểm `1 <= toiThieu <= moiNhat <= ForkDefaults.BuildNumber` (`website/scripts/check-dist.mjs`). Bản 2.4.1 bỏ
qua khoá `platforms`, nên nâng `toiThieu` lên 3 sẽ khoá cả bản Linux/macOS 2.4.1 không có bản để cập nhật (trái 2.1.1
"nền tảng tạm dừng không bị khoá") ⇒ khi Linux, macOS còn tạm dừng, **giữ `toiThieu` = 1**, chỉ nâng `phienBan`/`moiNhat`.
Đổi điều này cần chủ dự án duyệt riêng, ghi lý do trong PR và `CHANGELOG.md`.

## 4. Quy trình mỗi bản phát hành

1. Tăng `ForkDefaults.BuildNumber` thêm 1 ([PHAT-HANH.md](PHAT-HANH.md) mục 3).
2. **Sau khi** Release đã Publish: nâng `latest` của từng kênh qua `POST https://tsumind.com/api/pipeline/versions/tsufiles/<kênh>`
   (header `x-versions-token`, secret `TSU_VERSIONS_TOKEN` của Environment `versions` - chỉ `main` + thẻ `v*`; giá trị = `VERSIONS_RAISE_TOKEN` của máy chủ); máy chủ tự đo URL tải được rồi
   mới ký. `github` ngay sau Publish; `scoop` khi bucket đã lên; `winget` khi kho winget đã duyệt. Lần đầu: phiếu `WEB` báo website chính
   đo `versions.json`.
3. Cùng lúc: sửa `phienBan`, `moiNhat` trong `website/public/phien-ban.json` (mục 3), PR, gộp - website tự deploy.
4. Kiểm sau phát hành: bản vừa cài không bị khoá (đúng bằng `latest`); bản trước đó hiện modal khoá.
