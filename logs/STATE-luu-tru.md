# STATE-luu-tru.md - Lịch sử STATE cũ (TsuFiles)

> Tách từ `logs/STATE.md` ngày 02/12/2026 khi dọn STATE. Chỉ đọc khi cần tra lịch sử; không cập nhật tệp này.

## Đã hoàn thành (19/11/2026 trở về trước, mới nhất trên cùng)

- 19/11/2026 - #119 TC1 việc B đổi hướng (nút "Gửi bằng Lotus Share", không tự nói giao thức) gộp sau khi chạy lại job
  macOS Intel (`hdiutil create failed - Resource busy`, chập chờn của runner). T3: bản cài mới ngôn ngữ `auto` + Cú đêm
  chế độ Hệ thống; máy đã cài giữ nguyên; CLI/script cài theo `LANG`; test PRODUCT_POLICY 1.4.

- 19/11/2026 - TC1 (chủ dự án: mỗi sản phẩm chỉ dùng tên/giao thức của chính nó): phiếu toàn hệ + `ra_ten_cu.py`;
  #109 phiếu con; #111 revert S3 giao thức app ngoài hệ + bỏ tên dự án gốc khỏi nội dung hiển thị; #110 chuẩn v3.8.1.
  lotus-share công bố đặc tả Lotus v2 (lotus-share#75). Bàn giao `20261119-02`.

- 18/11/2026 - #104 S2d gộp; #105 S3a TsuFiles nói giao thức LocalSend v2 + `tsufiles send` (gia cố JSON null, lũ gói
  announce, `--to ""`, `--to IP:cổng`; thử thật hai tiến trình qua multicast); #106 S3b danh sách máy LocalSend + nút Gửi
  tệp (11 khóa x 22 ngôn ngữ); #107 test hợp đồng phiên bản V1. Phiếu AN1 ĐÓNG (#103). Bàn giao `20261118-03`.

- 17-18/11/2026 - #97 sửa 2 test chập chờn làm đỏ CI `main` (ShareServer, Setup); #98 S2a bộ sinh mã QR tự viết; #99
  S2b trang "Chia sẻ với điện thoại"; #101 đồng bộ chuẩn v3.7.0 (P0); #102 S2c. CodeQL #24-#26 đóng false positive.
  Bàn giao `20261117-02`.

- 17/11/2026 - #90 PDF -> DOCX giữ chữ ký số/con dấu/bảng không viền, icon taskbar, bỏ nút GitHub/Ủng hộ, đóng cửa sổ
  vào khay; #91 trang Ủng hộ cùng khuôn tsudev.com + Chivo Mono + logo tsudev (phiếu `20261116-55` ĐÓNG); #92 bỏ tên
  cũ Filee khỏi chữ hiển thị/tài liệu (ADR-0003 mục 8, `tools/xoa-ten-cu.py`); #93 ADR-0004; #94 S1 `Core/Share/` +
  `tsufiles share` (iPhone 8 / Safari 16 gửi/nhận qua trình duyệt). Website deploy `db06ecac`. Bàn giao `20261117-01`.

- 16/11/2026 - #85 (`ae8a223d`): Release đính kèm `*-provenance.intoto.jsonl`, `*-sbom.intoto.jsonl` (Signed-Releases).
  #86 (`09535dad`): lock file NuGet + CI `--locked-mode` (Pinned-Dependencies); App/App.Tests/Setup.Tests thêm
  `packages.lock.no-wayland.json`, Setup không lock riêng (ILLink.Tasks ngầm theo SDK). Sinh lại:
  `tools/cap-nhat-lock-nuget.sh` - BẮT BUỘC trên PR Dependabot NuGet. Phiếu `20261115-02` ĐÓNG, bàn giao `20261116-01`.
  #88 (`b44b9056`): script sinh lock file gọi `msbuild -t:Restore` (Scorecard bắt `dotnet restore --force-evaluate`).
- 16/11/2026 - Scorecard 7.1/10 (đo 15/11/2026 ở `3467de31`, đạt chỉ tiêu >= 7 của phiếu toàn hệ `20261115-01`).
  PR #83 gộp (`04e420da`): ghim `rustup-init` 1.29.3 theo SHA-256 ở `portable.yml` và `windows-arm64-native.yml`
  (bỏ `curl | sh`). 15/11/2026: Best Practices dự án 16719 passing (#81, #82). Phiếu `20261114-03` ĐÓNG.

- 14/11/2026 - Gộp Dependabot #52 (NuGet AngleSharp 1.10.2, Test.Sdk 18.12.0) và #64 (website astro/marked/wrangler).
  Phiếu `20261113-03` (uy tín công khai) ĐÓNG phần agent: README VI/EN có huy hiệu + ảnh Cú đêm + khối Cài đặt;
  ghi chú phát hành EN cho v2.4.1-vn.1 + CHANGELOG + quy trình; `scorecard.yml`; `docs/best-practices.md`; issue
  #75-#78 (good first issue/help wanted); `ISSUE_TEMPLATE/config.yml`; CONTRIBUTING đổi tên TsuFiles. Sửa nhãn thanh
  bên dài bị cắt ("Thanh công cụ vòng tròn" xuống dòng); ảnh website sinh lại theo TsuFiles 2.4.1. Bộ nhớ phiên đã chép
  sang thư mục `-tsufiles` (phiếu 20261113-05 mục 2.2 xong).

- 14/11/2026 - **Phát hành TsuFiles 2.4.1-vn.1** (#70, thẻ `v2.4.1-vn.1`, #71 packaging + website + `phien-ban.json`
  `moiNhat` 2); ký SHA256SUMS, chứng thực build/SBOM đạt lần đầu, nâng cấp thật Linux từ 2.4.0-vn.1 đạt. #68 khối
  "Cài bằng lệnh" sinh lúc build (phiếu 20261114-02); #69 đối soát phiếu tồn; #65-#67 rà quét giao diện + deploy.

- 13/11/2026 - ADR-0003 T3b-4 (#61: bundle macOS `TsuFiles.app`/`com.tsudev.tsufiles`, GNOME `tsufiles-donut@tsudev.com`,
  WM_CLASS `TsuFiles`, registry/lối tắt `TsuFiles`) và T4 (#62: repo đổi tên `tsudev-org/tsufiles`, URL cũ chuyển hướng);
  #63 Worker `tsufiles` (chưa deploy); #65 rà quét giao diện website (phiếu `20261113-07`). Quyết định: GIỮ tiền tố tệp
  phát hành `tsudev-files-`, launcher `Filee`, thư mục cài Linux `filee` (ADR-0003 mục 5-6); cấm tạo lại tên
  `tsudev-files` trong `tsudev-org` (mục 7).
- 13/11/2026 - ADR-0003 T3b-1..3 gộp: #57 thư mục dữ liệu `TsuFiles` + di trú `LegacyDataMigration`, biến `TSUFILES_*`;
  #58 lệnh `tsufiles`/`tsufiles-cli`; #59 tệp chạy `TsuFiles(.exe)`, Setup tiếp quản `Filee.exe`, launcher `Filee` trong
  gói Linux. `main` @ `9c11f17d`. Phiếu `20261113-03`.

- 13/11/2026 - Gói APT/RPM tsudev-files 2.4.0-vn.1 xuất bản trên `pkg.tsudev.com` (linux-packages PR #13, cài thật xanh
  8 môi trường); `apt`, `rpm` chuyển sang `channels`; khối "Cài bằng lệnh" ở `/tai-ve/`. Phụ thuộc Linux: PR #53.

- 13/11/2026 - ADR-0003 T2 gộp PR #49 (`290456b4`): `Tsudev.Files.*` -> `TsuFiles.*`, `TsuFiles.slnx`, tên hiển thị
  TsuFiles, kiểu giao diện Cú đêm (`ThemeStyle.NightOwl`, mặc định bản cài mới + Tối), logo `tsufiles-mark.*`, og-image.
  T3a bắt buộc cập nhật: PR #50 (`VersionGate`, `ForcedUpdateService`, `website/public/phien-ban.json`). Phiếu: `20261113-01`.

- 12/11/2026 - Phiếu `20261112-03` mục 2.1-2.2: sửa thứ tự `using` (`2d02d52b`), gộp PR #46 (P5a) và #47 (P6, thêm
  logo cú TsuFiles - T1 của ADR-0003), `main` @ `39af4028`. CodeQL báo 4 `cs/cleartext-storage` ở `Program.cs` là cảnh
  báo cũ của `main` (đổi đường dẫn), dương tính giả (ghi log `IntegrityLevel`). Chủ dự án chốt tên TsuFiles, lệnh
  `tsufiles` không bí danh, namespace `TsuFiles.*`, đổi tên repo ở phase cuối (ADR-0003).

- 12/11/2026 - Gộp #45 (P4 fuzz), #43 (P2 SBOM). Mở #46 (P5a), #47 (P6 logo + Ủng hộ VietQR VIB). Phiếu Ủng hộ cho
  cả hệ sinh thái + phiếu lựa chọn theo nền tảng (`~/projects/logs/handover/20261112-0{1,2}_*`). Bàn giao: `20261112-03`.
- 11/11/2026 - Phiếu `20261111-02`: thêm `packaging/package.json` (schema 1, khớp tên tệp Release `v2.4.0-vn.1`;
  `revision` = `vn.1`); gửi phiếu sửa bộ dựng cho `linux-packages`. Phiếu `20261111-03` (tài khoản gh): đã đọc, dùng
  mục 2. `release.yml`: thêm bước `actions/attest-build-provenance` v4.2.2 (PACKAGING.md mục 4.1) - có hiệu lực từ bản
  2.4.1; cách kiểm ở `docs/vi/PHAT-HANH.md` bước 5. PR #40 (CI 19/19 xanh) đã gộp, `3875c931`.

- 11/11/2026 - PR #36 thay PR #31 (Dependabot NuGet, đỏ mọi job): nâng Avalonia 12.1.6, Logging/Pkcs 10.0.15, Magick.NET
  15.1.0, Markdig 1.6.0, ExcelNumberFormat 1.2.0, AngleSharp 1.10.1, Tomlyn 2.11.1, MsgReader 6.2.1. CI 20/20 xanh.
  Đóng #31. Trên WSL: Engines trượt 2 (phông chữ), Setup trượt 15 (đường dẫn Windows) - lỗi môi trường, CI đạt.
- 11/11/2026 - **Phát hành `v2.4.0-vn.1`** (bản đầu tiên, latest): https://github.com/tsudev-org/tsufiles/releases/tag/v2.4.0-vn.1
  Workflow Release `42851826849` xanh; 8 gói (Windows Setup/Portable x64, Linux x64/arm64 tar.gz, macOS arm64/x64
  dmg+tar.gz) khớp SHA256SUMS; 5 tệp SHA256SUMS ký ECDSA trên WSL (`tools/sign-checksums-vn.sh`), đã tải `.sig`.
  Chạy thử gói Linux x64: `filee-cli --version` = 2.4.0-vn.1, `help` tiếng Việt, chuyển `.txt -> .md` đạt. Gộp PR #33
  (quy ước v3.3.0, job CI "Quy ước tsudev"). Ký SHA256SUMS không còn cần máy Windows.
  Website: chủ dự án deploy (Worker version `90e83133`); production `/tai-ve/` hiện đủ 8 gói, `/nhat-ky/` có mục
  2.4.0-vn.1, liên kết tải Setup.exe trả 200.
- 10/11/2026 - Phiếu `20261110-06`: gộp PR #30, #28 (hộp Giới thiệu liên kết tsudev.com, nhà phát hành tsudev), #32
  (CHANGELOG 2.4.0-vn.1); đẩy nhãn `v2.4.0-vn.1`.
- 10/11/2026 - Quy ước v3.3.0: `.standards-upstream` (miễn em-dash kế thừa theo dòng, KnifeLemon/Filee@64890f1e), sửa
  em-dash do fork ở `ru.json`, job CI "Quy ước tsudev" (`STANDARDS_VERIFY_UPSTREAM=1`). `check-standards.sh` ĐẠT.
  Đóng phiếu `20261110-01`, `20261109-01`.

- 10/11/2026 - Giao diện website đen tuyền + tím kiểu Supabase, bộ chọn Sáng/Tối/Hệ thống ở chân trang (phiếu
  `20261110-05`, PR #29, deploy `b57f2ec3`, nghiệm thu production). Ruleset "Bảo vệ main" (id 26937532: chặn
  force-push/xóa, bắt buộc PR + check `build`, `Quét lộ bí mật (gitleaks)`, admin chỉ bỏ qua khi gộp PR). Dependabot:
  13 PR lẻ tự đóng khi chuyển sang nhóm; gộp #18 (actions, SHA đã đối chiếu tag) và #22 (playwright); đóng #24 (nhóm
  NuGet có bản major SkiaSharp 3->4, xunit.v3 3->4 làm đỏ mọi job) và gộp #27 (bỏ qua bản major của NuGet).

- 10/11/2026 - Phiếu `20261109-05` mục 2: gộp PR #10 (đổi tên hiển thị + sửa tên ở thanh bên/Giới thiệu/Setup, kiểm
  lối tắt bộ cài, `ForkDefaults.Brand` không regex - hết sập `filee help engines`), PR #21 (URL `tsudev-org`, quy ước
  v3.2.0, README). Website `files.tsudev.com` (PR #20, Astro, Cloudflare Workers Static Assets) đã chạy trên production.
  Đóng phiếu 03, 04, 05. PR #25: nút đổi giao diện Sáng/Ấm/Tối/Theo hệ thống (phiếu `20261110-02`), đã deploy và
  nghiệm thu production.

- 09/11/2026 - Chuyển repo sang `tsudev-org` + Public (đã bật lại secret scanning/push protection); `tsudev-contact`, `app-la-ban` Public; gộp PR #16 (Dependabot hằng tháng), #17 (gitleaks binary); nhận diện tsudev.com cho 8 repo. Chi tiết: phiếu `20261109-05`.

- 09/11/2026 - Gộp PR #1 (khởi tạo fork); xác minh 2 test App chập chờn; mở PR #10 (đổi tên) và PR #15 (gitleaks binary ghim SHA-256, `.gitleaksignore` 6 dương tính giả upstream).

- 09/11/2026 - Đổi tên hiển thị "Filee" -> "tsudev-files" (ADR-0001): 6 commit trên `feat/doi-ten-hien-thi`; test Core/Cli/Platform đạt, App 2221/2242 đạt (2 lỗi thời gian nghi chập chờn, xem phiếu `20261109-04`). Thêm quyền `pull-requests: read` cho gitleaks (`fccc2d32`).

- 09/11/2026 - Việt hóa thông báo installer macOS; thêm `installer/{linux,macos}/HUONG-DAN-CAI-DAT.txt` và đóng gói kèm trong `build/build-portable.ps1`.
- 09/11/2026 - Soạn đề xuất miễn trừ em-dash cho mã kế thừa: `logs/handover/20261109-01_de-xuat-mien-tru-emdash-upstream.md`.
- 09/11/2026 - Việt hóa installer Linux (`say "<vi>" "<en>"`, `FILEE_LANG=en` ra tiếng Anh) và tiêu đề dự phòng menu Explorer; test `ForkLinuxInstallerTests` (commit `52ca56f0`).
- 09/11/2026 - Kiểm chứng và commit phần khởi tạo fork thành 5 commit trên nhánh `chore/khoi-tao-fork` (phiên trước tắt khi chưa commit). Kết quả test: phiếu `20261109-02`.
- 09/11/2026 - Khởi tạo fork từ `KnifeLemon/Filee@64890f1e` (v2.4.0): rà soát an toàn, tiếng Việt mặc định (GUI, Setup, CLI), trình cập nhật trỏ về repo riêng + khóa ký riêng, ghim action theo SHA, thêm CodeQL/gitleaks/Dependabot/kiểm tra bản dịch.

## Quyết định cũ (đã bị thay hoặc lỗi thời)

- 11/11/2026 - Tài khoản `gh` active là chung cho mọi phiên trên máy (phiên b4djl1h-cmdb hay đổi qua lại). Từ
  11/11/2026 chủ dự án thêm `b4djl1h` làm Owner `tsudev-org` (đã kiểm: org admin, repo admin) - cả `tsudev-tsudev` và
  `b4djl1h` đều ghi được, đổi tài khoản không còn chặn việc. Chỉ tránh đổi đúng lúc phiên khác đang push/merge; lệnh
  ghi lỗi quyền thì chạy `gh api user -q .login` trước.
- 10/11/2026 - Website `files.tsudev.com` (thư mục `website/`): Astro trang tĩnh, host Cloudflare Workers Static Assets
  (Worker `tsudev-files`, `custom_domain` trong `wrangler.jsonc`) thay vì Pages - OAuth của `wrangler login` không ghi
  được DNS cho CNAME của Pages. Deploy: chủ dự án chạy `cd website && npm run deploy`. JavaScript phía trình duyệt chỉ
  có `public/theme.js` (CSP `script-src 'self'`, không script nội tuyến). Giao diện: từ 10/11/2026 theo quyết định chung
  của hệ sinh thái (phiếu `20261110-05`): đen tuyền + tím, chỉ Sáng/Tối/Hệ thống, mặc định Tối.
- 10/11/2026 - ~~KHÔNG tắt JavaScript Detections~~ (lỗi thời từ 16/11/2026) - của Cloudflare (thiết lập cấp zone, ảnh hưởng mọi site *.tsudev.com;
  Bot Fight Mode cần nó nếu bật lại). Hệ quả chấp nhận: console files.tsudev.com báo CSP chặn script nội tuyến
  `/cdn-cgi/challenge-platform` do Cloudflare chèn; trang không ảnh hưởng. Không nới CSP. Hết lỗi khi site có phần
  chạy phía máy chủ sinh nonce (như tsudev.com). Web Analytics và Bot Fight Mode đã tắt (chủ dự án, 10/11).
- 10/11/2026 - Giữ tên lệnh `filee` (không đổi thành `tsudev-files`): script ngoài phụ thuộc, ADR-0001. Muốn có tên
  phụ `tsudev-files` thì cần ADR riêng.
- 09/11/2026 - Tên hiển thị là `tsudev-files`, định danh nội bộ giữ `Filee` (ADR-0001, `docs/adr/0001-doi-ten-hien-thi-tsudev-files.md`); tệp phát hành đổi thành `tsudev-files-<ver>-...`, trình cập nhật nhận cả hai tiền tố.
- 09/11/2026 - Giữ tên namespace/assembly `Filee.*` để gộp upstream dễ; mọi khác biệt của fork gom vào `src/Filee.Core/ForkDefaults.cs` + `Directory.Build.props`.
- 09/11/2026 - Khóa ký cập nhật ECDSA P-256 riêng; khóa bí mật ở `~/.config/tsudev-files/keys/update-key.pem` (0600, ngoài repo). Bản phát hành của upstream KHÔNG được bản fork chấp nhận.
- 09/11/2026 - ~~Giữ nút tài trợ trỏ về tác giả gốc KnifeLemon~~ - THAY bằng quyết định 11/11/2026 "Ủng hộ chỉ trỏ về tsudev".
