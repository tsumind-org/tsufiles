# PHIẾU LỖI KIỂM ĐỊNH - tsufiles 26.12.3101: bộ cài một chạm tốt, còn hộp thoại chắn màn đầu và nền loang màu

- **Mã phiếu**: LO-0151
- **Từ**: tsumind-org/tsumind-kiem-dinh - **Đến**: tsumind-org/tsufiles
- **Thời điểm**: 13:12 02/01/2027
- **Trạng thái**: ĐANG LÀM
- **Mức**: nhẹ
- **Tiêu chí**: I3, U1, U2
- **AKB**: không

## 1. Người dùng gặp gì

Bộ cài TsuFiles gọn nhất trong 8 phần mềm đã thử: một lần bấm, tiến độ thật, "Tuỳ chọn" thu gọn. Kiểm định đề xuất lấy làm mẫu chung.

1. Mở lần đầu, hộp "Chọn bộ xử lý chuyển đổi" chắn ngay màn chính, mời tải thêm tới 373 MB trước khi người dùng kịp thử. Phần mềm đã chuyển được ảnh, PDF,
   Word, Excel mà không cần bước này.
2. Nền bộ cài có các mảng loang tím và xanh. Đây là nét hay gặp ở giao diện rập khuôn, trái yêu cầu mới của chủ dự án.
3. Ô chọn trong hộp thoại là `CheckBox` nhưng vẽ tròn như nút chọn một, trong khi nhãn nút là "Cài đặt mục đã chọn".

## 2. Tái hiện

- Tệp thử: `tsufiles_26.12.3101_windows-x64-setup.exe` - SHA-256 `2E0DC824258D257FF59978035F240622B6F6B4A7FF58E1A8AF424297570D1262` (khớp `SHA256SUMS.txt`)
- Máy: Windows Server 2025 sạch trên GitHub Actions, 1920x1080, tỉ lệ 100%, tiếng Anh
- Các bước: mở tệp, bấm nút mặc định ở từng màn, chụp màn đầu sau khi phần mềm mở 20 giây

## 3. Bằng chứng

- Ảnh từng bước và `bao-cao.json`: repo `tsumind-org/tsumind-kiem-dinh`, workflow "Giao diện Windows", lượt 53256987566, artifact `giao-dien-tsufiles`.

## 4. Gợi ý hướng sửa

Chủ dự án yêu cầu ngày 02/01/2027: bộ cài và phần mềm sau khi cài phải gọn, sạch, tối giản, ưu tiên bố cục kiểu phần mềm diệt virus
Kaspersky, không mang dáng mẫu do AI sinh. Chỉ học nguyên tắc bố cục, không chép logo, màu nhận diện, hình hay câu chữ của hãng khác.

- Bỏ hộp thoại lần đầu. Chỉ gợi ý đúng lúc cần: khi người dùng thả tệp DOC cũ hoặc bản quét.
- Nền bộ cài một màu phẳng theo token.
- Ô chọn nhiều vẽ vuông.

Gợi ý, không bắt buộc. Chuẩn nút và nền hiện hành (`DESIGN_SYSTEM.md` 5.1) chưa đổi; kiểm định đã gửi đề xuất cho `tsumind-standards`,
nên phần đổi kiểu dáng chờ chuẩn mới, phần lỗi chức năng và câu chữ làm được ngay.

## 5. Tiêu chí xong

- [ ] Mở lần đầu dùng được ngay, không có hộp thoại chắn.
- [ ] Nền bộ cài phẳng.
- [ ] Kiểm định chụp lại trên bản đã phát hành và xác nhận.

## 6. Bài học rút ra

- Thử bộ cài từ tệp người dùng tải về, tới khi thấy cửa sổ phần mềm, không dừng ở "cài xong".

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: PR #483 bỏ hộp chọn bộ xử lý ở lần mở đầu; ô chọn nhiều vẽ vuông, bo góc 4. Nền bộ cài phẳng làm ở lần phát hành kế, theo
  kiểu phẳng chủ dự án đã chốt ngày 02/01/2027. Chưa nhìn lại trên Windows thật.
- **Ngày**: 02/01/2027
- **Kiểm định đo lại**:
