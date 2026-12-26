# ADR-0057: Ngoại lệ "ô bản đồ từ máy chủ riêng của hệ" - La bàn

- **Trạng thái**: ĐÃ CHẤP NHẬN - chủ dự án duyệt trực tiếp 26/12/2026 ở phiên bộ quy ước, bộ quy ước `v13.161.0`
- **Ngày**: 26/12/2026
- **Liên quan**: [ADR-0008](0008-du-lieu-tuyet-doi-o-thiet-bi.md) mục 2.3, 2.6; [ADR-0037](0037-danh-ba-ky-so-va-may-chu-quan-tri-rieng.md);
  [`PRODUCT_POLICY.md`](../PRODUCT_POLICY.md) mục 7; repo `app-la-ban` ADR-0005 của repo đó

## 1. Bối cảnh

La bàn có tab Bản đồ. Bản đồ Việt Nam đủ chi tiết nặng hàng trăm MB nên không đóng gói vào app được; app tải từng ô của vùng đang xem, hoặc tải
trước một vùng để dùng ngoại tuyến. Đường này không khớp mục nào của danh sách đóng E1-E5:

- E2 là gói cập nhật đã ký, không phải dữ liệu tải theo vùng.
- E5 đòi đích do người dùng nhập và tắt mặc định, trong khi máy chủ bản đồ do nhà phát triển ghim sẵn.
- ADR-0037 dành cho dữ liệu một tệp có chữ ký; ô bản đồ là hàng nghìn tệp nhỏ, tải theo yêu cầu.

## 2. Quyết định

1. **Loại ngoại lệ mới**: sản phẩm mà bản đồ là một chức năng chính được tải ô bản đồ, kiểu vẽ và phông chữ của bản đồ từ máy chủ của hệ. Chỉ sản
   phẩm có dòng ở mục 4. Agent không tự thêm dòng; mỗi dòng `MUST` có chủ dự án duyệt.
2. Phông chữ của bản đồ là ngoại lệ của dòng cấm tải phông lúc chạy ở ADR-0008 mục 2.2. ADR-0008 vẫn áp nguyên cho mọi phần khác của app. Đây không phải tiền lệ cho dữ liệu khác hay cho máy chủ bản đồ của bên thứ ba.

### 2.1. Phía app (`MUST`)

- Chỉ `GET` qua HTTPS tới đúng máy chủ ở mục 4. Không cookie, token, thân yêu cầu, tham số hay header định danh người dùng hoặc máy.
- Không gửi vị trí, điểm mốc, tên hay ghi chú. Máy chủ chỉ thấy địa chỉ IP, thông tin trình duyệt mà thư viện bản đồ tự gửi, và số hiệu ô được
  hỏi. **Số hiệu ô cho biết vùng đang xem**, nên trang quyền riêng tư `MUST` nói rõ điều này, không được viết là "không gửi gì".
- Chỉ tải khi người dùng mở tab bản đồ hoặc bấm tải vùng. Không tải nền, không tải trước khi mở app.
- Mất mạng hoặc máy chủ hỏng thì mọi chức năng khác `MUST` chạy đủ, và vùng đã tải vẫn xem được.
- Dữ liệu nhận về chỉ để vẽ. `MUST NOT` dùng nó để đổi cấu hình, bật tính năng hay chạy mã.
- Ghi nguồn dữ liệu (OpenStreetMap) theo giấy phép; app không tự mở trang nguồn; nếu có mở thì phải theo `PRODUCT_POLICY.md` mục 3.9.

### 2.2. Phía máy chủ (`MUST`)

- Máy chủ chỉ phát bản đồ, tách khỏi mọi API khác. Không cơ sở dữ liệu, không bí mật, không đường ghi.
- **Ta không bật và không lưu nhật ký yêu cầu**: tắt mọi nhật ký và phân tích tắt được của máy chủ này; mã không ghi đường dẫn, IP hay tiêu đề, kể cả
  khi lỗi. Giới hạn tốc độ theo IP chỉ dùng bộ đếm tạm trong mã máy chủ, không dùng luật tường lửa (luật đó tạo sự kiện có IP và đường dẫn).
- Nhà cung cấp hạ tầng có thể giữ dữ liệu vận hành và sự kiện bảo mật theo thời hạn của họ, ta không tắt được hết. Trang quyền riêng tư `MUST` nói cả điều này.
- Mọi địa chỉ trong tệp kiểu vẽ (ô, phông, biểu tượng) chỉ trỏ về chính máy chủ này.
- Không đặt cookie. Đường dẫn lạ hoặc có tham số trả 404.

## 3. Cổng kiểm

`network-egress.json` khai `map_tiles`: `{ "adr": "docs/adr/<tệp>.md", "hosts": ["<máy chủ>"], "purpose": "..." }`, `kind` là `app`.
`check-network-egress.sh`:

- sản phẩm và máy chủ `MUST` khớp một dòng ở mục 4; ADR của repo `MUST` nhắc ADR-0057;
- máy chủ bản đồ không được khai ở danh sách khác, và sản phẩm khác nhắc tới nó thì trượt, kể cả khi đã khai miền cha;
- `http://`, `Uri.http` và tên miền con của máy chủ bản đồ đều trượt.

Cổng tĩnh không kiểm được việc máy chủ có ghi nhật ký hay không, app có gửi thêm gì hay không: cần test của repo và rà độc lập.

## 4. Sản phẩm được duyệt

| Repo | `product` | Máy chủ bản đồ | Ngày duyệt |
| --- | --- | --- | --- |
| `tsumind-org/app-la-ban` | `compass` | `compass-map.tsumind.com` | 26/12/2026 |

## 5. Phương án đã loại

- **Đóng gói bản đồ vào app**: làm bộ cài tăng hàng trăm MB.
- **Dùng máy chủ bản đồ của bên thứ ba**: bên đó thấy IP và vùng đang xem của mọi người dùng.
- **Bỏ tab Bản đồ**: mất chức năng chính mà chủ dự án muốn giữ.
- **Nới E5**: làm yếu khuôn chung của mọi sản phẩm để phục vụ một sản phẩm.

## 6. Hệ quả

- (+) La bàn giữ bản đồ và có cổng kiểm chặn mọi đường mạng ngoài danh sách.
- (-) Nhà cung cấp hạ tầng (Cloudflare) thấy địa chỉ IP và ô bản đồ được hỏi khi chuyển yêu cầu, dù ta không lưu. Trang quyền riêng tư phải nói điều này.
- (-) Khác ADR-0037, ô bản đồ không có chữ ký riêng, chỉ dựa vào HTTPS. Chấp nhận vì dữ liệu chỉ để vẽ.
- Ngoại lệ đích danh, không thêm mục vào E1-E5, nên bộ quy ước tăng MINOR.
