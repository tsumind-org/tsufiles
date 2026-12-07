# AGENTS.md - TsuFiles (repo TsuFiles)

> **ĐỌC FILE NÀY ĐẦU TIÊN trong mọi phiên làm việc mới.**

## Phần A - Quy ước chung của hệ sinh thái (KHÔNG SỬA Ở ĐÂY)

Toàn bộ quy ước chung nằm trong bản sao chỉ-đọc tại
[`.standards/AGENTS.md`](.standards/AGENTS.md). `MUST` đọc file đó trước.

Bản quy ước repo này đang dùng: xem [`.standards-version`](.standards-version).

| Cần gì | Đọc file nào |
| --- | --- |
| Điểm vào, nguyên tắc chung | `.standards/AGENTS.md` |
| Quy trình phiên, khóa file, bàn giao | `.standards/docs/AGENT_PROTOCOL.md` |
| Bảo mật bắt buộc | `.standards/docs/SECURITY_BASELINE.md` |
| Quy tắc `.gitignore` | `.standards/docs/GITIGNORE_POLICY.md` |
| Nhánh, commit, PR, phát hành | `.standards/docs/GIT_WORKFLOW.md` |
| Đăng nhập, đăng ký, xác minh tài khoản | `.standards/docs/AUTH_AND_ACCOUNT.md` |
| Token nền tảng, deploy production (tầng 0-3) | `.standards/docs/SECURITY_BASELINE.md` mục 12.6, `.standards/docs/adr/0003-*.md` |
| Giao diện và token | `.standards/docs/DESIGN_SYSTEM.md` |
| Bảng bản ghi, bộ chọn số bản ghi | `.standards/docs/DATA_TABLE.md` |
| Logo, favicon, icon ứng dụng | `.standards/docs/BRAND_ASSETS.md` |
| tsudev.com, ảnh đại diện, trang hồ sơ | `.standards/docs/ECOSYSTEM_IDENTITY.md` |
| Cấu trúc thư mục | `.standards/docs/PROJECT_STRUCTURE.md` |
| Chọn ngôn ngữ, framework | `.standards/docs/LANGUAGE_SELECTION.md` |
| Hạ tầng 0 đồng | `.standards/docs/FREE_TIER_STACK.md` |
| Trình soạn thảo nội dung | `.standards/docs/RICH_TEXT_EDITOR.md` |
| Tìm kiếm và lọc tiếng Việt | `.standards/docs/SEARCH_AND_FILTER.md` |
| Kiểm thử và chất lượng mã | `.standards/docs/TESTING_QUALITY.md` |
| Khả năng truy cập | `.standards/docs/ACCESSIBILITY.md` |

`MUST NOT` sửa bất kỳ file nào trong `.standards/`. Cần đổi quy ước thì mở đề
xuất tại repo `tsumind-standards` theo `.standards/docs/SYNC.md` mục 1.

## Phần B - Riêng của repo này

### B.1. Repo này là gì

- **Loại**: phần mềm desktop (Windows/Linux/macOS) + công cụ dòng lệnh
- **Stack**: C# / .NET 10, Avalonia 12; tách hẳn (hard fork, [ADR-0002](docs/adr/0002-hard-fork-doi-ten-toan-bo-tsudev.md))
  từ `KnifeLemon/Filee` (MIT - thông báo bản quyền gốc giữ nguyên văn trong `THIRD-PARTY-NOTICES.md`). Kiến trúc: `docs/ARCHITECTURE.md`;
  bảo mật: `docs/vi/KIEN-TRUC-BAO-MAT.md`
- **Thứ tự nền tảng** (bộ quy ước ADR-0009, repo [ADR-0008](docs/adr/0008-tam-dung-linux.md)): Website → Windows; Linux, macOS
  TẠM DỪNG ở 2.4.1 (không dựng/phát hành, `portable.yml` đã xoá, khôi phục theo ADR-0008 mục 2.1), ngày làm lại chờ chủ dự án. Chi tiết: `docs/ARCHITECTURE.md`
- **Target**: chỉ `win-x64` ([ADR-0010](docs/adr/0010-chi-mot-target-windows-x64.md)); vòng lập trình Debug x64, chạy tay ARM64:
  `docs/vi/PHAT-TRIEN.md`
- **Website sản phẩm** (`PRODUCT_POLICY.md` 5.1): `files.tsumind.com` (`website/`); bố cục khai ở `docs/ARCHITECTURE.md`
- **Token nền tảng** (`SECURITY_BASELINE.md` 12.6, ADR-0003, phiếu TK1-ADR3): tầng 0 job "Deploy production" của
  `.github/workflows/website.yml` (PR riêng chờ code owner) + secret Environment `production` (👤 chưa có); tầng 1 Cloudflare
  `~/.config/tsumind/cloudflare-tsumind-workers.env` (Workers Scripts/Routes Edit - website là Worker, nhóm `pages` không đủ;
  👤 chưa có) qua `tools/deploy-website.sh`; VirusTotal `virustotal.env` tầng 1 (một khoá theo tài khoản, chỉ quét) - CI
  dùng secret repo `VT_API_KEY`. Không tầng 2 (Worker/route không cô lập theo dự án, không tài khoản khách, website không
  giữ dữ liệu cá nhân). CẤM `cloudflare.env` (hạ tầng). `account_id` ghim ở `website/wrangler.jsonc`. Khoá ký
  `tsufiles-khoa-*.env` ngoài phạm vi ADR-0003
- **Mức phân loại dữ liệu cao nhất**: D3 (tệp người dùng xử lý cục bộ; khóa ký cập nhật)
- **Người liên hệ khi có sự cố**: `tsumind-tsudev` (tài khoản chủ dự án; `tsudev-tsudev` nay là tài khoản giữ tên - phiếu ACC1R)

### B.2. Chạy trong 5 phút

```bash
dotnet build TsuFiles.slnx                 # .NET SDK 10 (global.json)
dotnet test tests/TsuFiles.Core.Tests          # và tests/TsuFiles.{App,Cli,Setup,Engines,Platform}.Tests
python3 -I tools/check_i18n_vi.py          # bản dịch tiếng Việt
dotnet run --project src/TsuFiles.Cli -- help # TSUFILES_LANG=en để xem tiếng Anh
```

### B.3. Ranh giới sở hữu file

| Vùng | Chủ sở hữu |
| --- | --- |
| `src/TsuFiles.Core/ForkDefaults.cs`, `Directory.Build.props` (URL, khóa) | Chủ dự án - mọi thay đổi cần duyệt |
| `src/TsuFiles.App/Assets/i18n/vi.json` | Agent/người dịch; giữ đồng bộ khóa với `en.json` |
| `src/TsuFiles.Cli/` (chuỗi `CliLanguage.T`) | Agent dòng lệnh |
| `tools/`, `.github/workflows/security.yml`, `docs/vi/` | Riêng của fork |
| Phần còn lại của `src/`, `tests/`, `build/` | TsuFiles (kế thừa từ TsuFiles, đã tách hẳn - sửa như mã của mình) |

### B.4. Quy tắc riêng

- Hard fork (ADR-0002): KHÔNG `git merge upstream/main`. Bản vá bảo mật của KnifeLemon/Filee chép thủ công:
  `git format-patch` -> `python3 -I tools/doi-ten-tsufiles.py --tep <tệp>` -> `git apply`, ghi nguồn trong commit.
- Mã mới dùng tên TsuFiles (`TsuFiles.*`, `TsuFiles*`, ADR-0003); `python3 -I tools/doi-ten-tsufiles.py --kiem` phải sạch.
- Không đổi khóa JSON đầu ra của dòng lệnh (script bên ngoài phụ thuộc).
- CI không chạy/kẹt (PR 0 run, run `queued` lâu, `cancelled`, job đỏ do runner): làm theo `docs/vi/SU-CO-CI.md` +
  `.standards/scripts/ci-cho.sh` (chạy nền một lần); GitHub đang sự cố thì ghi STATE và làm việc khác. Không `--admin`, không bypass ruleset.
- Gộp PR: PR của máy (`.standards/scripts/kiem-tai-khoan-may.sh --pr <n> --repo tsumind-org/tsufiles` thoát 0) agent tự làm trọn
  tới gộp theo `.standards/docs/AGENT_PROTOCOL.md` mục 6.3 + ADR-0024 bộ quy ước: `python3 ~/.claude/hooks/duyet-pr.py --repo
  tsumind-org/tsufiles --pr <n> --da-ra "..." [--ra-doc-lap "..."] --gop` chạy ĐỨNG RIÊNG. Làn C (giấy phép/NOTICE/dòng bản quyền, cổng bản quyền/`nguoi_duyet`, kênh ủng hộ,
  workflow, cổng, CODEOWNERS/ruleset, cấu hình ký/updater/deploy, Dependabot MAJOR) thêm `--ra-doc-lap` = kết luận subagent opus rà
  độc lập toàn diff. Giữ 4 rào chắn: không đọc/in bí mật; không tạo/xoay/đọc khoá ký + khoá updater; không `--admin`/bypass/force-push
  `main`, CI xanh; cảnh báo bảo mật sửa rồi mới đóng. Đổi loại giấy phép/chủ sở hữu bản quyền vẫn hỏi chủ dự án trước.
- Không bao giờ đưa khóa bí mật ký cập nhật vào repo; quy trình ở `docs/vi/PHAT-HANH.md`.
- Em-dash trong mã kế thừa: còn miễn theo dòng (`.standards-upstream`) cho tới khi sửa hết; dòng đã sửa thì phải tuân
  thủ mục 7.1.
