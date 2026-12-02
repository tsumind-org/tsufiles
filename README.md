<p align="center"><img src="assets/brand/tsufiles-mark-512.png" alt="" width="128" height="128"></p>

# TsuFiles

[![Latest release](https://img.shields.io/github/v/release/tsumind-org/tsufiles?label=b%E1%BA%A3n%20ph%C3%A1t%20h%C3%A0nh)](https://github.com/tsumind-org/tsufiles/releases/latest)
[![CI](https://github.com/tsumind-org/tsufiles/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/tsumind-org/tsufiles/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
[![OpenSSF Scorecard](https://api.securityscorecards.dev/projects/github.com/tsumind-org/tsufiles/badge)](https://scorecard.dev/viewer/?uri=github.com/tsumind-org/tsufiles)
[![OpenSSF Best Practices](https://www.bestpractices.dev/projects/16719/badge)](https://www.bestpractices.dev/projects/16719)

**Trình chuyển đổi tệp ngoại tuyến, miễn phí, mã nguồn mở - tiếng Việt đầy đủ, gia cố bảo mật.**

Một sản phẩm của [TsuMIND](https://tsumind.com).

**Hạng sản phẩm: C - Ngoại tuyến** (theo `.standards/docs/AUTH_AND_ACCOUNT.md` mục 1): mọi chức năng chuyển đổi chạy
trọn vẹn không cần internet và không cần tài khoản; kiểm tra cập nhật là tùy chọn.

Kéo tệp, thả vào một định dạng trên vòng "donut" mở ra ngay tại con trỏ chuột là xong. Hơn 260 định dạng: ảnh, PDF,
Word, Excel, PowerPoint, video, âm thanh, sách điện tử, tệp nén, CAD, bản đồ, 3D... Mọi xử lý chạy **trên
máy của bạn**, không tải tệp lên bất kỳ máy chủ nào, không cần cài Microsoft Office.

<p align="center"><img src="assets/screenshots/tsufiles-toolbar-vi.png" alt="TsuFiles ở kiểu giao diện Cú đêm: trang Thanh công cụ vòng tròn, mỗi loại tệp có một vòng định dạng riêng" width="760"></p>

## Cài đặt

| Hệ điều hành | Lệnh |
| --- | --- |
| Windows (Scoop) | `scoop bucket add tsumind https://github.com/tsumind-org/scoop-bucket; scoop install tsudev/tsudev-files` |
| Debian, Ubuntu, Fedora | `curl -fsSL https://tsumind.com/install.sh \| sh -s -- tsudev-files` |

Lệnh một dòng chỉ thêm kho TsuMIND đã ký (APT/DNF, vân tay khóa `3883 10F4 7FA8 224D 76C0 A9C7 9745 B6AF 3EA3 3C74`)
rồi để trình quản lý gói tự kiểm và cài; đọc script trước tại <https://tsumind.com/install.sh>. Tải
tay (Windows Setup/Portable, Linux tar.gz) ở [trang Tải về](https://files.tsumind.com/tai-ve/) hoặc
[GitHub Releases](https://github.com/tsumind-org/tsufiles/releases/latest), kèm `SHA256SUMS` đã ký và chứng thực nguồn
gốc build: `gh attestation verify <tệp> -R tsumind-org/tsufiles` (bản tới 2.4.1-vn.1 được chứng thực trước khi
đổi tên tổ chức: dùng `-R tsudev-org/tsufiles`).

**Chỉ bản Windows được phát hành.** Linux tạm dừng phát triển ([ADR-0008](docs/adr/0008-tam-dung-linux.md)), macOS
tạm dừng đến Q1/2027 ([ADR-0005](docs/adr/0005-tam-dung-phat-hanh-macos.md)): bản cuối cho hai hệ này là
[2.4.1-vn.1](https://github.com/tsumind-org/tsufiles/releases/tag/v2.4.1-vn.1), vẫn dùng được nhưng không nhận bản mới;
lệnh cài Debian/Ubuntu/Fedora ở trên cài bản 2.4.1 đó.

## Liên kết

- Tải bản phát hành: <https://github.com/tsumind-org/tsufiles/releases/latest>
- Báo lỗi / đề xuất: <https://github.com/tsumind-org/tsufiles/issues>
- Báo lỗ hổng bảo mật: xem [SECURITY.md](SECURITY.md) (KHÔNG mở issue công khai)
- Ủng hộ dự án: <https://files.tsumind.com/ung-ho/>
- English: [README.en.md](README.en.md)

## Điểm nổi bật

| Hạng mục | TsuFiles |
| --- | --- |
| Ngôn ngữ | Lần chạy đầu **theo ngôn ngữ hệ điều hành** (tiếng Việt nếu hệ điều hành dùng tiếng Việt, còn lại tiếng Anh - chỉ hai ngôn ngữ này) cho giao diện, trình cài đặt và dòng lệnh; đổi trong Cài đặt, chọn lại "Mặc định của hệ thống" để theo hệ điều hành |
| Dòng lệnh `tsufiles` | Tiếng Việt khi hệ thống dùng tiếng Việt, ngoài ra tiếng Anh; `TSUFILES_LANG=vi` / `en` để chọn; khóa JSON ổn định cho script |
| Cập nhật | Chỉ nhận bản phát hành của `tsumind-org/tsufiles` ký bằng **khóa ECDSA P-256 riêng**; tệp khác bị từ chối |
| Nhận diện | Logo con cú, kiểu giao diện Cú đêm ([ADR-0003](docs/adr/0003-ten-san-pham-tsufiles.md)) |
| GitHub Actions | **Ghim theo SHA commit** (chống tag bị sửa) |
| Cổng kiểm bảo mật | CodeQL (security-extended), gitleaks, soát lỗ hổng NuGet, SBOM + chứng thực build, kiểm tra bản dịch, Dependabot |

Chi tiết kiến trúc bảo mật: [docs/vi/KIEN-TRUC-BAO-MAT.md](docs/vi/KIEN-TRUC-BAO-MAT.md).

## Phát triển

Yêu cầu: .NET SDK 10 (`global.json`), Git. Build được trên Windows, Linux và WSL; bộ cài Windows chỉ build trên Windows
(xem [docs/vi/PHAT-HANH.md](docs/vi/PHAT-HANH.md)).

Chuẩn bị một lần sau khi clone (giống CI): phông Noto và engine dùng trong test, đều ghim SHA-256, không vào git.

```bash
dotnet tool install --global PowerShell   # cần cho script build/*.ps1 trên Linux/WSL
pwsh -NoProfile -File build/fetch-fonts.ps1
tools/fetch-engines-linux.sh 7zip         # Windows: pwsh build/fetch-engines.ps1 -Only rhwp,7zip,exiftool
```

```bash
dotnet build TsuFiles.slnx
dotnet test tests/TsuFiles.Core.Tests    # các bộ test khác: tests/TsuFiles.*.Tests
# Bộ giao diện chạy riêng, có phát hiện treo (giống CI; khoảng 30-60 phút trên WSL):
dotnet test tests/TsuFiles.App.Tests --no-build --blame-crash --blame-hang-timeout 5m
python3 -I tools/check_i18n_vi.py         # kiểm tra bản dịch tiếng Việt
bash scripts/check-standards.sh           # cổng kiểm quy ước tsumind
```

Chạy dòng lệnh từ mã nguồn:

```bash
dotnet run --project src/TsuFiles.Cli -- help
TSUFILES_LANG=en dotnet run --project src/TsuFiles.Cli -- help
```

Quy ước làm việc (cho người và agent AI): đọc [AGENTS.md](AGENTS.md) trước tiên.

## Bản vá từ upstream

TsuFiles đã tách hẳn khỏi dự án gốc ([ADR-0002](docs/adr/0002-hard-fork-doi-ten-toan-bo-tsudev.md)): không gộp
`upstream/main` nữa. Bản vá bảo mật của upstream được chép thủ công:

```bash
git format-patch -1 <commit> -o /tmp/va                       # từ remote upstream
python3 -I tools/doi-ten-tsufiles.py --tep /tmp/va/*.patch       # đổi tên TsuFiles.* -> TsuFiles.*
git apply /tmp/va/*.patch                                      # ghi nguồn (commit upstream) trong thông điệp commit
```

Remote `upstream` đã bị khóa chiều đẩy (`DISABLED`) để không thể vô tình đẩy lên repo gốc.

## Ủng hộ

TsuFiles miễn phí và sẽ luôn miễn phí. Mọi kênh ủng hộ chính thức chỉ được công bố tại
**<https://files.tsumind.com/ung-ho/>** (dữ liệu: [`website/src/data/ung-ho.json`](website/src/data/ung-ho.json)); nút
"Ủng hộ" trong ứng dụng và nút "Sponsor" của GitHub đều trỏ về trang đó. Nhà tài trợ được liệt kê tại đây, trên trang
Ủng hộ và trong trang "Giới thiệu" của ứng dụng.

<!-- sponsors: src/TsuFiles.App/Assets/Sponsors/sponsors.json -->

## Giấy phép và ghi công

Phát hành theo giấy phép MIT - xem [LICENSE](LICENSE). Thành phần bên thứ ba: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
