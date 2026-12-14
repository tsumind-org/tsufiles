# ADR-0013: Số trên trang in bảng tính dùng dấu phân cách tiếng Việt

- **Trạng thái**: Chấp nhận - 14/12/2026 (Phase TG5, `docs/PLAN.md`; agent tự chọn theo bộ quy ước `AGENT_PROTOCOL.md` mục 6.5,
  không đổi giao diện hay hợp đồng dòng lệnh).
- **Phạm vi**: `src/TsuFiles.Engines/Office/Sheets/NumberFormatter.cs`, `src/TsuFiles.Engines/Hwp/Hwpx/SheetDocument.cs` - mọi đường
  bảng tính (XLSX/XLS/ODS/CSV/TSV) → tài liệu dựng sẵn qua `DocumentReaders` (HWPX, DOCX, PDF qua rhwp).

## 1. Bối cảnh

- Trong mã định dạng số của Excel, `,` và `.` là chỗ giữ dấu phân cách theo vùng của Windows. Excel trên máy vùng vi-VN in `#,##0`
  thành `2.370` và `0.0` thành `3,0`. Đường dựng sẵn in `2,370` / `3.0` (dấu phân cách bất biến).
- Đo 14/12/2026 trên bộ mẫu thật (Phase TG5): tệp "Báo cáo An Lợi" chỉ đạt thu hồi chữ 0,891 so với bản Excel, phần lệch gần hết
  là số. Người đọc Việt Nam đọc `2,370` là "hai phẩy ba bảy" - sai giá trị, không chỉ sai kiểu.
- Sản phẩm chỉ làm tiếng Việt, không dò ngôn ngữ hệ thống (bộ quy ước ADR-0021).
- `SheetCell.Text` còn đi ra CSV (`CsvFormat`) - đầu ra cho máy đọc và script; đổi dấu ở đó làm hỏng dữ liệu người dùng đang nhập
  sang nơi khác.

## 2. Quyết định

1. **Chỉ đầu ra cho người đọc đổi dấu**: `SheetDocument.Shown` (dùng khi `DocumentReaders` dựng tài liệu từ bảng tính) in số theo
   dấu phân cách tiếng Việt: thập phân `,`, hàng nghìn `.` (cả phần trăm, tiền tệ, dạng General `3,5`).
   Ngày giờ, tên tháng, chữ trong mã định dạng (`"đồng"`) giữ nguyên.
2. **Văn bản ô trong bộ đọc giữ dấu bất biến**: XLSX/XLS/ODS reader, CSV, XLSX/ODS writer (ghi giá trị số, không ghi chữ) không đổi.
3. **Chỉ đổi chữ do chính bộ đọc định dạng**: ô số có `Value` và `Text` trùng kết quả định dạng bất biến. Chữ tệp mang theo (ô ODS
   LibreOffice đã định dạng theo máy tác giả, trường CSV như `3.0`), ô rich text, ô TRUE/FALSE giữ nguyên.
4. **Cố định vi-VN, không đọc vùng của Windows**: kết quả giống nhau trên mọi máy (test, CI, máy người dùng), khớp ADR-0021 và bộ mẫu.

## 3. Phương án đã cân nhắc

- **Theo vùng Windows của máy (`CultureInfo.CurrentCulture`)**: giống Excel nhất trên máy đặt vùng khác vi-VN, nhưng cùng một tệp ra
  PDF khác nhau tuỳ máy, test phụ thuộc máy chạy, trái tinh thần "không dò hệ thống" của ADR-0021. Loại.
- **Đổi luôn `SheetCell.Text`**: một chỗ sửa, nhưng CSV xuất ra đổi dấu - hỏng script và bảng nhập liệu của người dùng. Loại.
- **Đổi chỗ `,` ↔ `.` trên chuỗi đã định dạng**: sai với chữ trong mã định dạng và ngày `dd.mm.yyyy`. Loại.

## 4. Hệ quả

- Bản PDF bảng tính khớp bản Excel in trên máy vi-VN ở phần số; tìm/chép số trong PDF ra đúng cách viết Việt Nam.
- Người đặt vùng Windows khác vi-VN thấy số theo kiểu Việt Nam, khác Excel của họ - chấp nhận theo ADR-0021. Khi sản phẩm thêm ngôn ngữ
  (Phase `⏰ Thêm ngôn ngữ`), dấu phân cách đi theo ngôn ngữ giao diện.
- Test: `tests/TsuFiles.Engines.Tests/SheetNumberTests.cs`.
