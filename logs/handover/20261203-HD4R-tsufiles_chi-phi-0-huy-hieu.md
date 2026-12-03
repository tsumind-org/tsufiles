# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - HD4R: Kế hoạch huy hiệu theo nguyên tắc chi phí 0 (C4, C9, C10, C11) cho `tsumind-org/tsufiles`

- **Mã phiếu**: 20261203-HD4R-tsufiles (`HD` - phiếu con của `20261203-HD4`, chủ dự án 03/12/2026)
- **Từ**: `tsumind-org/tsumind-standards` (phiên `tsudev-standards`) - **Đến**: `tsumind-org/tsufiles` (`~/projects/tsufiles`)
- **Thời điểm**: 03/12/2026
- **Trạng thái**: ĐÓNG (03/12/2026, sync 13.8.0)
- **Ưu tiên / hạn**: vừa - gộp vào cùng đợt với phiếu `HH1-tsufiles` (hạn 10/12/2026)
- **Chuẩn**: bộ quy ước `13.5.0` - `docs/CERTIFICATION.md` v1.1.0, ADR-0012 mục 2.8 (trước khi phát hành đọc trên nhánh `hd4-xd4-chi-phi-0-nhan-dien`)

## 1. Bối cảnh

Chủ dự án (03/12/2026): "Mục tiêu của mọi dự án là xây dựng và phát triển với chi phí 0 đồng." C4 Microsoft Store chỉ khi không tốn phí;
C9 xác minh tên miền `tsumind.com` cho cả hệ, ưu tiên sản phẩm hiện ra khi người dùng tìm kiếm; C10 nhãn hiệu, C11 quyền tác giả không cần.

## 2. Việc cần làm (chỉ repo này)

- [x] 1. Mục `## Kế hoạch huy hiệu` trong `docs/PLAN.md` (lập theo phiếu HH1): dòng **C10, C11** ghi
      `không áp dụng: có phí (nguyên tắc chi phí 0)`; chương trình có phí khác cũng vậy - KHÔNG hỏi lại chủ dự án (`CERTIFICATION.md` mục 1 điểm 5).
      Cổng `check-standards.sh` 5i (từ `13.5.0`) nhắc khi C10/C11 khác `không áp dụng`.
- [x] 2. App Windows: **C4** trạng thái `chưa (chỉ đường miễn phí)` - một tài khoản Partner Center chung cả hệ (👤), hồ sơ
      `docs/certification/microsoft-store.md`; **C6** chỉ SignPath Foundation (`CERTIFICATION.md` mục 2.1). Không phải app Windows ⇒ bỏ qua.
- [x] 3. Có website sản phẩm: đạt `CERTIFICATION.md` mục 2.2 điểm 2 - `sitemap.xml`, `robots.txt` có `Sitemap:` URL tuyệt đối, `<title>`/
      `meta description`/`og:*` đúng tên sản phẩm, `canonical`, JSON-LD `SoftwareApplication` (`offers` giá `0`). KHÔNG tự thêm bản ghi DNS hay
      thẻ xác minh Search Console (phiên điều phối xác minh Domain `tsumind.com` một lần). Website ra mắt/đổi URL ⇒ phiếu `WEB` như thường lệ.
- [x] 5. Sync bộ quy ước `13.5.0` khi đã phát hành (đã sync thẳng `13.8.0`, 03/12/2026).

## 4. Bài học rút ra

- Lọc danh mục huy hiệu theo nguyên tắc nền (chi phí 0, thứ tự nền tảng) ngay trong bộ quy ước để agent không hỏi lại cùng một câu ở từng repo.
- Xác minh công cụ tìm kiếm ở mức tên miền gốc rẻ hơn từng tên miền con và tránh mỗi repo tự thêm DNS.

## 6. Tiêu chí xong

Kế hoạch huy hiệu khớp mục 2; website (nếu có) đạt mục 2.2 điểm 2; mục 7 điền; nhắn phiên `tsudev-standards`.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: (1) C10/C11 đã ghi `không áp dụng: có phí` từ HH1. (2) C4 đổi thành `chưa (chỉ đường miễn phí)` + tài khoản Partner
  Center chung; C6 ghi rõ chỉ SignPath Foundation. (3) Kiểm production `files.tsumind.com` 03/12: `robots.txt` 200 có `Sitemap:` URL
  tuyệt đối, `sitemap.xml` 200 (14 `<loc>`), `<title>`/`description`/`og:*`/`canonical` ở `website/src/layouts/Trang.astro`, JSON-LD
  `SoftwareApplication` `offers.price` `0` ở `index.astro` - đạt, không đổi mã; không thêm DNS/thẻ Search Console.
- **Ngày**: 03/12/2026
- **Ghi chú cho phiên gửi**: mục 5 (sync 13.5.0) làm cùng đợt sync HD3 (>= 13.3.0) trước 10/12.
