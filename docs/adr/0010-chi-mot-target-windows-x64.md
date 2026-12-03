# ADR-0010: Chỉ một target Windows x64; bản ARM64 chỉ dựng khi chạy tay

- **Trạng thái**: Chấp nhận - chủ dự án chốt 03/12/2026 (Phase TG2, `docs/PLAN.md`).
- **Phạm vi**: dựng, kiểm thử, phát hành bản Windows; `ci.yml`, `release.yml`, `windows-arm64-native.yml`; xoá
  `magick-native-macos.yml`. Thay điểm "`magick-native-macos.yml` giữ lại (chỉ chạy tay)" của
  [ADR-0005](0005-tam-dung-phat-hanh-macos.md) mục 1 và dòng tương ứng của `docs/ARCHITECTURE.md`.

## 1. Bối cảnh

- Bộ quy ước ADR-0009: Website → Windows; Linux, macOS dừng (repo [ADR-0005](0005-tam-dung-phat-hanh-macos.md),
  [ADR-0008](0008-tam-dung-linux.md)).
- Job `build (win-arm64)` trong `ci.yml` chạy 33,9 phút trên mọi lần gộp `main` (đo 03/12/2026) nhưng **chưa từng ra gói phát
  hành**: `release.yml` chỉ dựng x64. Mọi bản đã phát hành (tới `v2.4.1-vn.1`) chỉ có `-win-Setup.exe`, `-win-Portable.zip`.
- Windows 11 trên ARM chạy ứng dụng x64 qua lớp giả lập Prism. Trình cập nhật chọn gói `win` chung, còn
  `EngineDownloads` dùng danh sách engine x64 trên Windows 11 ARM (build 22000 trở lên). Vì vậy máy ARM đã chạy bản x64 từ trước.
- Bản ARM64 riêng nhân đôi ma trận kiểm thử: engine gốc (rhwp, 7-Zip), DLL menu Explorer, bộ cài. Nó còn kéo theo thư viện bên thứ
  ba không có bản ARM64, phải tự dựng và ghim (`windows-arm64-native.yml`, `$arm64Pins`). Công sức đó không làm tăng độ chính
  xác chuyển đổi. Ưu tiên số một của sản phẩm là giữ đúng chữ, đường kẻ, hình như tệp gốc.

## 2. Quyết định

1. **Một target phát hành: `win-x64`.** `release.yml` không thêm gói ARM64. Mọi kiểm thử độ chính xác chuyển đổi (bộ so sánh
   tệp gốc ↔ kết quả) chạy trên x64.
2. **`build (win-arm64)` chỉ chạy tay**: `workflow_dispatch` của `ci.yml` với ô `arm64` (mặc định tắt). Job không chạy trên PR
   hay lần gộp `main`. Mã ARM64 (`-Runtime win-arm64`, `$arm64Pins`, `windows-arm64-native.yml`, `build-explorer-menu.ps1
   -Architecture arm64`) **giữ**, để dựng lại được khi cần. Cách chạy: `docs/vi/PHAT-TRIEN.md` mục 2.
3. **Xoá `magick-native-macos.yml`**. Thư viện đã dựng nằm trên Release bất biến của `tsumind-org/tsufiles-assets`, ghim SHA-256
   trong `build/fetch-magick-native.ps1`. Khôi phục workflow:
   `git show 156ddf4b:.github/workflows/magick-native-macos.yml > .github/workflows/magick-native-macos.yml`.
4. **Vòng lập trình hằng ngày: cấu hình Debug, chạy trong tiến trình x64**, cả trên máy Windows ARM (`docs/vi/PHAT-TRIEN.md`
   mục 1). Bản build Debug là IL trung lập kiến trúc, nên không cần đổi RID hay lock file NuGet. Nhờ vậy hành vi engine và DLL
   gốc giống gói phát hành.
5. **Ngoại lệ bắt buộc làm thêm bản ARM64.** Khi gặp một ngoại lệ, cần ADR mới và chủ dự án duyệt, rồi đưa ARM64 vào
   `release.yml`:
   - sản phẩm chứa driver chế độ nhân (kernel-mode driver) hoặc driver máy in. Lớp giả lập không chạy driver x64 trên máy ARM
     (Microsoft Learn, *Windows on Arm FAQ*);
   - sản phẩm chứa thành phần nạp vào tiến trình ARM64 gốc của hệ thống: shell extension trong tiến trình Explorer, IME,
     plugin của ứng dụng ARM64. DLL x64 không nạp được vào tiến trình ARM64; lối khác là ARM64EC;
   - ứng dụng chạy nặng liên tục (xử lý nền dài, mã hoá/giải mã video thời gian thực) mà người dùng laptop ARM cần hiệu năng và
     pin tối ưu, có số đo so sánh x64 giả lập với ARM64 gốc.

## 3. Hệ quả

- Mỗi lần gộp `main` bớt khoảng 34 phút runner `windows-11-arm`; CI của PR không đổi (job đã không chạy trên PR).
- **Đánh đổi đã chấp nhận**: trên Windows 11 ARM, bản x64 không có menu chuột phải "TsuFiles" trong Explorer. Explorer là tiến
  trình ARM64, không nạp được DLL x64 (ngoại lệ thứ hai ở mục 2.5). Mọi tính năng còn lại chạy qua giả lập. Mở lại khi có người
  dùng ARM yêu cầu, hoặc khi dựng `FileeExplorerMenu.dll` dạng ARM64EC/ARM64 riêng cho gói x64.
- Trang Tải về ghi: Windows 11 trên ARM dùng bản x64.
- Xoá `magick-native-macos.yml` không làm build nhanh hơn, vì workflow vốn chỉ chạy tay. Lợi ích là bớt một workflow phải bảo trì
  (Dependabot nâng action, cổng 5g bộ quy ước cấm job `macos-*`).
