# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - Chuẩn giao diện chung cho mọi app, màu được trùng (bộ quy ước 13.77.0)

- **Mã phiếu**: HD-0146
- **Loại**: HD (đổi hợp đồng dùng chung)
- **Từ**: `tsumind-org/tsumind-standards` (phiên điều phối) - **Đến**: `tsumind-org/tsufiles`
- **Thời điểm**: 10/12/2026
- **Trạng thái**: HOÀN THÀNH 16/12/2026 - R2g, R2h xong, đã phát hành; không làm mờ nền vì Avalonia không hỗ trợ trong cùng cửa sổ
- **Ưu tiên / hạn**: vừa - lần phát hành kế có sửa giao diện
- **Phiếu liên quan**: HD-0136, [ADR-0033](https://github.com/tsumind-org/tsumind-standards/blob/main/docs/adr/0033-mau-duoc-trung-chuan-app-chung.md)

## 1. Bối cảnh

Chủ dự án chốt 10/12/2026: sản phẩm được dùng màu trùng nhau, chỉ bố cục website phải khác; mọi app máy tính, di động, tool dùng một chuẩn
tối giản có bóng mềm, kính nhẹ và nút gradient dịu. Giữa hai app chỉ khác màu chính, logo, nội dung.

## 2. Việc cụ thể

- [ ] Đồng bộ bộ quy ước lên `13.77.0` trở lên, sinh lại mọi tệp phụ thuộc token. Bộ sinh hoặc test kiểm danh sách vai trò cố định thì thêm
      `primary-from`, `primary-to`, `primary-shadow`, `highlight`.
- [ ] App theo `DESIGN_SYSTEM.md` mục 5.1: nút chính gradient cùng tông, bo góc và bóng ở khối `app`, kính mờ chỉ ở thanh đầu, menu, hộp thoại;
      tương phản cao hoặc tắt trong suốt thì nền đặc. Mẫu: `.standards/templates/app-ui/`. Flutter dùng `tsumind_ui` khi có bản mới (HD-0138).
- [ ] App web (Tauri) đặt `data-platform="desktop"`: bo góc, phông tiêu đề, bóng đổi ngay khi đồng bộ ⇒ xem lại màn hình, chạy lại ảnh vàng.
- [ ] Làm ở lần phát hành kế có sửa giao diện, không phát hành riêng để đổi kiểu. Repo fork chỉ áp cho màn hình của mình.
- [ ] Website: giữ màu và bố cục hiện tại; nút chính `SHOULD` dùng `var(--button-gradient)`. Không có app có giao diện ⇒ ghi `na` ở mục 7.

## 3. Bằng chứng

- Bản phát hành: https://github.com/tsumind-org/tsumind-standards/releases/tag/v13.77.0
- Token cũ không đổi giá trị ở sản phẩm nào ngoài `tmylink`.

## 4. Bài học rút ra

- Hiệu ứng kính và gradient phải đo tương phản ở điểm xấu nhất; `forced-colors` ép màu nhưng giữ alpha nên phải tự đặt nền đặc.

## 6. Tiêu chí xong

- Việc ở mục 2 xong hoặc ghi `na` kèm lý do; cổng token và ảnh vàng đạt.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: bộ quy ước đã ở 13.84.1. Chỉ áp cho kiểu Cú đêm (NightOwl, mặc định); Soft/MaterialYou của upstream giữ nguyên
  (repo fork chỉ áp cho màn hình của mình). `StandardTokens` đọc thêm `app.radius`, `app.<chế độ>`. `NightOwlPalette`: nút chính (`Button.accent`)
  gradient dọc `primary-from`→`primary-to` (giữ nguyên khi rê/nhấn), viền sáng trong `button-edge`, bóng `0 6 14` màu `primary-shadow`
  (`Soft.axaml`: nhấn/vô hiệu bỏ bóng); bo góc nút và ô nhập 10, thẻ và hộp thoại 14 (`app.radius`) - nên ẩn thanh "độ mềm" ở Cú đêm.
  Test `NightOwlThemeTests`: gradient = token ở 3 trạng thái, chữ ≥ 4.5:1 trên cả hai đầu, bo góc không đổi theo độ mềm đã lưu.
  R2h (11/12): kính `app.glass` ở menu thả + menu ngữ cảnh, nền đặc khi tương phản cao/tắt trong suốt (test `StandardTokensTests`); không blur vì Avalonia không hỗ trợ trong cửa sổ; thanh đầu/hộp thoại giữ nền đặc (có ô nhập). Chưa làm: ảnh chụp trước/sau Sáng/Tối; kiểm Windows thật ở R4.
- **Ngày**: 11/12/2026
- **Ghi chú cho phiên gửi**:
