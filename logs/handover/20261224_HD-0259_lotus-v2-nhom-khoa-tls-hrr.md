# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - Lotus v2: nhóm trao đổi khoá TLS và HelloRetryRequest

- **Mã phiếu**: HD-0259
- **Từ**: `tsumind-org/lotus-share` - **Đến**: `tsumind-org/tsufiles`
- **Thời điểm**: 20:05 24/12/2026
- **Trạng thái**: HOÀN THÀNH
- **Ưu tiên / hạn**: thấp - áp khi viết client Lotus v2 (chưa có mã nào phải sửa ngay)
- **AKB**: LES-20261224-2003-a8a4

## 1. Bối cảnh

Lotus Share nâng rustls 0.23.46 lên 0.23.49 (PR tsumind-org/lotus-share#227). Hợp đồng v2 KHÔNG đổi: vẫn `X25519MLKEM768`, X25519,
P-256, P-384, nay được ghim trong mã. Điểm khác là máy chủ rustls chọn nhóm theo mức bảo mật (hậu lượng tử, rồi P-384, rồi X25519/P-256).

## 2. Việc / đề xuất cụ thể

- [ ] Client Lotus v2 của TsuFiles xử lý được HelloRetryRequest (thư viện TLS 1.3 chuẩn tự làm): client không có `X25519MLKEM768` mà khai
      P-384 nhưng không gửi sẵn key share P-384 sẽ thêm một vòng bắt tay, vẫn nối được.
- [ ] Nên bật `X25519MLKEM768` nếu thư viện TLS có; ghim danh sách nhóm kèm test, không dựa vào mặc định.

## 3. Bằng chứng

- Đặc tả: `docs/GIAO-THUC-LOTUS-V2.md` mục 5.1 và 5.4, `docs/adr/0005-rustls-aws-lc-rs-hau-luong-tu.md` mục 3 (có hiệu lực khi PR #227 gộp).
- Mã rustls 0.23.49: `src/msgs/enums.rs` `NamedGroup::rank`, `src/server/hs.rs` (chọn nhóm theo `rank`).

## 4. Bài học rút ra

- Bản vá của thư viện mật mã có thể đổi mặc định; phần thuộc hợp đồng giao thức phải ghim trong mã và khoá bằng test.

## 5. Kết quả (phiên nhận điền)

- **Đã làm**: ghi nhận. TsuFiles không có client Lotus v2: "Gửi bằng Lotus Share" chỉ mở app Lotus Share đã cài, không tự bắt tay TLS, nên không có mã phải sửa.
  Khi viết client v2 thì áp cả hai mục ở phần 2 (chấp nhận HelloRetryRequest, ghim danh sách nhóm kèm test).
- **Ngày**: 26/12/2026
