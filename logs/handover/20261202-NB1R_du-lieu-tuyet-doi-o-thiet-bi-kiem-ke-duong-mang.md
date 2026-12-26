# PHIẾU - NB1R: dữ liệu tuyệt đối ở thiết bị - kiểm kê đường mạng, gỡ tài khoản/báo lỗi mạng, khai `network-egress.json`

- **Mã phiếu**: 20261202-NB1R - **Từ**: phiên điều phối `tsudev-standards` - **Đến**: phiên của repo `tsufiles`
- **Trạng thái**: ĐÃ XONG 27/12/2026 (ADR-0014 bỏ chia sẻ LAN và tải theo liên kết, không còn E4, E5; đo proxy làm ở mỗi lần phát hành theo `docs/vi/PHAT-HANH.md`). Trước đó (03/12/2026: mã + khai xong ở PR NB1R; còn ADR-0009 chờ chủ dự án duyệt, đo máy bay/proxy trước phát hành) - **Mức**: CAO - **Chuẩn**: bộ quy ước `v12.0.0`, `docs/adr/0008-du-lieu-tuyet-doi-o-thiet-bi.md`,
  `PRODUCT_POLICY.md` v5.0.0 mục 7, `APP_INTEGRITY.md` v2.0.0, `SECURITY_BASELINE.md` 12.8
- **Hạn**: trước bản phát hành kế tiếp của repo (cổng `check-standards.sh` 5f đang LƯU Ý, sẽ TRƯỢT khi có `network-egress.json`)

## 1. Quyết định chủ dự án (02/12/2026, D-NB1)

"Tuyệt đối - chỉ kiểm phiên bản": KHÔNG có đường đưa dữ liệu/tài nguyên người dùng lên internet. Mạng chỉ dùng: E1 GET bản kê phiên bản
có chữ ký, E2 tải gói đã ký, E3 cơ chế cửa hàng, E4 mạng nội bộ (`LOCAL_SYNC.md`), E5 ngoại lệ chức năng chính có ADR repo + chủ dự án
duyệt. Bỏ tài khoản/đăng nhập, telemetry, báo lỗi qua mạng (thay bằng "Xuất báo lỗi ra tệp"), chứng thực gửi máy chủ, SDK bên thứ ba có
mạng, phông/CDN tải lúc chạy, cấu hình từ xa. Pro: cửa hàng hoặc mã kích hoạt ngoại tuyến `.tsulic`.

## 2. Đo trên máy (02/12/2026, cổng egress với tệp khai tạm chỉ có `tsumind.com`/`github.com`)

34 vị trí - `www.hancom.co.kr` ×6, `www.idpf.org` ×5, `ns.google.com` ×3, `files` ×2, `raw.githubusercontent.com` ×2, `support.apple.com` ×1, `learn.microsoft.com` ×1, `fonts.google.com` ×1

Số đo là điểm khởi đầu: có thể gồm liên kết tài liệu, không gian tên định dạng tệp (khai `neutral_hosts`), công cụ dựng (khai
`scan_exclude` + lý do). Mỗi vị trí còn lại là một đường mạng phải gỡ hoặc khai đúng E1-E5.

## 3. Việc phải làm

- [x] Kiểm kê (ghi bảng vào mục Kết quả): mọi đường mạng (URL, client HTTP/WebSocket, SDK), tài khoản/đăng nhập, báo lỗi/telemetry,
  chứng thực app, phông/CDN, vị trí dữ liệu, `allowBackup`, quyền mạng Android.
- [ ] Lập Phase gỡ trong `docs/PLAN.md` (bản phát hành kế tiếp); sản phẩm đã có tài khoản trên máy chủ ⇒ thông báo trước + cho xuất + xoá
  theo Luật 91/2025/QH15, ghi nhật ký xoá (ADR-0008 mục 3); người đã mua Pro theo tài khoản ⇒ báo chủ dự án cấp `.tsulic`.
- [x] Chép `.standards/templates/network-egress.json` ra gốc repo, khai đúng; `.standards/scripts/check-network-egress.sh` đạt.
- [ ] Test chế độ máy bay (đủ tính năng trừ kiểm cập nhật) + đo proxy trước phát hành: 0 yêu cầu ngoài E1-E5.
- [x] Cần internet cho chức năng chính ⇒ ADR repo theo khuôn E5 (ADR-0008 mục 2.3) + chủ dự án duyệt, khai `exceptions`.
- [x] `/privacy`: "không thu thập, không gửi dữ liệu người dùng; mạng chỉ để kiểm phiên bản/tải cập nhật".
- [ ] Điền mục Kết quả, nhắn phiên điều phối.

## Kết quả (phiên repo điền)

Kiểm kê 03/12/2026 (grep `HttpClient`/`Socket`/`TcpListener`/`WebSocket`/URL + gói NuGet + cổng `check-network-egress.sh` v12.3.0):

| Đường | Mã | Đích | Loại | Xử lý |
| --- | --- | --- | --- | --- |
| Kiểm bản mới | `UpdateService`, `VersionGate` | `api.github.com`, `files.tsumind.com/phien-ban.json` | E1 | Giữ; tắt được ở Cài đặt |
| Tải gói cập nhật | `UpdateService.DownloadAsync` | `github.com` → `*.githubusercontent.com` | E2 | Giữ; SHA-256 + chữ ký ECDSA trước khi cài |
| Tải engine + dữ liệu OCR | `EngineInstaller`, `OcrLanguages`, `engines.json`, `ocr-languages.json` | GitHub (release bên thứ ba), `raw.githubusercontent.com`, `download.documentfoundation.org`, `sourceforge.net`, `conda.anaconda.org` | E2 | Giữ; SHA-256 ghim trong app đã ký; chỉ khi người dùng bấm cài. Khai `update_hosts`. Đề xuất sau: gương về `tsufiles-assets` cho mọi engine (gọn danh sách máy chủ) |
| Chia sẻ LAN (máy phục vụ trang cho điện thoại) | `Core/Share/ShareServer` | Thiết bị cùng mạng nội bộ | E4 | Giữ; tắt mặc định, chỉ nhận IP nội bộ, duyệt từng thiết bị. `local_network: true` |
| Tải tệp từ liên kết kéo thả | `Core/Web/WebDownloader`, `WebDrop` | Địa chỉ người dùng kéo | E5 | **Sửa**: tắt mặc định (`DownloadLinks`), bỏ tuỳ chọn mở mạng nội bộ, UA `TsuMIND/TsuFiles`; ADR-0009 (chờ duyệt) |
| Mở trình duyệt: trang phông | `App/Services/FontSources` | learn.microsoft.com, support.apple.com, fonts.google.com | Người dùng tự bấm | **Sửa**: bỏ `?query=<tên phông trong tài liệu>` (ADR-0008 2.2: không dữ liệu người dùng trong URL) |
| Mở trình duyệt: yêu cầu định dạng | `App/Services/FormatRequest` | github.com/issues/new | Người dùng tự bấm | **Sửa**: bỏ điền sẵn đuôi tệp trong URL; đuôi hiện trong thông báo của app |
| Mở trình duyệt: khác | About, Setup (`aka.ms` VC++), Lotus Share (`lotus.tsumind.com`), trang tải về | tĩnh | Người dùng tự bấm | Giữ |
| Lotus Share | `Core/Share/LotusShare` | Mở app Lotus Share cục bộ kèm đường dẫn | Không mạng | Giữ |
| Cầu nối GNOME | `GnomePointerBridge` | Unix socket cục bộ | Không mạng | Giữ (Linux tạm dừng) |
| DevTools Avalonia | `Program.cs` | localhost | Chỉ bản Debug | Giữ (`#if DEBUG`, gói không vào Release) |
| LibreOffice tự cập nhật liên kết trong tài liệu | `LibreOfficeProfile` | - | Đã chặn | `BlockUntrustedRefererLinks`, Writer/Calc không cập nhật liên kết |
| SVG tài nguyên ngoài | `SvgRenderer` | - | Đã chặn | `ResolveExternal*` = Local/None |
| FFmpeg playlist | - | - | Đã chặn bởi FFmpeg | Giao thức `file` lồng chỉ cho `file,crypto,data` |
| Tài khoản/đăng nhập, telemetry, báo lỗi qua mạng, cấu hình từ xa, SDK mạng, phông/CDN lúc chạy | - | - | Không có | Phông đóng gói (`TsuFilesFontCollection`); không gói Sentry/AppCenter/Firebase |

Không gian tên định dạng (hancom, idpf, daisy, gribuser, topografix, opengis, ns.google, openoffice, apple DTD) khai `neutral_hosts`;
`tools/**` (công cụ nhà phát triển) + `website/scripts/**` (script dựng website chạy trên CI) khai `scan_exclude`. Không có tài khoản trên
máy chủ nào ⇒ không cần thông báo xoá theo Luật 91/2025/QH15. Cổng `check-network-egress.sh`: ĐẠT.

Còn lại: 👤 duyệt ADR-0009; đo chế độ máy bay + proxy trên Windows trước bản phát hành kế (`docs/vi/PHAT-HANH.md` bước 1).
