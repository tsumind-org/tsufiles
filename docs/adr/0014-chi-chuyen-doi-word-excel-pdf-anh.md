# ADR-0014: Chỉ chuyển đổi Word, Excel, PDF và ảnh; giao diện tối giản

- **Trạng thái**: Chấp nhận - 27/12/2026 (chủ dự án yêu cầu và chốt ba lựa chọn cùng ngày; phần còn lại ủy quyền agent chọn theo nhu cầu
  của cơ quan hành chính nhà nước). Kế hoạch: `docs/PLAN.md` Phase TG8a đến TG8e.
- **Thay thế một phần**: danh sách định dạng giữ lại ở Phase TG4; ADR-0004 phần chia sẻ qua điện thoại; ADR-0009 (tải tệp từ liên kết kéo thả).

## 1. Bối cảnh

Bản 26.12.2602 nhận 216 định dạng, có 11 trang trong cửa sổ chính và hơn 10 cửa sổ công cụ (cắt video, che ảnh, chú thích, sửa metadata...).
Người dùng ở cơ quan chỉ cần đổi văn bản, bảng tính, PDF, bản scan và ảnh chụp cho đúng. Phần thừa làm khó tìm việc cần làm, tăng thời gian
dựng và kiểm thử, tăng số bộ đọc phải xử lý tệp không tin cậy.

## 2. Quyết định

1. **Đầu vào**: DOCX, DOC, XLSX, XLS, PDF (có lớp chữ hoặc scan) và ảnh thường gặp từ máy scan, điện thoại, chụp màn hình: JPG, PNG, TIFF, BMP,
   WEBP, HEIC, GIF.
2. **Đầu ra**: chỉ DOCX, XLSX, PDF.
3. **Vòng chọn** giữ cách kéo tệp như cũ, một mặt, không tuỳ biến:

   | Tệp thả vào | Lát |
   | --- | --- |
   | PDF | Word, Excel, PDF tìm kiếm được, Gộp thành một PDF |
   | DOCX, DOC | PDF, Word, Gộp thành một PDF |
   | XLSX, XLS | PDF, Excel, Gộp thành một PDF |
   | Ảnh | PDF, Word, Excel, PDF tìm kiếm được, Gộp thành một PDF |
   | Nhiều loại lẫn nhau | PDF, Gộp thành một PDF |

4. **Cửa sổ chính còn 4 trang**: Trang chủ, Cài đặt, Công cụ chuyển đổi, Giới thiệu.
5. **Theo dõi thư mục giữ lại**, nằm trong trang Cài đặt.
6. **Bỏ**: preset và vòng chọn tự tạo, công cụ sửa ảnh, video, PDF, chia sẻ qua điện thoại, nút Lotus Share, tải tệp từ trình duyệt, trang Phím tắt,
   Lĩnh vực, Giao diện (Cài đặt còn chọn Sáng, Tối, Theo hệ thống).
7. **Ảnh sang Word hoặc Excel luôn nhận dạng chữ**. Tệp Word chỉ chứa một tấm ảnh không phải là kết quả chuyển đổi.

## 3. Dữ liệu của bản đã cài

- Thư viện preset luôn là bộ dựng sẵn. `presets.json` và `profiles.json` của bản cũ nằm lại trên đĩa, không dùng tới, không xoá.
  Mỗi lần mở, ứng dụng chỉ tìm trong `presets.json` mật khẩu PDF dạng chữ thường (bản tới 26.12.1601 ghi) và gỡ nó đi.
- Thư mục đang theo dõi bằng preset đã bỏ sẽ bị tắt và chờ người dùng chọn đích mới, không tự đổi sang định dạng khác.
- Thư mục đang theo dõi bằng preset có đặt mật khẩu PDF cũng bị tắt, vì bản này không đặt mật khẩu cho PDF nữa.
  Không đọc được `presets.json` thì tắt mọi thư mục theo dõi có đích PDF.
- Lịch sử chuyển đổi giữ nguyên, kể cả giới hạn số mục lớn hơn mặc định.

## 4. Phương án đã cân nhắc

- **Chỉ ẩn khỏi giao diện, giữ mã**: nhanh hơn nhưng vẫn phải vá bảo mật và chạy test cho phần không ai dùng. Không chọn.
- **Bỏ vòng tròn, dùng ba nút trong cửa sổ chính**: chủ dự án chọn giữ vòng tròn, người dùng cũ không phải học lại.

## 5. Hệ quả

- Người dùng video, nén, CAD, bản đồ, sách điện tử, PowerPoint mất tính năng khi cập nhật; ghi chú phát hành phải nói rõ.
- Không phát hành giữa chừng: chỉ phát hành sau khi TG8a đến TG8e xong, để người dùng đổi thói quen một lần.
- Khôi phục: lấy lại mã từ thẻ `v26.12.2602`.
