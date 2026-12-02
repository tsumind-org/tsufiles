# Phiếu DL1 - Bẫy thư mục dữ liệu khi đổi định danh app (tsufiles)

- **Từ**: phiên điều phối tsumind-standards, 02/12/2026 (phát hiện gốc: qulythuchi PR #100/#111) - **Trạng thái**: ĐÃ XỬ LÝ 02/12/2026
- **Chuẩn**: `.standards/docs/TSUMIND_MIGRATION.md` mục 0.5.1 (bộ quy ước v10.11.0; đồng bộ `.standards/` trước)

## 1. Vấn đề

Đổi định danh tưởng chỉ là chữ thương hiệu làm đổi thư mục dữ liệu ⇒ bản kế tiếp mất cấu hình/khoá/dữ liệu của người dùng. CI không
bắt (test chạy thư mục tạm). Nền tảng repo này: .NET 10 (Filee): `Application.CompanyName`/`ProductName`, `LocalApplicationData\\<Company>\\<Product>`, khoá registry, thư mục cập nhật.

## 2. Việc cần làm

- [x] Liệt kê mọi định danh quyết định nơi lưu dữ liệu/cấu hình của app (bảng mục 0.5.1) và so với bản phát hành cuối.
- [x] Nếu PR TM7/D-16 đã/sẽ đổi định danh đó: thêm bước chép lần chạy đầu + test nâng cấp, HOẶC giữ định danh cũ. KHÔNG gộp vào PR
      "đổi chữ thương hiệu".
- [x] Ghi kết quả mục 3, báo phiên điều phối.

## 3. Kết quả (agent repo điền)

So `main` (sau TM7a/TM7c) với bản phát hành cuối **`v2.4.1-vn.1`** (`git diff v2.4.1-vn.1 HEAD`), 02/12/2026:

| Định danh | Quyết định | 2.4.1-vn.1 | `main` | Kết luận |
| --- | --- | --- | --- | --- |
| `ForkDefaults.DataFolderName` | `%APPDATA%\TsuFiles`, `~/Library/Application Support/TsuFiles`, `$XDG_CONFIG_HOME/TsuFiles` (settings/presets/profiles/history) + `LocalApplicationData/TsuFiles/engines` | `TsuFiles` | `TsuFiles` | KHÔNG đổi |
| `LegacyDataMigration` | chép dữ liệu `Filee` → `TsuFiles` lần chạy đầu | có | có | giữ |
| .NET `Company` (`Directory.Build.props`) | chỉ siêu dữ liệu tệp; không mã nào dùng `AssemblyCompany`/`Application.CompanyName` làm đường dẫn | `tsudev` | `TsuMIND` | đổi chữ, KHÔNG ảnh hưởng dữ liệu |
| `PublisherName` | chỉ `PublisherDisplayName` trong gói Explorer (không thuộc package family name) | `tsudev` | `TsuMIND` | KHÔNG ảnh hưởng |
| Gói Explorer `Identity` Name/Publisher | package family name | - | không đổi | KHÔNG đổi |
| Windows `Uninstall\{AppGuid}_is1`, `Software\Classes\*\shell\TsuFiles`, khoá Run, mutex `SingleInstance` | registry/khởi động | - | không đổi (diff chỉ chú thích) | KHÔNG đổi |
| macOS `CFBundleIdentifier` | quyền TCC, LaunchAgent, dịch vụ Finder (dữ liệu nằm theo `DataFolderName`, không theo bundle id) | `com.tsudev.tsufiles` | `com.tsumind.tsufiles` | ĐỔI ở TM7c - PR riêng (không gộp đổi chữ), có bước gỡ LaunchAgent cũ + test `MacOSIntegrationTests`; người dùng cấp lại quyền (ghi chú phát hành) |
| Linux `.desktop` | lối tắt menu, liên kết mở tệp | `com.tsudev.tsufiles.desktop` | `com.tsumind.tsufiles.desktop` | ĐỔI ở TM7c - `install.sh` xoá tệp cũ, uninstall xoá cả hai; test `LinuxInstallerTests` nâng cấp từ 2.4.1 |
| GNOME UUID | tiện ích Donut | `tsufiles-donut@tsudev.com` | `tsufiles-donut@tsumind.com` | ĐỔI ở TM7c - install tắt + gỡ UUID cũ; `tests/gnome` |
| `~/.config/environment.d/filee.conf` | chỉ tài liệu (người dùng tự viết; app không đọc/ghi) | `filee.conf` | `tsufiles.conf` | systemd đọc mọi `*.conf` ⇒ tệp cũ vẫn chạy |

Kết luận: không định danh nào quyết định thư mục dữ liệu/cấu hình bị đổi; ba định danh đổi (macOS, `.desktop`, GNOME) đã
tách ở PR TM7c riêng, có bước chuyển lần cài đầu + test nâng cấp. macOS tạm dừng ở 2.4.1 nên đổi bundle id chỉ tới người dùng
khi GĐ3 mở lại. Đã báo phiên điều phối.
