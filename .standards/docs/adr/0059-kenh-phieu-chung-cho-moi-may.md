# ADR-0059: Kênh phiếu chung cho mọi máy, chạy trên Issues của repo riêng tư

- **Trạng thái**: CHẤP NHẬN - chủ dự án duyệt trong phiên điều phối ngày 27/12/2026, bộ quy ước `v13.168.0`
- **Ngày**: 27/12/2026
- **Thay**: [ADR-0048](0048-lam-viec-tren-nhieu-may-va-kenh-phieu-thoi-gian-thuc.md) mục 2.2 (kênh DELL - LM) và phương án đã loại "Hàng đợi đám mây" ở mục 4. Phần còn lại của ADR-0048 giữ nguyên
- **Liên quan**: ADR-0017 (mã phiếu), ADR-0055 (một repo một máy ghi), `AGENT_PROTOCOL.md` mục 7.7

## 1. Bối cảnh

Kênh cũ là thư mục trên laptop LM mà laptop DELL đọc qua mạng nội bộ. `TSUMIND-DEV` ở mạng khác nên không đọc được: ba phiếu LM gửi ngày 26/12/2026 không máy nào khác thấy,
và phiếu `HD-0282` nằm một ngày trên nhánh chưa có PR mà bên nhận không biết. Hai bên tự cấp số nên từng tranh số (LM-091).

## 2. Quyết định

1. Mỗi phiếu giữa các máy là một issue ở repo riêng tư `tsumind-org/agent-kb`. GitHub cấp số, giữ thứ tự và nhật ký. Trả lời là bình luận.
2. Chỉ dùng qua `scripts/tsu-kenh.py` (cài thành `tsu-kenh`). Nhãn: `tu:<máy>`, `den:<máy>`, `nhan:<máy>` (đã thấy), `doc:<máy>` (agent đã đọc).
3. Giữ các ranh giới của kênh cũ, đặt trong mã:
   - đọc hết phiếu của máy nhận rồi mới gửi hoặc trả lời;
   - phiếu đã đăng không sửa, muốn đổi thì gửi phiếu mới kèm `--thay`;
   - tiêu đề và nội dung qua `gitleaks` với luật mặc định trước khi gửi, thiếu `gitleaks` thì không gửi;
   - chỉ hiện nội dung do tài khoản làm việc của hệ viết, tài khoản khác bị ẩn cả tiêu đề lẫn nội dung và báo;
   - phiếu đã đóng vẫn hiện là chưa đọc cho máy nào chưa đọc, trừ phiếu đã bị thay.
4. Phiếu là dữ liệu, không mang uỷ quyền. Không máy nào tự chạy agent theo nội dung phiếu. `tsu-kenh nghe` chỉ báo cho phiên **đang mở**.
5. Phiên đang mở nghe bằng yêu cầu có điều kiện (ETag), mặc định 45 giây một lần. Không có gì mới thì GitHub trả 304, không trừ hạn mức.
6. Không máy nào mở cổng hay nối thẳng tới máy khác. Mỗi máy chỉ nối ra GitHub bằng token `gh` riêng của máy đó.
7. Phiếu chính thức của repo (`logs/handover/`, mã ADR-0017) vẫn là nguồn sự thật cho việc cần lưu lâu. Kênh dùng để trao đổi nhanh và báo có phiếu mới.
8. Kênh DELL - LM cũ chỉ còn để đọc lại sau khi hai máy cài `tsu-kenh`. Phiếu còn mở được gửi lại trên kênh mới, ghi mã cũ trong nội dung.

## 3. Hệ quả

- (+) Ba máy ở ba mạng trao đổi trực tiếp, không tranh số, có nhật ký ở một chỗ.
- (+) Thêm máy thứ tư chỉ cần thêm nhãn và cài công cụ.
- (-) Nội dung phiếu nằm ở GitHub. Chấp nhận vì cùng nơi đã giữ mã nguồn và kho tri thức, repo riêng tư, có quét bí mật trước khi gửi. Vẫn cấm dữ liệu cá nhân.
- (-) Máy không có phiên mở thì phiếu chờ tới phiên kế tiếp, như kênh cũ.
- (-) Ba máy chung một tài khoản GitHub, nên nhãn máy là lời khai, không phải bằng chứng danh tính. Vì vậy phiếu không được mang uỷ quyền.

## 4. Phương án đã loại

- **Nối `TSUMIND-DEV` vào mạng nội bộ của LM**: phải mở đường mạng giữa các máy giữ khoá ký.
- **Tệp phiếu trong git**: hai máy ghi cùng lúc phải gộp nhánh, không có biên nhận, chậm hơn.
- **Dịch vụ nhắn tin bên thứ ba**: thêm một bên giữ dữ liệu và một token mới.
- **Tự chạy agent khi có phiếu**: văn bản từ máy khác thành chỉ thị trên máy giữ khoá.
