# ADR-0062: Không chủ động gửi hồ sơ cho cơ quan nhà nước; nội dung và bản quyền thuộc TsuMIND

- **Trạng thái**: CHẤP NHẬN - chủ dự án quyết ngày 25/12/2026 (phiếu `HD-0282`), bộ quy ước `v13.177.0`
- **Ngày**: 28/12/2026
- **Sửa**: [ADR-0044](0044-he-thong-lam-viec-nhom-cua-to-chuc.md) mục 2.3 điểm 1, 2; mở rộng [ADR-0043](0043-danh-tinh-chu-so-huu-va-dong-ban-quyen.md) mục 3
- **Liên quan**: [`LEGAL_COMPLIANCE.md`](../LEGAL_COMPLIANCE.md), [`CERTIFICATION.md`](../CERTIFICATION.md), `AGENT_PROTOCOL.md` mục 6.9

## 1. Bối cảnh

Nhiều kế hoạch xếp việc nộp hồ sơ, gửi câu hỏi cho cơ quan nhà nước thành việc chờ chủ dự án, có nơi còn chặn cả Phase. Chủ dự án quyết định các dự án phục vụ nội bộ
nên không cần gửi thông tin hay thông báo cho cơ quan chuyên trách.

## 2. Quyết định

1. Agent `MUST NOT` tự gửi hồ sơ, báo cáo, tờ trình, thông báo hay câu hỏi cho cơ quan nhà nước, và `MUST NOT` ghi các việc đó thành việc chờ 👤 hay điều kiện chặn Phase.
2. Ngoại lệ: đăng ký và gửi biểu mẫu để lấy nhãn Tín nhiệm mạng, Chống lừa đảo, Bộ Công Thương.
3. Thông tin, dữ liệu, bản quyền của dự án thuộc `TsuMIND`. Dự án UBND ghi `UBND xã Núi Cấm` ở mọi chỗ hiển thị: website, mô tả, giới thiệu, siêu dữ liệu, chân trang, hồ sơ cửa hàng.
4. Dữ liệu thật của đơn vị dùng TsuTmyLINK được đưa lên máy chủ Cloudflare do TsuMIND vận hành khi máy chủ production dựng xong. Trang quyền riêng tư và bản rà độc lập ở ADR-0044 mục 2.3 vẫn bắt buộc.

## 3. Giới hạn khi áp dụng

Đây là phần phiên gửi và phiên điều phối bổ sung để câu chữ công khai đúng sự thật, không phải lời chủ dự án.

- **Mã của người khác**: repo fork và thư viện giữ nguyên dòng bản quyền, giấy phép gốc; chỉ thêm dòng `TsuMIND` cho phần mình viết.
- **Dữ liệu người dùng**: "dữ liệu thuộc TsuMIND" là dữ liệu và tài liệu do TsuMIND tạo. Trang công khai `MUST NOT` viết rằng dữ liệu người dùng tạo ra, hay văn bản của đơn vị, thuộc TsuMIND.
- **Lời công bố**: `MUST NOT` viết "đã được phê duyệt", "đã đăng ký" hay "không thuộc diện phải đăng ký" khi không có căn cứ.
- **Việc từ bên ngoài tới**: lộ dữ liệu, hoặc cơ quan nhà nước có yêu cầu, thì báo chủ dự án ngay (hạn 72 giờ và 24 giờ ở `LEGAL_COMPLIANCE.md`). Agent không tự trả lời.
- Quyết định này quy định agent làm gì. Nó không thay đổi nghĩa vụ mà pháp luật đặt ra, nếu có; chủ dự án tự quyết phần đó.

## 4. Hệ quả

- (+) Kế hoạch không còn bị chặn vì hồ sơ; quy tắc ghi chủ sở hữu giống nhau ở mọi nơi.
- (-) Nghĩa vụ nộp hồ sơ theo Luật 91/2025, nếu áp dụng cho sản phẩm phát hành công khai, không còn được agent nhắc. `LEGAL_COMPLIANCE.md` vẫn giữ phần tra cứu.
- `quansu-xanuicam` giữ dòng hiện tại theo ADR-0043 mục 3 điểm 4 tới khi chủ dự án quyết.
