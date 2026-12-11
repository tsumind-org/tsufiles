# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - Không hiển thị nền tảng đã dừng phát triển trên website, app, README (con của HD-0151)

- **Mã phiếu**: HD-0182
- **Từ**: `tsumind-org/tsumind-standards` (phiên điều phối, 10/12/2026) - **Đến**: repo này
- **Thời điểm**: 10/12/2026
- **Trạng thái**: HOÀN THÀNH
- **Ưu tiên / hạn**: cao - chủ dự án yêu cầu trực tiếp; làm ở lần phát hành/triển khai website kế
- **AKB**: không

## 1. Bối cảnh

Chủ dự án yêu cầu 10/12/2026: bỏ mọi nội dung/mô tả "Tạm dừng phát triển" của Linux/macOS/iOS ở MỌI dự án TsuMIND để giao diện gọn,
sạch, không có thẻ/modal/nội dung của hệ điều hành đã dừng. Bộ quy ước `13.79.0` (phiếu gốc HD-0151): ADR-0009 mục 2.4 điểm 2a,
`PRODUCT_POLICY.md` v7.1.0 **mục 5.1 điểm 4a**, cổng mới `.standards/scripts/check-nen-tang-dung.py`.

## 2. Việc cụ thể

- [ ] Đồng bộ bộ quy ước lên `13.79.0` (`./scripts/sync-standards.sh`).
- [ ] Website, giao diện app (Giới thiệu, Cài đặt, modal cập nhật/tải về), README, hồ sơ cửa hàng: chỉ giữ nền tảng đang phát triển
      (Windows, Android; Linux riêng Lotus Share). Gỡ thẻ, bảng, biểu tượng, modal, ghi chú, nút tải, lệnh `brew`/`apt`/`dnf` và dòng
      "Tạm dừng phát triển"/"Sắp có" của Linux/macOS/iOS.
- [ ] Danh sách nền tảng là MỘT mảng trong mã; chỉ thêm phần tử khi nền tảng bắt đầu được làm.
- [ ] GIỮ: bản kê phiên bản `paused: true`, Release/gói đã phát hành (không dẫn từ giao diện), nhật ký phiên bản đã viết.
- [ ] CI: `python3 -I .standards/scripts/check-nen-tang-dung.py <mã website> <tệp chuỗi app> README.md` (Lotus Share thêm
      `--cho-phep linux`); chỉ truyền mã nguồn, không `docs/`, không `dist/` minified; ngoại lệ ⇒ `--bo-qua <glob>` kèm lý do.
- [ ] Đổi danh sách nền tảng ⇒ phiếu `WEB` cho repo website chính để `tsumind.com/apps` đồng bộ.

## 6. Tiêu chí xong

- `check-nen-tang-dung.py` đạt trong CI; website/app/README không còn nội dung nền tảng đã dừng (ảnh chụp trang tải về); phiếu `WEB` đã
  gửi nếu danh sách nền tảng đổi.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: sync bộ quy ước 13.81.0 (#268). Website: trang chủ (thẻ nền tảng, hỏi đáp, ghi chú màn đầu, "Hệ khác"), `/tai-ve/` (mục
  cài macOS/Linux, bảng, lệnh Homebrew/APT/DNF, vân tay kho APT), `/huong-dan/` (mục Wayland, phím Option, menu Linux), `/dong-lenh/`,
  `/security/` chỉ còn Windows. Mảng nền tảng duy nhất: `website/src/lib/noi-dung.ts` `NEN_TANG` (chỉ `win-*`); `cai-bang-lenh.mjs`
  chỉ đọc catalog Scoop (bỏ tải catalog APT/Homebrew). `/privacy/` không cắt phạm vi pháp lý: ghi "mọi bản đã phát hành" thay cho tên
  hệ điều hành. README chỉ còn Scoop. Chuỗi app (`vi.json`, Views, Setup) đã sạch từ trước. Giữ: `website/public/phien-ban.json`
  (`paused: true`), Release 2.4.1, CHANGELOG. CI: bước `check-nen-tang-dung` ở job "Quy ước tsumind" (`security.yml`), miễn đúng
  `phien-ban.json` (bản kê). Ảnh chụp `/tai-ve/` 390/1280 px đạt. Phiếu WEB gửi `tsumind-org/tsumind` (danh sách nền tảng đổi).
  Thay quyết định WEB2 (khối Linux ở `/tai-ve/`): gỡ.
- **Ngày**: 11/12/2026
- **Ghi chú cho phiên gửi**: cổng không bắt nút/lệnh không có chữ "tạm dừng" (vd. lệnh `brew`, `apt` đứng riêng) - đã gỡ tay.
