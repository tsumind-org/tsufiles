# Phiếu DL1 - Bẫy thư mục dữ liệu khi đổi định danh app (tsufiles)

- **Từ**: phiên điều phối tsumind-standards, 02/12/2026 (phát hiện gốc: qulythuchi PR #100/#111) - **Trạng thái**: MỞ
- **Chuẩn**: `.standards/docs/TSUMIND_MIGRATION.md` mục 0.5.1 (bộ quy ước v10.11.0; đồng bộ `.standards/` trước)

## 1. Vấn đề

Đổi định danh tưởng chỉ là chữ thương hiệu làm đổi thư mục dữ liệu ⇒ bản kế tiếp mất cấu hình/khoá/dữ liệu của người dùng. CI không
bắt (test chạy thư mục tạm). Nền tảng repo này: .NET 10 (Filee): `Application.CompanyName`/`ProductName`, `LocalApplicationData\\<Company>\\<Product>`, khoá registry, thư mục cập nhật.

## 2. Việc cần làm

- [ ] Liệt kê mọi định danh quyết định nơi lưu dữ liệu/cấu hình của app (bảng mục 0.5.1) và so với bản phát hành cuối.
- [ ] Nếu PR TM7/D-16 đã/sẽ đổi định danh đó: thêm bước chép lần chạy đầu + test nâng cấp, HOẶC giữ định danh cũ. KHÔNG gộp vào PR
      "đổi chữ thương hiệu".
- [ ] Ghi kết quả mục 3, báo phiên điều phối.

## 3. Kết quả (agent repo điền)

-
