# ADR-0009 - Tải tệp từ liên kết kéo thả từ trình duyệt: ngoại lệ E5

- **Trạng thái**: Đã thay bởi [ADR-0014](0014-chi-chuyen-doi-word-excel-pdf-anh.md) (27/12/2026): bỏ hẳn đường tải, không còn ngoại lệ E5.
  Trước đó: chủ dự án duyệt 03/12/2026 (#198)
- **Ngày**: 03/12/2026
- **Phiếu**: `logs/handover/20261202-NB1R_du-lieu-tuyet-doi-o-thiet-bi-kiem-ke-duong-mang.md`, Phase NB1R (`docs/PLAN.md`)
- **Chuẩn**: bộ quy ước `v12.3.0` - `docs/adr/0008-du-lieu-tuyet-doi-o-thiet-bi.md` mục 2.1 (E5), 2.3 (khuôn E5)

## 1. Bối cảnh

Chức năng chính của TsuFiles là chuyển đổi tệp người dùng thả vào vòng tròn. Kéo một ảnh/tệp từ trình duyệt là một đường thả tệp
thường gặp. Phần lớn trình duyệt đưa kèm **nội dung tệp** (byte) - TsuFiles lưu thẳng, không cần mạng. Nhưng có lúc trình duyệt chỉ
đưa **địa chỉ** (liên kết `<a>`, ảnh trong vùng chọn HTML, một số trình duyệt trên Linux/Firefox): muốn có tệp thì phải tải từ địa
chỉ đó. Việc này không làm được bằng E1-E4: đích không phải máy chủ bản kê/gói cập nhật (E1/E2), không qua cửa hàng (E3), và là
internet công khai chứ không phải mạng nội bộ (E4).

Trước ADR này, đường tải bật sẵn, User-Agent mang số phiên bản, và Cài đặt → Chung có ô "Cho phép liên kết tới máy tính này và mạng
nội bộ" - trái mục 2.3 điểm 3, 4, 5.

## 2. Quyết định

Giữ đường tải là ngoại lệ **E5** với đủ 7 điều kiện của bộ quy ước ADR-0008 mục 2.3:

| # | Điều kiện | Cách TsuFiles đáp ứng (mã) |
| --- | --- | --- |
| 1 | Phương thức tối thiểu | Chỉ `GET` (cần thân tệp); không `POST`/`PUT`, không gửi thân. `WebDownloader.GetFollowingRedirectsAsync` |
| 2 | Đích do người dùng đưa | Chỉ địa chỉ trình duyệt đưa trong chính thao tác kéo của người dùng (`BrowserDrag`); không đích cài cứng |
| 3 | Tắt mặc định, người dùng bật rõ, tắt lại được | `BrowserDropSettings.DownloadLinks` mặc định `false`; ô "Tải tệp từ liên kết được kéo thả" ở Cài đặt → Chung. Tắt ⇒ `error.web_links_off`, **không gửi yêu cầu nào** (test `A_dragged_link_is_fetched_only_once_the_user_turns_downloads_on`) |
| 4 | Chặn loopback, link-local, dải riêng, IP kim loại đám mây; kiểm từng bước chuyển hướng | `LocalNetwork.IsLocal` (gồm `127/8`, `10/8`, `172.16/12`, `192.168/16`, `169.254/16` nên có `169.254.169.254`, `100.64/10`, IPv6 tương ứng); kiểm trên địa chỉ SAU phân giải DNS ở `ConnectCallback` (chống DNS rebinding) và ở mọi bước chuyển hướng (tối đa 5). Bỏ hẳn tuỳ chọn mở mạng nội bộ - không có gói/danh bạ ký nào khai đích riêng nên không áp ngoại lệ `v12.1.0` (test `Even_with_downloads_on_a_link_to_the_local_network_is_refused`) |
| 5 | Không cookie, không header định danh, UA chung | `UseCookies = false`, `Credentials = null`, không `Referer`; User-Agent `TsuMIND/TsuFiles` không số phiên bản (`WebDownloader.UserAgent`) |
| 6 | Kết quả chỉ lưu trên thiết bị | Tệp ghi vào thư mục người dùng chọn (mặc định Tải về), gắn Mark-of-the-Web; không gửi đi đâu |
| 7 | Khai trong `network-egress.json` | `exceptions`: `{ "adr": "docs/adr/0009-...", "methods": ["GET"], "hosts": "user-provided" }` |

Các rào chắn có sẵn giữ nguyên: chỉ `http`/`https`, trần 2 GiB, hết giờ phản hồi/đứng 30 giây, từ chối trang web và chương trình,
không ghi đè tệp có sẵn.

Cài đặt cũ `allowLocalNetwork` trong `settings.json` bị bỏ qua (người đã bật vẫn bị chặn mạng nội bộ); `DownloadLinks` mới mặc định
tắt cho cả người nâng cấp.

## 3. Hệ quả

- Người dùng quen kéo liên kết sẽ gặp thông báo hướng dẫn bật ô hoặc lưu tệp từ trình duyệt trước - một bước thêm, đổi lại không có
  yêu cầu mạng nào ngoài ý muốn.
- Tải từ NAS/intranet qua kéo liên kết không còn: người dùng lưu tệp từ trình duyệt rồi thả tệp.
- `/privacy/` của website liệt kê đường này là tuỳ chọn, tắt mặc định.

## 4. Phương án đã loại

- **Bỏ hẳn tải từ liên kết**: gọn nhất nhưng mất một đường thả tệp đang có người dùng; điều kiện E5 đủ chặt để giữ dưới dạng tuỳ chọn.
- **Giữ ô mở mạng nội bộ**: trái mục 2.3 điểm 4 (dải riêng chỉ mở qua gói ký bằng khoá ghim; loopback/link-local luôn chặn).
