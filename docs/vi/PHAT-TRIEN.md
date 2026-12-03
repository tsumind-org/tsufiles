# Phát triển TsuFiles trên Windows (kể cả máy Windows ARM)

Sản phẩm chỉ có **một target phát hành: Windows x64** ([ADR-0010](../adr/0010-chi-mot-target-windows-x64.md)). Tài liệu này hướng dẫn
vòng lập trình hằng ngày và cách chạy tay bản ARM64 khi thật sự cần.

## 1. Vòng lập trình hằng ngày: Debug, tiến trình x64

Mục tiêu: build nhanh nhất mà vẫn chạy đúng như gói phát hành. Bản build Debug không gắn RID là IL trung lập kiến trúc. Cùng một
thư mục `bin/` chạy được trong tiến trình x64 hoặc ARM64, nên không cần build lại riêng cho x64.

Cài một lần (máy Windows 11 ARM):

```powershell
winget install Microsoft.DotNet.SDK.10                         # SDK bản ARM64 gốc: build, test nhanh
winget install Microsoft.DotNet.Runtime.10 --architecture x64  # runtime x64, cài vào "C:\Program Files\dotnet\x64"
pwsh build/fetch-engines.ps1                                   # engine x64 (mặc định win-x64), như gói phát hành
```

Mỗi lần sửa:

```powershell
dotnet build src/TsuFiles.App -c Debug                               # chỉ dự án đang sửa, build tăng dần
& "$env:ProgramFiles\dotnet\x64\dotnet.exe" src/TsuFiles.App/bin/Debug/net10.0/TsuFiles.dll
dotnet test tests/TsuFiles.Core.Tests -c Debug --filter "FullyQualifiedName~<vùng đang sửa>"
```

- Máy Windows x64: chạy thẳng `dotnet run --project src/TsuFiles.App`.
- **Không** dùng `-r win-x64`, `-a x64` hay `--arch x64` khi build tại chỗ. Các tuỳ chọn đó thêm mục RID vào `packages.lock.json`,
  khiến CI (`dotnet restore --locked-mode`) báo lệch. Chạy bằng host x64 như trên là đủ.
- Trước khi đẩy nhánh: `dotnet build TsuFiles.slnx`, `dotnet format --verify-no-changes --severity warn` và các cổng trong
  `AGENTS.md` mục B.2. CI dựng Release và test trên runner Windows x64.
- Sửa bộ chuyển đổi: so kết quả với tệp gốc (chữ, đường kẻ, hình, bố cục) trước khi mở PR. Độ chính xác chuyển đổi là ưu tiên số
  một của sản phẩm.

## 2. Chạy tay bản Windows ARM64

Job `build (win-arm64)` của `ci.yml` (~35 phút, runner `windows-11-arm`) chỉ chạy khi gọi tay. Job này dựng, chạy toàn bộ test
trên ARM64 và tạo gói thử (artifact `windows-arm64-package`, không phát hành).

Trên GitHub: **Actions → CI → Run workflow** → chọn nhánh → tích **arm64** → **Run workflow**.

Bằng dòng lệnh:

```bash
GH_TOKEN=$(gh auth token --user tsudev-tsudev) gh workflow run ci.yml -R tsumind-org/tsufiles --ref <nhánh> -f arm64=true
gh run list -R tsumind-org/tsufiles --workflow ci.yml --event workflow_dispatch -L 1   # lấy số run
gh run watch <số run> -R tsumind-org/tsufiles --exit-status
gh run download <số run> -R tsumind-org/tsufiles -n windows-arm64-package
```

Lần chạy tay này chạy cả CI thường (x64) của nhánh. Đổi phiên bản rhwp thì chạy `windows-arm64-native.yml` trước, rồi ghim bản
ARM64 mới vào `$arm64Pins` (`build/fetch-engines.ps1`, `docs/ENGINES.md`).

## 3. Khi nào phải làm bản ARM64 phát hành

Chỉ khi rơi vào một ngoại lệ của ADR-0010 mục 2.5, và cần ADR mới cùng chủ dự án duyệt:

- có driver chế độ nhân hoặc driver máy in;
- có thành phần nạp vào tiến trình ARM64 gốc (shell extension, IME, plugin);
- tải nặng liên tục, có số đo hiệu năng và pin cho thấy cần bản ARM64 gốc.

Hiện TsuFiles không có trường hợp nào ở trên. Đánh đổi đã chấp nhận: bản x64 không có menu chuột phải trong Explorer trên máy ARM
(ADR-0010 mục 3).
