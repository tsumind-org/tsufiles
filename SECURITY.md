# Chính sách bảo mật - TsuFiles

## Phiên bản được hỗ trợ

Chỉ bản phát hành mới nhất (trang tải về: <https://files.tsumind.com/download/>) nhận bản vá bảo mật.

## Báo cáo lỗ hổng

**Không mở issue công khai.** Gửi thư riêng tới <security@tsumind.com>. Đang xem repo trên GitHub thì cũng có thể dùng
nút **Report a vulnerability** ở tab Security (báo cáo riêng tư).

Vui lòng gửi kèm: phiên bản, hệ điều hành, tệp mẫu (nếu có thể chia sẻ) hoặc các bước tái hiện, và mức ảnh hưởng.

Cam kết phản hồi: xác nhận đã nhận trong **3 ngày làm việc**, đánh giá ban đầu trong **7 ngày**, bản vá cho lỗi
nghiêm trọng (thực thi mã, ghi tệp ngoài thư mục đích, vượt qua kiểm tra chữ ký cập nhật) sớm nhất có thể.

Lỗ hổng cũng ảnh hưởng tới một dự án mã nguồn mở khác sẽ được báo cho dự án đó theo cách công bố có phối hợp,
sau khi bạn đồng ý.

## Quy trình xử lý và ghi công

1. Xác nhận đã nhận, tái hiện và đánh giá mức nghiêm trọng trong bản nháp advisory riêng tư.
2. Sửa kèm test hồi quy rồi phát hành bản mới.
3. Sau khi có bản vá, ghi vào `CHANGELOG.md` và công bố advisory của GitHub nếu bản đã phát hành bị ảnh hưởng.
4. Người báo cáo được **ghi công theo tên họ chọn** trong advisory và ghi chú phát hành, trừ khi họ muốn ẩn danh.

## Phạm vi đặc biệt quan tâm

- Xử lý tệp không tin cậy (PDF, Office, ảnh, video, tệp nén, email) dẫn tới thực thi mã, đọc/ghi tệp ngoài ý muốn
  (path traversal, "zip slip"), tải tài nguyên mạng khi đang chuyển đổi, hoặc từ chối dịch vụ.
- Chuỗi cập nhật: tải, kiểm SHA-256, chữ ký ECDSA của SHA256SUMS.
- Tải engine tùy chọn (FFmpeg, LibreOffice, Pandoc, ...): kiểm SHA-256 ghim sẵn.

Mô hình mối đe dọa và các lớp phòng thủ: [docs/vi/KIEN-TRUC-BAO-MAT.md](docs/vi/KIEN-TRUC-BAO-MAT.md).
