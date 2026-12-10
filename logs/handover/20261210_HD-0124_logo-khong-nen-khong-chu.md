# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - Logo giao diện không nền, không chữ thừa (con của HD-0092)

- **Mã phiếu**: HD-0124

- **Mã phiếu**: (tsu-phieu điền)
- **Từ**: `tsumind-org/tsumind-standards` (phiên điều phối, 10/12/2026) - **Đến**: repo sản phẩm này
- **Thời điểm**: 12:50 10/12/2026
- **Trạng thái**: HOÀN THÀNH
- **Ưu tiên / hạn**: vừa - lần phát hành kế (hoặc trước khi đổi logo/website)
- **AKB**: không

## 1. Bối cảnh

Chủ dự án yêu cầu 10/12/2026: logo trong thẻ app ở `tsumind.com` + `/apps` và ở MỌI website/phần mềm/tool/app phải bỏ màu nền
và chữ không cần thiết trong ảnh, vẫn sắc nét, đồng bộ toàn hệ. Bộ quy ước `13.75.0` (phiếu gốc HD-0092): `BRAND_ASSETS.md` v4.9.0
**mục 15.1** + cổng mới `.standards/scripts/check-logo-nen.py` (có sau khi đồng bộ bộ quy ước).

## 2. Việc cụ thể

- [x] Đồng bộ bộ quy ước lên `13.75.0` (`./scripts/sync-standards.sh`).
- [x] Logo nguồn của sản phẩm: **SVG** (ưu tiên) hoặc PNG/WebP lossless **nền trong suốt** >= 512 px; KHÔNG nền màu/ô nền bo góc/khung,
      KHÔNG chữ (tên, khẩu hiệu) trong ảnh - tên đặt bằng chữ giao diện cạnh logo. Thiếu tương phản trên nền Sáng/Tối ⇒ thêm `-light`
      (+ `-adaptive.svg` khi cần một tệp). Làm ở kích thước gốc, không phóng to, không nén mất dữ liệu (mục 15.1 điểm 3).
- [x] Logo dùng trên website sản phẩm + giao diện app (header, Giới thiệu, khay...) theo cùng tệp nguồn. Icon hệ điều hành/cửa hàng
      (launcher Android, `.ico`, apple-touch, maskable, og-image, ảnh cửa hàng) giữ nền đặc, sinh TỪ logo trong suốt (mục 15.1 điểm 1).
- [x] CI: thêm bước `python3 -I .standards/scripts/check-logo-nen.py <thư mục logo nguồn + logo web>` (WebP/AVIF cần cài Pillow ghim
      bản trong job). Ngoại lệ ngoài danh sách mặc định ⇒ `--bo-qua <glob>` kèm lý do trong tài liệu brand của repo.
- [x] Gửi phiếu `WEB` tới repo website chính `tsumind-org/tsumind` (mẫu `PHIEU_WEBSITE_CHINH.md`) kèm URL/đường dẫn logo trong suốt để
      thẻ app ở `tsumind.com` lấy về (`apps/frontend-main/public/eco/`).

## 3. Bằng chứng

- Chạy thử cổng trên `apps/frontend-main/public/eco/` của website chính 10/12/2026: TsuScan (`scan.webp`, ô nền #112846) và 6 game
  (`game-*.webp`) còn ô nền; 14 tệp WebP chỉ 128 px (bản phục vụ - nguồn cần >= 512 px).

## 4. Bài học rút ra

- Logo nằm ở nhiều nơi (thẻ app, menu hệ sinh thái, website sản phẩm, icon app) - một tệp nguồn ở repo sản phẩm + một chuẩn tệp + một
  cổng kiểm giải quyết tận gốc, thay vì mỗi nơi tự tách nền một kiểu.
- Dò "4 góc đục" bỏ sót ô nền bo góc (góc trong suốt) - cổng dò thêm vòng viền thụt 8% cạnh.

## 6. Tiêu chí xong

- `check-logo-nen.py` đạt trong CI của repo; logo giao diện không nền, không chữ; phiếu `WEB` đã gửi website chính.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: PR #260 - sync 13.76.0; vẽ lại logo thành `assets/brand/tsufiles-mark.svg` (nguồn cũ cắt từ ảnh bìa, chỉ ~160 px), chủ dự
  án duyệt hình; sinh lại icon, favicon, huy hiệu, og-image; bước CI `check-logo-nen` trong `security.yml` (5 logo, 0 vi phạm);
  production `files.tsumind.com/brand/tsufiles-mark.svg` giống tệp nguồn. Phiếu WEB-0022 gửi `tsumind-org/tsumind`.
- **Ngày**: 10/12/2026
- **Ghi chú cho phiên gửi**: cổng chỉ quét SVG/PNG nên CI không cần Pillow; `--bo-qua 'assets/brand/source/*'` (ảnh bìa tham chiếu, lý do ở
  `assets/brand/README.md`).
