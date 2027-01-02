# PLAN.md - Kế hoạch theo Phase (TsuFiles)

> Nguồn sự thật của tiến độ (AGENT_PROTOCOL 4.2). Mỗi Phase: checklist + tiêu chí nghiệm thu; xong thì đánh `[x]` và ghi
> `logs/STATE.md`. Hàng đợi việc khác (TG1, phân phối, SignPath...) vẫn ở `logs/STATE.md`.

## Phase TM7a - Đổi tên TsuDEV → TsuMIND (làm ngay)

Phiếu: `logs/handover/20261130-TM7_doi-ten-tsudev-tsumind.md` (B0-B7, B9 phần cấu hình, B11, B12).

- [x] B11 URL `tsudev-org` → `tsumind-org` + bộ quy ước `v10.7.0` (PR #147)
- [x] B1 kiểm kê: trước 1108 dòng khớp `tsu ?dev` (phiếu mục 4), sau B11 1071; sau TM7a `check-naming` strict = 0
- [x] B2 `allowlist-legacy.txt` (lịch sử, tên bên thứ ba, hợp đồng updater, khoá; mục TẠM cho phần chờ)
- [x] B3 chữ hiển thị TsuDEV → TsuMIND (Company/Copyright/Publisher, CLI help, i18n, website, OG image, tài liệu)
- [x] B4 định danh: `TSUFILES_FUZZ_ITERATIONS`, `TSUFILES_UNSIGNED_WINDOWS`, `TSUFILES_SKIP_PROPS_CHECK` (đọc tên cũ tới
      TM11); khoá theme website `tsumind-theme` (đọc `tsudev-theme` khi khoá mới trống, có ca kiểm); `tools/doi-ten-tsufiles.py`
- [x] B5 chân trang website: biểu tượng TsuMIND (`.standards/assets/brand/tsumind/dist/symbol`); logo sản phẩm giữ
- [x] B6 không còn `/home/devtsuitstmy`
- [x] B7 CI: `check-naming.sh` (`NAMING_LEGACY=full NAMING_STRICT=1`) trong `security.yml` job "Quy ước tsumind"
- [x] B9 (phần cấu hình) tên miền gom một chỗ: `ForkDefaults.EcosystemDomain` (.NET), `website/src/lib/ten-mien.mjs`

Nghiệm thu: build/format/test xanh; `check-naming` strict thoát 0; `check-standards.sh` + `sync-standards.sh --check` đạt.

## Phase TM7c - Định danh app + chuyển dữ liệu (B8)

Làm ngay được (không phụ thuộc hạ tầng); tách Phase vì chạm trình cài 3 nền tảng và cần test di trú.

- [x] macOS: `CFBundleIdentifier` `com.tsudev.tsufiles` → `com.tsumind.tsufiles` (`installer/macos/Info.plist`,
      `ForkDefaults.BundleIdentifier`, `installer/macos/uninstall.sh` nhận cả hai, dịch vụ Finder); ghi chú cấp lại quyền
- [x] Linux: tệp `com.tsumind.tsufiles.desktop` (install.sh xoá tệp cũ `com.tsudev.tsufiles.desktop`, uninstall xoá cả
      hai) + test `LinuxInstallerTests` theo khuôn di trú `com.filee` → `com.tsudev`
- [x] GNOME: UUID tiện ích `tsufiles-donut@tsumind.com` (`git mv` thư mục; install tắt + gỡ UUID cũ; `tests/gnome`)
- [x] Lotus Share: mở bằng `com.tsumind.lotusshare`, lùi về `com.tsudev.lotusshare` khi chưa có (theo TM7 của repo lotus-share)
- [x] Windows: kiểm AppUserModelID/registry/mutex còn chuỗi `tsudev` không (đo 30/11: không thấy); giữ `TsuFiles`
- [x] Không đổi khoá ký/updater (`git diff` khoá công khai rỗng); xoá mục TẠM "B8" khỏi `allowlist-legacy.txt`

Nghiệm thu: test di trú Linux/macOS xanh; cài đè bản cũ không để lại lối tắt/tiện ích trùng; strict gate thoát 0.
Kết quả 30/11/2026 (nhánh `chore/tm7c-dinh-danh-app`): 4 test mới (`LinuxInstallerTests` nâng cấp 2.4.1 + giữ tệp lạ +
gỡ mọi tên, `MacOSIntegrationTests` LaunchAgent cũ, `LotusShareTests` mã gói cũ/mới/nhị phân); Platform 131 + Core 1302
xanh; format, `check-naming` strict, `doi-ten-tsufiles --kiem`, `check-standards` đạt; khoá ký/updater không đổi.
Windows: không có `tsudev` trong AppUserModelID/registry/mutex (`src/TsuFiles.Platform.Windows`, `src/TsuFiles.Setup`).

## Phase TM7b - Phần chờ (mở khoá bên ngoài)

| Mục | Điều kiện mở khoá | Việc khi mở khoá |
| --- | --- | --- |
| B9 bật `*.tsumind.com` | `curl -sI https://files.tsumind.com` và `https://tsumind.com` trả `200` (TM4 + TM6; đo 30/11/2026: chưa phân giải) | Đổi `ForkDefaults.EcosystemDomain` + `website/src/lib/ten-mien.mjs`; thêm route `files.tsumind.com` vào `website/wrangler.jsonc` (giữ route cũ tới TM11); sửa tệp tĩnh `website/public/{robots.txt,.well-known/security.txt}`, nhãn ảnh OG (`tools/thuong-hieu/tao-tai-san.py`), README, tài liệu; test `VersionGateTests`, `SponsorTests`, `QuietAppTests`, `ForkBrandingTests`; deploy website; xoá mục TẠM "B9" |
| Email `security@tsumind.com` | TM10 báo xong | `security.txt`, `security.astro`, `check-dist.mjs`, SECURITY.md |
| B10 updater + gói | B8 xong + kênh `*.tsumind.com` phục vụ | `phien-ban.json` trên tên mới; winget `tsumind.TsuFiles` (`packaging/package.json`), Scoop/Homebrew/APT-RPM theo phiếu repo gói; giữ tệp `tsudev-files-*` cho updater 2.4.0-vn.1; xoá mục TẠM "B10" |
| Bước 5 org trống `tsudev-org` | Mọi repo về 0 dòng `tsudev-org/` | Việc của phiên điều phối - repo này đã về 0 (trừ lịch sử + chứng thực bản cũ) |
| TM11 dọn song song | Phiếu TM11 | Bỏ đọc tên biến/khoá cũ (`TMNC-EXCEPTION`) |

## Phase UQ1 - TG1 G3a2: bỏ HWP/HWPX (nhánh cục bộ có sẵn) - XONG #158

Chủ dự án uỷ quyền 01/12/2026 làm tiếp tới hết (kể cả repo tệp build + khoá dự phòng).

- [x] Rebase `feat/tg1-g3a2-bo-hwp` (worktree `../tsufiles-g3b`, schema 82) lên `main`, giải xung đột với #145 (schema 81)
- [x] Build 0 cảnh báo, `dotnet format --severity warn`, Core/Cli/Engines lọc vùng sửa, i18n, `doi-ten --kiem`, lock NuGet
- [x] Mở PR **#158**; chạm vùng code owner (workflow, `build/`, SECURITY, THIRD-PARTY-NOTICES) ⇒ 👤 duyệt

Nghiệm thu: CI xanh. (Sửa 01/12: rhwp VẪN giữ - G3a2 chỉ bỏ định dạng HWP; rhwp ARM64 chuyển sang UQ2.)

## Phase UQ2 - Repo tệp build `tsumind-org/tsufiles-assets` (làm lại P1 #42) - XONG #159

- [x] Kiểm tên `tsufiles-assets` không thuộc danh sách tên cũ cấm; tạo repo công khai trong `tsumind-org` (README, LICENSE
      ghi nguồn + giấy phép từng tệp), bật immutable releases, secret scanning + push protection
- [x] Tải tệp đang ghim từ `dl.filee.sh` (phông Noto, Magick.Native macOS 2026.1010.1943, rhwp ARM64), đối chiếu SHA-256 ghim, đăng lên
      Release bất biến; đo lại SHA-256 từ URL mới
- [x] Đổi URL trong `build/fetch-*.ps1`, tài liệu, bỏ bước gương R2 upstream ở `sign-release.ps1` - PR **#159** (👤 duyệt); #42 đã đóng

Nghiệm thu: `git grep dl.filee.sh` chỉ còn trích dẫn lịch sử (`sign-release.ps1` gương R2 upstream ghi rõ không dùng);
CI xanh. PR chạm `build/` ⇒ 👤 duyệt.

## Phase UQ3 - Vòng khoá cập nhật + khoá dự phòng (làm lại P3 #44) - XONG #161 (còn 👤 cất khoá)

- [x] `UpdateSignature.Verify` nhận vòng khoá `<chính>|<dự phòng>` (2-4 khoá), từ chối SPKI có byte thừa; test vòng khoá +
      test âm (khoá ngoài vòng, chữ ký sai)
- [x] Tạo khoá dự phòng P-256 ngoài git: `~/.config/tsufiles/keys/update-key-du-phong.enc.pem` (PKCS#8 mã hoá, 600, thư mục
      700); passphrase ngẫu nhiên ở tệp riêng `~/.config/tsumind/tsufiles-khoa-du-phong.env` (600). KHÔNG in giá trị
- [x] Thêm khoá công khai dự phòng vào `TsuFilesUpdatePublicKey`; `sign-checksums-vn.sh` kiểm khoá thuộc vòng
- [x] `docs/vi/PHAT-HANH.md` mục quy trình thay khoá; đóng #44 kèm liên kết
- [x] 👤 (01/12 xong: `.enc.pem` trên OneDrive, passphrase trong trình quản lý mật khẩu, XK1/XK2 ĐÓNG #167) chép khoá dự phòng + passphrase ra nơi ngoại tuyến (USB mã hoá / trình quản lý mật khẩu) rồi xoá tệp passphrase
      khỏi máy; cân nhắc mã hoá khoá chính (`update-key.pem` đang ở dạng thô)

Nghiệm thu: test xanh; bản đã cài (chỉ tin khoá chính) không đổi hành vi; khoá chính KHÔNG đổi/xoay. PR chạm vùng code
owner ⇒ 👤 duyệt.

## Phase VP1 - Rà định dạng chuyển đổi tệp văn phòng + làm sạch codebase (01/12/2026)

- [x] Đối chiếu bằng Microsoft Word (COM) 8 PDF hành chính thật: bản 2.4.1-vn.1 PDF sang DOCX MẤT hết đường kẻ (lỗi chủ dự
      án báo); `main` giữ mọi đường kẻ thấy được (ảnh nền sau chữ) ở cả .docx lẫn .doc - cần bản phát hành mới để tới người dùng
- [x] Sửa: PDF phông không nhúng (Excel/Word xuất) - PdfPig cho mỗi chữ cả hộp bao của phông ⇒ PDF sang XLSX báo "không có
      bảng", ngày dính họ tên ô bên; đo chữ theo bước tiến (`LetterWidth`, `HorizontalBox`) + ngưỡng tách chữ tương ứng
- [x] Sửa: bố cục chính xác gộp chữ hai ô cạnh nhau vào một hộp chữ ⇒ phông Word rộng hơn đẩy chữ đè đường kẻ; tách tại
      đường kẻ dọc (`ExactLines`)
- [x] 3 test hồi quy `PdfMissingFontTests` (đỏ khi chưa sửa, xanh khi sửa)
- [x] Làm sạch: gỡ 3 worktree đã gộp + 1 worktree tạm, xoá 65 nhánh cục bộ đã gộp/lỗi thời, chuyển 3 tệp thật của chủ dự
      án ra khỏi gốc repo (về thư mục thử `Downloads/test-tsufiles`, không commit)
- [x] 👤 xoá 77 nhánh xa đã gộp + bật "Automatically delete head branches" (`delete_branch_on_merge=true`, 01/12)
- [x] Excel COM (02/12, Excel 16 đã kích hoạt): đo 10 XLSX thật qua CLI bản Windows - 6 đạt, 2 `RPC_E_CALL_REJECTED`, 2 quá
      5 phút. Thêm bộ lọc COM bận `OfficeMessageFilter` (IMessageFilter, thử lại "retry later" mỗi 250 ms trong thời hạn lần
      chuyển) ⇒ 2 tệp bị từ chối nay đạt (8/10). Hai tệp còn lại chậm thật, không phải lỗi COM: một trang tính 19.800 dòng dàn
      4.485 trang (Excel tự chạy cần 8,3 phút, PDF 20 MB), một tệp 34 MB hình vẽ - Office nhường đường như thiết kế.
- [x] Sửa: Office nhường đường mà không còn đường nào ⇒ sự kiện `file` của `convert --json` báo `error.no_route` trước khi
      ghi đè lỗi gốc; nay báo ngay lỗi của engine (test `GivesWayTests`, đỏ khi chưa sửa)
- Đề xuất Phase sau (chưa làm): thời hạn Office theo số trang (`PageSetup.Pages.Count` đo trong ~1 giây) thay vì cố định
  5 phút, hoặc báo người dùng "tệp quá lớn cho Office" kèm gợi ý cài LibreOffice khi máy chưa có đường dự phòng.

Nghiệm thu: test Engines xanh (trừ lỗi môi trường đã biết), cổng format/đổi tên/đặt tên/i18n đạt, PR gộp khi CI xanh.

## Phase NN1 - Bộ quy ước v11.1.0: nền tảng theo giai đoạn, website, token ADR-0003, thư mục dữ liệu (02/12/2026)

Phiếu: `logs/handover/20261202-NN1_*`, `20261202-DL1_*`, `20261202-TK1-ADR3_*`. PR #174 (`chore/nn1-dl1-tk1`), #176 (job deploy tầng 0), #177 (bộ quy ước v11.3.0, TMP1).

- [x] Commit phiếu NN1; đồng bộ `.standards/` v10.10.0 → v11.1.0, rồi v11.1.1 (check-naming quét UTF-16 BOM) (hai lượt, `check-standards` đạt)
- [x] NN1: `docs/ARCHITECTURE.md` mục "Nền tảng theo giai đoạn" (GĐ1 Windows → GĐ2 Linux → GĐ3 macOS, cổng chuyển) +
      "Website sản phẩm" (hero "bảng thao tác", thứ tự khối, điểm nhấn); 3 dòng `AGENTS.md` B.1 (giai đoạn, website, token)
- [x] NN1: đối chiếu 6 quy tắc `LANGUAGE_SELECTION.md` 5.2 + khối bắt buộc `PRODUCT_POLICY.md` 5.1 ⇒ Phase NN1-B, NN1-W
- [x] DL1: so mọi định danh quyết định nơi lưu dữ liệu với `v2.4.1-vn.1` (kết quả ở phiếu DL1 mục 3)
- [x] TK1: xếp tầng token (`AGENTS.md` B.1); `tools/deploy-website.sh` đọc tầng 1 `cloudflare-tsumind-workers.env`, từ chối
      `cloudflare.env`; job "Deploy production" (tầng 0) trong `website.yml` (#176, đã gộp; chạy trên `main` đạt), bỏ qua khi chưa có secret; sổ hạn HT1 đã kiểm
- [x] Token tầng 1 `cloudflare-tsumind-workers.env` (chủ dự án tạo 02/12): `--kiem` đạt, deploy thật (Worker `d021ce64`),
      `files.tsumind.com` + `files.tsudev.com` trả 200; Environment `production` (chỉ `main`) đã tạo
- [x] Secret token CI tầng 0 (`CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID`) vào Environment `production` (02/12: lần chạy
      46836193779 trên `main` deploy thật Worker `3da71c75`, hai host 200)

Nghiệm thu: `check-standards` + `sync-standards --check` đạt; cổng format/đổi tên/đặt tên; workflow YAML hợp lệ; PR gộp khi
CI xanh. Phần 👤 không chặn đóng Phase - mở lại khi có token.

## Phase DT1 - Dọn tên cũ `Filee`/`filee.sh` ngoài hợp đồng bản đã cài (02/12/2026) - XONG #181, #182

Chủ dự án uỷ quyền 02/12/2026: loại bỏ/thay mọi tên cũ không cần thiết bằng tên hệ TsuMIND. Nguyên tắc: tên nào bản đã
cài còn đọc (updater 2.4.0-vn.1, gói MSIX menu Explorer đã đăng ký, registry Setup, thư mục cài Linux) là HỢP ĐỒNG - giữ
và liệt kê ở ADR-0003 mục 9; còn lại đổi sang `TsuFiles`/`tsufiles`/`tsumind.com`. `dl.filee.sh` đã hết từ UQ2 (#159).

- [x] Hiện ra ngoài: chữ ký Authenticode `/d TsuFiles /du https://files.tsumind.com` (`build/sign-windows.ps1`); PRODID
      iCalendar `-//TsuMIND//TsuFiles//EN`; mẫu báo lỗi trỏ đúng tên log `tsufiles-<ngày>.log`; ví dụ đường dẫn khoá
- [x] Định danh nội bộ lúc chạy (không bản cài nào đọc): tiền tố tệp/thư mục tạm (`Filee-update`, `Filee-Setup*`,
      `Filee-Uninstall-*` - nhận cả tên cũ, `filee-thumb`, `filee-warmup`, `filee-msix`...), khoá phông `fonts:Filee`, tên
      mutex/pipe một phiên bản, `assemblyIdentity`, User-Agent build; tiền tố danh sách tệp `TsuFiles-convert-` (DLL + app
      cùng phát hành; app nhận cả `Filee-convert-` khi Explorer còn giữ DLL cũ)
- [x] Chú thích/tài liệu còn lệnh `filee` → `tsufiles`; dữ liệu test URL `filee.sh` → `example.com`
- [x] Mã nguồn menu Explorer `src/Filee.ExplorerMenu/` → `src/TsuFiles.ExplorerMenu/` (tệp nguồn đổi tên; tên DLL/MSIX,
      tên gói, publisher, CLSID GIỮ - gói đã đăng ký cần quyền quản trị để đăng ký lại)
- [x] CI (PR riêng, vùng nhạy cảm chờ chủ dự án): đường dẫn tạm `filee-screens`, `filee-startup.log`, `filee-smoke`,
      thư mục checkout `filee`
- [x] ADR-0003 mục 9: bảng tên cũ GIỮ vì hợp đồng + lý do + khi nào bỏ được; `tools/xoa-ten-cu.py --kiem` sạch

Kết quả 02/12/2026: tách 2 PR - **DT1a** (mã/test/tài liệu ngoài vùng code owner: PRODID, tệp tạm, khoá phông, mutex, định danh,
chú thích) và **DT1b** (vùng code owner ⇒ 👤 duyệt: thư mục mã menu Explorer + `build/`, chữ ký Authenticode, ví dụ khoá,
`installer/`, workflow CI, ADR-0003 mục 9, tiền tố `TsuFiles-convert-`, `UpdateService`). `git grep -i filee` ngoài lịch sử/giấy phép chỉ còn tên trong bảng ADR-0003 mục 9.

Nghiệm thu: build 0 cảnh báo, `dotnet format`, test lọc vùng sửa xanh (Core/Engines/App/Setup/Platform), `check_i18n_vi`,
`doi-ten-tsufiles --kiem`, `xoa-ten-cu --kiem`, `check-naming` strict; `git grep -i filee` ngoài lịch sử/giấy phép chỉ còn
mục ở ADR-0003 mục 9; CI xanh.

## Phase NN1-B - Khoảng trống ngôn ngữ mạnh + kiến trúc bảo mật (`LANGUAGE_SELECTION.md` 5.2) - XONG #184, #185, #186

Không viết lại stack (.NET giữ theo hàng "Fork có sẵn" bảng 5.2, mục 8 điểm 5).

- [x] Quy tắc 4: bật `TreatWarningsAsErrors` cho mọi dự án .NET - đo số cảnh báo hiện có (`dotnet build -warnaserror`
      thử), sửa hết, rồi bật ở **PR riêng**; tắt cảnh báo nào phải có chú thích lý do tại chỗ (`NoWarn` CS1591/CS1573 có sẵn)
- [x] Quy tắc 1 + 4: website - `tsconfig.json` kế thừa `astro/tsconfigs/strictest` (`strict` + `noUncheckedIndexedAccess`)
      cho `website/src/lib/*.ts`, chạy `astro check` trong `website.yml`
- [x] Quy tắc 5: `docs/THREAT_MODEL.md` (STRIDE) - gom từ `docs/vi/KIEN-TRUC-BAO-MAT.md` mục 2 theo từng bề mặt: tệp đầu vào
      + engine ngoài, updater, kéo thả từ trình duyệt, Explorer/Finder/Nautilus, chia sẻ điện thoại (Lotus Share), CLI/watch folder
- [x] Quy tắc 2: mô-đun C cũ `src/Filee.ExplorerMenu/` (kế thừa, không đọc nội dung tệp) - ghi miễn trong THREAT_MODEL;
      không thêm mã C/C++ mới. Fuzz bộ đọc định dạng có sẵn (`fuzz.yml`, hằng tuần) - rà danh sách mục tiêu đủ bộ phân tích
      định dạng tự viết
- [x] Quy tắc 6: chữ ký cập nhật (ECDSA P-256 trên `SHA256SUMS`, `.sig` rời) chưa mang tên thuật toán - định dạng có sẵn
      được giữ; khi đổi định dạng ký/`phien-ban.json` schema 2 thì thêm `alg` + phiên bản (ghi vào `docs/vi/PHAT-HANH.md`)
- [x] Fuzz còn thiếu (THREAT_MODEL mục 4): Shapefile + DBF, XLS (`XlsLayout`), `BrowserDragFormats`, `SetupPayload` -
      bộ máy dùng chung `tests/Shared/FuzzHarness.cs`; lượt đầu 20.000 vòng không lỗi. `fuzz.yml` thêm
      `TsuFiles.Setup.Tests` (#192)

Tiến độ 02/12/2026: đo 0 cảnh báo (Linux Debug/Release, CI Windows ARM64) ⇒ bật thẳng ở **#185** (👤 `Directory.Build.props`);
website strictest + `astro check` trong `npm run build` ở **#184** (👤 `ung-ho.ts`; sửa lỗi thật `laNgoai` ReferenceError);
THREAT_MODEL + miễn C + crypto-agility (THREAT_MODEL mục 3, 5) + 13 mục tiêu fuzz mới ở PR `docs/nn1b-threat-model` - lượt
5.000 vòng tìm ra và sửa 2 lỗi (APNG treo, EGG cấp phát 1,8 GiB).

Nghiệm thu: build `-warnaserror` xanh trên CI; `astro check` 0 lỗi; THREAT_MODEL có bảng STRIDE cho mỗi bề mặt.

## Phase NN1-W - Khối bắt buộc website (`PRODUCT_POLICY.md` 5.1) - XONG #188, #189 (còn 👤 rà câu chữ)

- [x] `/privacy/`, `/terms/` trên `files.tsumind.com` - phần RIÊNG của TsuFiles, bổ sung trang chung `tsumind.com/privacy`,
      `/terms` (bên kiểm soát, đầu mối, luật áp dụng ở đó; không chép thông tin chủ sở hữu); `/privacy/` liệt kê đủ kết nối
      mạng của app (đối chiếu mã), neo `#dang-nhap`; chân trang trỏ trang riêng; sitemap + `check-dist.mjs` đòi đủ trang
- [x] Khối "Câu hỏi thường gặp" ở trang chủ (`<details>`, không JS; bố cục riêng, khai ở `docs/ARCHITECTURE.md`)
- [x] Khối nền tảng "Có trên Windows, Linux" / macOS "Tạm dừng, sắp có lại" (quý 1/2027), không thu email chờ
- [x] JSON-LD `SoftwareApplication` (trang chủ, `check-dist.mjs` kiểm JSON + `<` đã thoát; CSP không đổi); `hreflang`
      `vi` + `x-default` (chưa có bản tiếng Anh - lý do ở ARCHITECTURE); ảnh OG giữ `/og-image.png` (lệch `BRAND_ASSETS`
      12 ↔ `PRODUCT_POLICY` 5.1 - báo bộ quy ước)
- [x] Header tài khoản `ECOSYSTEM_IDENTITY.md` 4.3: KHÔNG áp - chỉ cho site có đăng nhập, TsuFiles hạng C không tài khoản
- [x] Ngân sách tốc độ: `npm run check:perf` (Playwright, 4G chậm + CPU 4x): 15 trang LCP 1,2-1,7 giây, JS 2,5 KB gzip,
      CLS <= 0,05
- [x] Bước `check:perf` trong `website.yml` - PR #189 (gộp 02/12/2026, chủ dự án duyệt)
- [x] Deploy tầng 0 (run 46905537879 trên `main`, hai host 200) + kiểm production: `/privacy/`, `/terms/`, sitemap 200;
      JSON-LD, FAQ, khối nền tảng, hreflang có mặt; CSP không đổi. Lệch `og.png` + header tài khoản đã nhắn phiên bộ quy ước
- [ ] 👤 Rà câu chữ `/privacy/`, `/terms/` (LEGAL_COMPLIANCE mục 7 O7: luật sư rà lần cuối)

Nghiệm thu: `npm run build` + `check:a11y` + `check:theme` xanh; ngân sách đạt; deploy (tầng 0/1) và kiểm trên production.

## Phase UT1 - Dừng Linux theo ADR-0009 bộ quy ước (02/12/2026, chủ dự án chốt) - XONG #193

Phiếu `logs/handover/20261202-UT1_*.md`, [ADR-0008](adr/0008-tam-dung-linux.md).

- [x] `ci.yml`, `release.yml` thôi gọi `portable.yml` (chỉ còn chạy tay); job test trên runner Linux giữ
- [x] `packaging/package.json` bỏ asset `linux-*`, kênh `apt`/`rpm`; tệp Linux 2.4.x giữ trên Releases
- [x] `phien-ban.json` `platforms.{linux,macos}.paused: true` (bản đã cài bỏ qua - test `VersionGateTests`; `check-dist.mjs` kiểm)
- [x] Website (trang chủ, Tải về, FAQ), README vi/en, CHANGELOG, ARCHITECTURE, AGENTS B.1, PHAT-HANH, CAP-NHAT-BAT-BUOC
- [x] Chủ dự án duyệt + gộp #193; job "Deploy production" (run 46923638202) đưa website lên, `phien-ban.json` production có `paused`
- [x] Sync bộ quy ước `v12.3.0` (#197); cổng 5g đạt

Nghiệm thu: CI không còn job Linux đóng gói; Windows xanh; website build + `check-dist` đạt.

## Phase NB1R - Dữ liệu tuyệt đối ở thiết bị: kiểm kê đường mạng, `network-egress.json` (trước bản phát hành kế)

Phiếu `logs/handover/20261202-NB1R_*.md` (bảng kiểm kê ở mục Kết quả), bộ quy ước ADR-0008 (`v12.3.0`).

- [x] Kiểm kê mọi đường mạng (URL, HttpClient, SDK), báo lỗi/telemetry, phông/CDN, vị trí dữ liệu - bảng vào phiếu
- [x] Xếp loại: cập nhật E1/E2; engine + dữ liệu OCR E2 (SHA-256 ghim); chia sẻ LAN E4; kéo thả URL E5 - sửa cho đủ 7 điều
      kiện (tắt mặc định `DownloadLinks`, bỏ tuỳ chọn mở mạng nội bộ, UA `TsuMIND/TsuFiles`) + [ADR-0009](adr/0009-tai-tep-tu-lien-ket-keo-tha-e5.md);
      bỏ dữ liệu người dùng khỏi URL mở trình duyệt (tên phông, đuôi tệp)
- [x] `network-egress.json` ở gốc repo (`neutral_hosts` cho không gian tên định dạng; `scan_exclude` `tools/**`,
      `website/scripts/**`); cổng `check-network-egress.sh` ĐẠT
- [x] `/privacy/` đúng câu chữ ADR-0008; ARCHITECTURE, THREAT_MODEL, CODE_SIGNING_POLICY, hướng dẫn website
- [x] 👤 Chủ dự án duyệt ADR-0009 (E5) khi duyệt PR NB1R (#198 gộp 03/12/2026)
- [x] Test mất mạng + đo proxy trên Windows (`docs/vi/PHAT-HANH.md` bước 1): 0 yêu cầu ngoài E1-E5
      (31/12, bản di động 26.12.3101 qua proxy ghi nhật ký,
      40 giây, mở app và chuyển 2 PDF sang DOCX: chỉ `api.github.com`, `tsumind.com`, 0 kết nối thẳng;
      proxy từ chối mọi kết nối: app vẫn chạy, chuyển đủ 2/2)

## Phase CI1 - CI ngắn và bền khi GitHub sự cố (03/12/2026, chủ dự án uỷ quyền) - XONG 13/12

Bối cảnh: #194, #195 không có run suốt sự cố Webhooks/Actions của GitHub; CI đầy đủ khoảng 80 phút nên hàng đợi sau sự cố
tan chậm. Quy trình: `docs/vi/SU-CO-CI.md`.

- [x] `tools/kich-lai-ci.sh`: kiểm `githubstatus.com`, liệt kê PR agent 0 run Actions, `--lam` chạy tay workflow (GitHub
      sự cố) hoặc đóng/mở lại PR (GitHub ổn) + kiểm chứng; `ci.yml` thêm `workflow_dispatch` (security.yml đã có)
- [x] `docs/vi/SU-CO-CI.md` (nhận dạng, xử lý, không làm), `AGENTS.md` B.4; phiếu KN gửi bộ quy ước để thành quy tắc chung
- [x] (13/12 đo: job `changes` của `ci.yml` đã bỏ build/test cho `*.md` (gồm `logs/`), `docs/`, siêu dữ liệu repo - PR #295 CI 9 giây, Bảo mật 3 phút 41 giây; `.standards/` không thêm vì PR đồng bộ luôn kèm `scripts/`) Đường nhanh: PR chỉ sửa `docs/`, `logs/`, `.standards/`, `*.md` chạy job nhẹ (lint + check-standards) mà vẫn thoả
      check bắt buộc `build` (sửa job `changes` trong `ci.yml` - workflow, chủ dự án duyệt)
- [x] (13/12 đo PR #296: build-core 9 phút 20, ui-tests 3 mảnh song song 5-8 phút, format 1 phút 51; cả run 10 phút - 11 lần chạy main gần nhất 10-11 phút) Đo và rút ngắn CI đầy đủ: thời gian từng job, chia/thu gọn test giao diện Windows, cache build; mục tiêu < 40 phút
      (đo 03/12: PR ~12 phút đường dài nhất; phần còn lại chuyển Phase TG2)

Nghiệm thu: PR chỉ tài liệu xanh < 10 phút; CI đầy đủ < 40 phút; script chạy đúng cả lúc GitHub sự cố (thoát 2) và sau
khôi phục (kích lại + có run).

## Phase TG2 - Tinh gọn build theo thứ tự nền tảng Website → Windows (03/12/2026, chủ dự án yêu cầu)

Số đo 03/12/2026: CI của PR có đường dài nhất `build-core` 11,8 phút (ui-tests 3 mảnh 4,6-8,6 phút, `metadata (linux-x64)` 2,7) - đã
dưới mục tiêu 40 phút của CI1 nếu không kẹt hàng đợi; job `build (win-arm64)` 33,9 phút chạy trên MỌI lần đẩy `main` (không phải
check bắt buộc, không ra gói vì rhwp ARM64 chưa ghim); build cục bộ cả solution 7 phút.

- [x] Chủ dự án chốt 03/12/2026: **một target `win-x64`** ([ADR-0010](adr/0010-chi-mot-target-windows-x64.md)); `build (win-arm64)`
      chỉ chạy tay (`ci.yml` `workflow_dispatch` ô `arm64`), bớt ~34 phút runner mỗi lần gộp; vòng lập trình Debug x64 + cách chạy
      tay ARM64 ở `docs/vi/PHAT-TRIEN.md`; ngoại lệ phải làm ARM64 ở ADR-0010 mục 2.5 - PR riêng (workflow, 👤 duyệt)
- [x] Xoá `magick-native-macos.yml` (khôi phục: `git show 156ddf4b:...`, ADR-0010 mục 2.3) - cùng PR
- [x] Phiếu cho bộ quy ước: `tsumind-standards` `logs/handover/20261203-KN5_mot-target-x64-vong-lap-debug-uu-tien-chinh-xac.md`
- [x] Đo từng bước (run 47014063942, 03/12): `build-core` 11,9 phút = restore 36 s, `dotnet format` 146 s, build 70 s, Explorer
      menu 65 s, test 308 s, kiểm trình cài 52 s; ui-tests 5,7-5,9 phút (restore 40-55 s). Sửa: `dotnet format` sang job Linux
      `format` chạy song song (check `build` chờ nó), cache NuGet theo `**/packages.lock.json` (`--locked-mode` đối chiếu
      contentHash). `release.yml` cố ý KHÔNG cache (bản phát hành không nhận gì từ cache dùng chung) - cùng PR #200
- [x] Rà `tools/` + `build/` (03/12): mọi tệp đều có nơi gọi - không xoá. `fetch-engines-linux.sh` (dựng/test trên WSL, README),
      `build/check-macho-minos.py` (nhánh macOS của `build-portable.ps1`, ADR-0008 giữ cho ngày nối lại), `do-chat-luong/sosanh.py`
      (bộ so sánh độ chính xác TG3 G5), `qr/doi-chieu-qr.py` (sinh dữ liệu đối chiếu `QrCodeTests`, chạy tay). Quét mã chết: 994
      kiểu trong `src/`, không kiểu nào chỉ xuất hiện ở chỗ khai báo (trừ 3 lớp extension dùng qua phương thức)
- [x] Rà phiếu TG1: G3a/G3b/G4 đã xong (#135, #158, schema 80-82). Chủ dự án uỷ quyền chọn phương án tối ưu (03/12/2026) ⇒ chốt
      Phase **TG3** dưới (bỏ 3D, Ảnh → 3D, ICNS; gói nhẹ G5; tài liệu G6). Giữ rhwp (bộ dựng PDF giữ bố cục của tài liệu)
- [x] `release.yml` (v2.4.1-vn.1): job `windows` 64,8 phút, trong đó UI test một lượt 50,3 ⇒ chia 3 mảnh song song như CI (job
      `ui-tests`, `windows` cần nó), ước còn ~22 phút - #206. KHÔNG cache NuGet ở đường phát hành

Nghiệm thu: CI PR < 15 phút ổn định; không job dài chạy mỗi lần gộp mà không ra sản phẩm; `check-standards.sh` đạt.

## Phase TG3 - TG1 phần cuối: bỏ 3D/ICNS, gói nhẹ, tài liệu (chốt 03/12/2026) - XONG #211, #212, #213

Nguyên tắc chọn: giữ mọi thứ phục vụ chuyển đổi chính xác tệp văn phòng/hành chính/địa chính (chữ, đường kẻ, hình đúng tệp gốc);
bỏ phần không thuộc mục tiêu đó vì mỗi engine thêm là thêm ma trận test và thời gian build.

- [x] G3c: bỏ `ModelConverter` (mô hình 3D), `ImageTo3DConverter` (Ảnh → 3D), `IcnsConverter` (biểu tượng macOS - macOS dừng):
      mã, test, fixture, preset/cài đặt di trú (schema mới), CLI trả lỗi rõ + giữ khoá JSON, i18n, `docs/ENGINES.md` - nhánh
      `feat/tg3-bo-3d-icns` (03/12): schema 83 (`Remove3dIcns`, bước v15/v22 cũ không còn thêm 3D để di trú lặp lại bất biến),
      gỡ SharpGLTF + lock file, tab "3D & CAD" → "CAD", 8 định dạng rời registry (267 → 259), Engines −4,4k dòng; CLI báo
      `unknown format 'icns'`/`This file type isn't supported (.stl)`. Test: Core 1303 xanh, Cli 95 xanh, App lọc 148 xanh,
      Engines lọc 2262 xanh (2 đỏ do thiếu phông Hàn trên WSL - lỗi môi trường đã biết). Website `/dinh-dang/` để G6
- [x] G5: gói nhẹ (03/12, `Directory.Build.targets`). Đo bản win-x64 App + CLI (chưa gồm rhwp/7-Zip/menu Explorer):
      | Phương án | Thư mục | Zip | Payload LZMA (ước, `xz -9`) | Mở cửa sổ (trung vị, Windows 11) |
      | --- | --- | --- | --- | --- |
      | Trước: ReadyToRun mọi assembly | 219 MB | 97 MB | 71,7 MB | ~3,9-4,3 s |
      | Không ReadyToRun | 175 MB | 77 MB | - | ~6,6-6,9 s |
      | **Chọn: ReadyToRun chỉ assembly khởi động** | **191 MB** | **85 MB** | **62,5 MB** | **~4,4 s** (ngang trước, trong sai số) |
      Danh sách khởi động lấy theo số đo `DOTNET_JitDisasmSummary`: thêm `TsuFiles.Engines` (348 hàm dựng registry), `Avalonia.Native`
      (290 hàm khởi tạo module MicroCom, nạp cả trên Windows), `SharpHook` ⇒ số hàm JIT lúc mở bằng bản cũ (8188/8189). Thêm: không
      đóng gói tệp tài liệu XML (~3 MB), bỏ `Microsoft.DiaSymReader.Native` (2,3 MB). CLI chuyển md → PDF/DOCX trên Windows: đầu ra
      giống bản cũ trừ dấu thời gian. **Trimming: KHÔNG áp** - publish thử (`TrimMode=partial`) ra 124 cảnh báo trim (App 75, Engines 23,
      Platform.Windows 23; thư viện không an toàn trim: ACadSharp, MsgReader, RtfPipe, Svg.Model, YamlDotNet) ⇒ không bảo đảm được
      độ chính xác chuyển đổi, đúng điều kiện bỏ của PLAN. Hướng còn lại (chưa làm, cần đổi đồ thị gói + lock file): bản Windows chỉ
      tham chiếu `Avalonia.Win32` + `Avalonia.Skia` thay `Avalonia.Desktop` (bỏ X11/Native/FreeDesktop/DBus ~5 MB)
- [x] G6: README VI/EN, website (`/dinh-dang/`, `/huong-dan/`), CHANGELOG mục "Chưa phát hành", ghi chú TG1 mục 5 - nhánh
      `docs/tg3-g6-tai-lieu` (03/12): README đã đúng ("hơn 250", hai ngôn ngữ). Website khớp `tsufiles formats` (259) + `tsufiles engines`
      (LibreOffice, FFmpeg, Tesseract, ExifTool): bỏ dòng 3D, ICNS, nhóm markup chỉ Pandoc đọc, sách điện tử calibre, HWPX, Hancom;
      "hơn 260" → "hơn 250", "21 ngôn ngữ khác" → tiếng Anh; bảng engine `/huong-dan/` thêm Tesseract, ExifTool; `/dong-lenh/`,
      `/terms/` bỏ Pandoc. CHANGELOG thêm G5 (dòng update vi/en + mục Anh/Việt). `docs/ENGINES.md` còn Pandoc/calibre ⇒ TG4

Nghiệm thu: build 0 cảnh báo, test Engines/Core/Cli lọc vùng sửa, `dotnet format`, i18n, `doi-ten --kiem`, CI xanh; kết quả chuyển
đổi các bộ mẫu văn phòng không đổi (so sánh trước/sau).

## Phase TG4 - Bỏ định dạng/tính năng ngách ngoài văn phòng (rà sâu 03/12/2026, chủ dự án yêu cầu) - XONG 04/12/2026

Mục tiêu sản phẩm (chủ dự án 03/12): công cụ dùng hằng ngày cho người dùng văn phòng, ưu tiên chuyển đổi PDF/DOC/DOCX/XLS/XLSX.
Rà toàn bộ `FormatRegistry` (~300 định dạng), 23 thư mục engine (72k dòng), cửa sổ công cụ của App. Giữ nguyên nhóm TG1 đã
chốt giữ (ảnh phổ biến, PDF, văn phòng, nén, email, P7M, dữ liệu, phụ đề, metadata, FFmpeg, OCR, CAD/Geo cho địa chính, chia
sẻ điện thoại). Bỏ phần có mã riêng mà không phục vụ văn phòng (mỗi mục: mã, test, fixture, i18n, `docs/ENGINES.md`, preset
di trú bằng schema mới, CLI trả lỗi rõ + giữ khoá JSON):

- [x] Gói game: Minecraft `mcpack/mcaddon/mcworld/mctemplate`, Modrinth `mrpack` (`Archives/GamePacks.cs` + nhánh đóng gói)
- [x] Thêu Tajima `dst` (`Vector/DstEmbroidery.cs`); dao động ký FreeMASTER (`Data/FreeMasterText.cs`); đuôi ANSYS `wbpz`
- [x] Đồng hồ thể thao Garmin `fit` (`Geo/FitFormat.cs`) - Geo giữ GeoJSON/KML/KMZ/GPX/Shapefile cho địa chính
      G4a (3 mục trên, nhánh `feat/tg4a-bo-game-theu-fit`, 03/12): schema 84 (`RemoveNicheG4a`, áp cả khi nhập gói; bước v32/v38/
      v47/v62 không còn thêm lại), 7 định dạng rời registry (259 → 252; hạng Specialist 99 → 92), xoá 4 tệp mã + 9 tệp test,
      8 khoá `error.fit_*`. Test: Core 1298 xanh, Cli 94 xanh, Engines lọc vùng sửa 640 xanh
- [x] Ảnh chuyên ngành có bộ đọc riêng: thiên văn FITS (`Magick/Fits*.cs`, 580 dòng), y khoa DICOM (`Magick/Dicom.cs`), Krita `kra`,
      iPhone `livp`, Photo CD `pcd` (định dạng Magick đọc sẵn không có mã riêng: để nguyên, chỉ rà khi gọn danh sách)
      G4b (nhánh `feat/tg4b-bo-anh-chuyen-nganh`, 03/12): schema 85 (`RemoveNicheG4b`, áp cả khi nhập gói; bước v29/v43/v61/v66 không
      còn thêm lại), 5 định dạng rời registry (252 → 247; General 94 → 93, Specialist 92 → 89, Legacy 49 → 48), xoá `Dicom`, `Fits`,
      `FitsRendering`, `Krita`, `TiffWriter` (chỉ FITS dùng) + đọc gói LIVP trong `LivePhotoSource`; bỏ tuỳ chọn preset `FitsTiff`/
      `FitsDebayer` (tệp preset cũ còn khoá này vẫn nạp được). Trích video Live Photo từ JPG/HEIC + MOV cạnh ảnh giữ nguyên.
      Test: Core 1291 xanh, Cli 94 xanh, Engines lọc vùng sửa 366 xanh (7 đỏ do FFmpeg 8.0.1/ExifTool của WSL, lỗi môi trường)
- [x] Tạo Live Photo/Motion Photo (thử nghiệm, `Media/LivePhotoWriter.cs`, `MotionPhoto.cs`, ~950 dòng) - giữ trích video từ ảnh động
      G4c (nhánh `feat/tg4c-bo-tao-live-photo`, 03/12): schema 86 (`RemoveLivePhotoCreation`, áp cả khi nhập gói; bước v31 không còn
      thêm lại), preset `live-photo-iphone`/`motion-photo-android` rời thư viện + mặt sau donut video; xoá `LivePhotoWriter`, phần ghi
      của `MotionPhoto` (`WriteAsync`, XMP) và `AppleLivePhoto` (`MakerNote`, `TagMovie`), edge/step/route `LivePhoto`,
      `MediaOptions.LivePhoto*`, `LivePhotoKind`, thẻ "Live / Motion Photo" của trình sửa preset + 17 khoá i18n (src -829 dòng,
      tổng -1499). Tệp preset cũ còn khoá `livePhoto` vẫn nạp được (thành một khung hình tĩnh). Test: Core 1294, Cli 94, App lọc
      42 xanh; Engines lọc 206 xanh (5 đỏ FFmpeg 8.0.1 của WSL không giải mã âm thanh - lỗi môi trường như G4b)
- [x] Sách điện tử ngách: KEPUB (Kobo), truyện tranh `cbz/cbr/cb7/cbt/cbc`, `htmlz/txtz`, `azw4` - giữ EPUB/MOBI/AZW3/FB2
      G4d (nhánh `feat/tg4d-bo-sach-ngach`, 04/12): schema 87 (`RemoveNicheEbooks`, áp cả khi nhập gói; bước v11 không còn thêm
      KEPUB), 9 định dạng rời registry (247 → 238; General 93 → 87, Specialist 89 → 87, Legacy 48 → 47), preset `to-kepub`/`to-cbz`
      rời thư viện + mọi donut; xoá `Kepub`, `ComicBook`, `ZippedText`, `MobiReader.PrintReplicaPdf`, `EpubWriter.WriteFixedLayout`,
      `Opf.MetadataOnly`, edge PDF → CBZ. `.kepub.epub` nay nhận là EPUB. Test: Core 1300, Cli 94, App lọc 57, Engines lọc lớp sách 137 xanh
- [x] Nén tiếng Hàn `alz`, `egg` (`Archives/AlzReader.cs`, `EggReader.cs`) - cùng lý do bỏ HWP ở G3a
      G4e (nhánh `feat/tg4e-bo-alz-egg`, 04/12): schema 88 (`RemoveKoreanArchives`, áp cả khi nhập gói; chỉ đuôi donut, không preset
      dựng sẵn nào nhắm tới), 2 định dạng rời registry (238 → 236; General 87 → 85), xoá `AlzReader`, `EggReader`, `Bzip2Decoder` (chỉ
      hai bộ đọc này dùng; `NonClosingStream` chuyển sang `ArchiveFiles.cs`) + bộ dựng ALZ/EGG trong test, 2 mục tiêu fuzz và ca hồi
      quy EGG (src -963 dòng). Test: Core 1303, Cli 94, Engines lọc Archive/Fuzz 80 xanh
- [x] Định dạng còn trong registry mà không còn đường chuyển (markup chỉ Pandoc đọc: rst, tex, org, adoc, typ, mediawiki, dbk,
      ipynb, textile, man, opml; sách calibre: lit, lrf, chm, pdb...) + dọn `docs/ENGINES.md` khỏi Pandoc/calibre/Java (gỡ ở TG1 G1/G3)
      G4f (#219, 04/12): schema 89 (`RemoveUnconvertibleFormats`, áp cả khi nhập gói), 20 định dạng rời
      registry (236 → 216; General 85 → 84, Specialist 87 → 76, Legacy 47 → 39); MOBI/AZW3 thành chỉ-đọc (cạnh P7M từng che lỗi
      này) + preset `to-mobi`/`to-azw3` rời thư viện và mọi donut. Test bất biến mới `RegistryCoverageTests`: mọi định dạng là nguồn
      của một cạnh, mọi định dạng ghi được là đích của một cạnh (trừ phong bì P7M). ENGINES.md: mục Calibre/Pandoc thành "(removed)".
      Test: Core 1307, Cli 94, Engines lọc 144, App lọc 183 xanh
- [x] Đo trước/sau: dòng mã Engines, số định dạng, thời gian test Engines, kích thước gói
      Đo 04/12, mốc `ab2e9167` (trước #214) → `e2b77408` (sau #219):

      | Chỉ số | Trước TG4 | Sau TG4 |
      | --- | --- | --- |
      | Định dạng trong `FormatRegistry` (trừ `folder`) | 259 | 216 |
      | Dòng mã `src/TsuFiles.Engines` (`*.cs`) | 67 853 | 63 586 (-6,3%) |
      | Tệp `*.cs` của Engines | 248 | 232 |
      | Dòng mã `tests/` | 106 322 | 102 989 |
      | Ca test Engines (`[Fact]`/`[Theory]`) | 1 609 | 1 495 |
      | Job CI `build-core` (PR có mã: #212 → #219) | 10 phút 11 giây | 6 phút 33 giây (dao động runner, chỉ tham khảo) |
      | `TsuFiles.Engines.dll` (win-x64 ReadyToRun) | 7 100 KB | 6 720 KB |
      | Thư mục publish win-x64 (App + Cli) / zip | 191 MB / 84 MB | 191 MB / 84 MB |

      Gói không nhỏ đi đáng kể: phần lớn dung lượng là runtime .NET, SkiaSharp, Magick.Native, PDFium (đã gọn ở TG3). Lợi ích
      chính là bề mặt tấn công nhỏ hơn (bỏ 9 bộ đọc tệp không tin cậy tự viết: DICOM, FITS, KRA, DST, FIT, ALZ, EGG, bzip2,
      LIVP) và danh sách định dạng chỉ còn những gì chuyển được (`RegistryCoverageTests` giữ bất biến này).

Nghiệm thu: như TG3; `FormatRegistry` không còn định dạng không có đường chuyển; ghi chú phát hành liệt kê định dạng đã bỏ.

## Phase TG5 - Tăng cường chuyển đổi văn phòng PDF/DOC/DOCX/XLS/XLSX (đề xuất 03/12/2026)

Rà 03/12: DOCX/XLSX/XLS/ODS/PPTX → PDF và mọi thứ → DOCX đã dựng sẵn; **DOC, PPT, RTF (định dạng cũ rất phổ biến ở công sở VN)
vẫn cần Microsoft Office đã cài (`Office/MicrosoftOfficeConverter.cs`, COM) hoặc LibreOffice tải thêm ~350 MB**; tiếng Việt qua rhwp chỉ được bù khoảng chữ (rhwp không có bảng độ rộng ngoài Latin-1).

- [x] (13/12) Đo độ chính xác tiếng Việt DOCX/XLSX → PDF trên bộ mẫu văn phòng (`tools/do-chat-luong/sosanh.py`, so với Word/Excel)
      Kết quả (bộ thật 9 DOCX + 11 XLSX đã được phép dùng trên máy, chuẩn = Word/Excel qua đường Office của CLI; đường dựng sẵn rhwp 0.8.7 chạy
      trên Linux với phông Times New Roman/Arial/Calibri... của Windows): F1 nét mực trung bình 0,321 (lệch 1 px ở 60 dpi), cùng số trang
      9/20, chữ thu hồi 0,756, chính xác 0,839. Nguyên nhân, xem bằng mắt: (1) chữ có dấu ngoài Latin-1 bị giãn ("Nghị  định"), dòng
      ngắt sớm, tiêu đề hai cột xuống dòng, tài liệu dài thêm trang; (2) **lớp chữ PDF mất dấu cách sau chữ ngoài Latin-1**
      ("Căn cứLuật", "CHỦNGHĨA", "SởTài") nên tìm kiếm/chép chữ trong PDF hỏng; (3) lề trên và khoảng dòng lớn hơn Word. Không có
      phông Windows (DejaVu thay thế): F1 0,322, tức F1 chủ yếu do khoảng chữ, không do phông. rhwp v0.9.2 (06/12) thử cùng tài liệu:
      chữ thu hồi giảm còn 0,715 và sinh ký tự rác (`c\x1bng`), nên giữ 0.8.7. Excel/Word lỗi 2/22 tệp (một bảng tính lỗi ở cả hai đường).
- [x] (13/12 tối) **Rà lại số đo trên** - số đo trên chạy SAI điều kiện: bản Linux dùng `SkiaSharp.NativeAssets.Linux.NoDependencies`
      (không fontconfig, chỉ quét `/usr/share/fonts`) nên `RhwpFonts.Find` không thấy phông Windows dù `FONTCONFIG_FILE` trỏ tới
      (rhwp thì thấy) ⇒ `RhwpInput` KHÔNG bù khoảng chữ, khác Windows (DirectWrite thấy phông). Đo lại có bù (test tạm nạp sẵn cache
      `RhwpFonts` từ tệp phông `C:\Windows\Fonts`): tài liệu Times thường ⇒ lớp chữ ĐÚNG hoàn toàn khi đọc bằng pdfium (nhân PDF của Edge)
      và PdfPig ("Căn cứ Luật", "CHỦ NGHĨA", "Sở Tài"). **pymupdf/MuPDF không dùng được để chấm lớp chữ**: bbox đúng nhưng không chèn dấu
      cách (rhwp không vẽ ký tự cách, mỗi chữ một khối `BT`) - chấm chữ bằng pdfium. Còn 2 nguyên nhân THẬT trong sản phẩm (2 mục dưới).
      11 tệp đo lại được (chủ yếu XLSX): F1 0,351, gần như không đổi; lượt DOCX dừng giữa chừng (tiến trình con MSBuild thoát) - đo lại sau khi sửa.
- [x] (13/12) **Bề rộng theo kiểu chữ**: `RhwpInput.LetterSpacing` lấy bề rộng từ `RhwpFonts.Find(face)` = kiểu THƯỜNG, chữ đậm/nghiêng (charPr
      `bold`/`italic`) rộng hơn ⇒ "ĐẢNG BỘTỈ NH", "lần thứtưBan" (pdfium). Đã sửa: `InstalledFont.StyledAdvance`/`Width` đo ở mặt Bold/Italic
      của họ phông (`SKFontManager.MatchFamily(họ, kiểu)`), dùng cho cả chữ và dấu câu; test giả + test phông thật (DejaVu Serif/Times).
      Thử thật rhwp 0.8.7 (DejaVu Serif đậm, pdfium): khoảng hở nhỏ nhất giữa hai chữ −0,38 pt ("ĐẢ"), −0,29 ("ĨA") ⇒ hết đè (≥ 0,15 pt
      với chữ ngoài Latin-1), cả backend `direct` lẫn `svg` (#304). `rhwp.exe` Windows cũng vẽ chữ đậm bằng mặt Bold (TimesNewRomanPS-BoldMT);
      riêng rhwp Linux với `--font-path` vẽ đậm bằng mặt thường - chỉ ảnh hưởng máy đo
- [x] (13/12) **Bảng tính (backend `direct`)**: rhwp vẽ ô tiếng Việt bằng Malgun Gothic Bold (không phải phông của ô; tệp "DS điều chỉnh lớp học")
      nên khoảng chữ bù theo phông ô bị lệch ⇒ "CHỦNGHĨA", "Tựdo", "số9381". **Nguyên nhân thật**: `CellStyle` không mang tên phông
      (XLSX/ODS bỏ `<name>`/`style:font-name`) ⇒ HWPX của bảng tính ghi 맑은 고딕 mẫu ở mọi slot ⇒ Windows: `RhwpFonts` đổi sang Segoe UI
      (không chân) thay vì Times New Roman của ô; Linux: Skia không thấy phông, rhwp rơi về Malgun Gothic Bold (số đo "mất dấu cách" là
      giả tạo của máy đo). Đã sửa: `CellStyle.FontName` (đọc XLSX + ODS, ghi lại khi XLSX ↔ ODS), `SheetDocument` đưa phông ô vào mọi slot,
      ô có chữ Hàn/Hán/kana trong phông Latin giữ 맑은 고딕 ở slot Đông Á. Thử thật `rhwp.exe` Windows (`direct`): nhúng
      TimesNewRomanPS-BoldMT/PSMT như Excel, lớp chữ đúng hoàn toàn, bằng mắt khớp bản Excel hơn hẳn (F1 nét mực 0,200 → 0,188: F1 ở 60 dpi
      do lệch vị trí bảng/khoảng dòng chi phối, không đo được phông). XLS (ExcelDataReader) chưa có tên phông
- [x] (13/12) Bảng tính: chữ nghiêng của ô - đúng là rich text: ô "DANH SÁCH … (Kèm theo Công văn…)" gồm đoạn theo phông ô (đậm) + đoạn
      `<rPr><i/><sz 14/>` (nghiêng, KHÔNG đậm: `<rPr>` là cả phông). `XlsxReader` trước gộp chữ, bỏ định dạng đoạn ⇒ cả ô đậm. Đã sửa:
      `SheetCell.Runs` (`CellRun`, chỉ có khi một đoạn có `<rPr>`), `SheetDocument` vẽ từng đoạn (cỡ/phông/màu thiếu lấy của ô). XLS: đọc
      bản ghi BIFF `FONT` (0x0031, BIFF8 + BIFF5) trong `XlsLayout` ⇒ tên phông/cỡ/đậm/nghiêng/gạch chân/gạch ngang theo
      `CellStyle.FontIndex` (ExcelDataReader đã tự bỏ chỉ số 4); màu phông XLS (bảng màu chỉ số) chưa đọc. Test `SheetFontTests`
- [x] (14/12) Bảng tính: **khoảng dòng** - đoạn trong ô theo mặc định 160% của 한글, Excel chỉ cao bằng dòng tự nhiên của phông (Times
      115%, Calibri 122%) ⇒ ô xuống dòng cao thêm ~1/3, hàng không đặt chiều cao phình theo. Đã sửa: `SheetDocument` đặt khoảng dòng
      theo `FontLineHeights` (bảng tách ra từ `DocxReader`, phông lạ 130%). **ODS rich text**: `text:span` có kiểu (`style:family="text"`,
      lồng nhau, kế thừa cha) ⇒ `SheetCell.Runs`, đoạn chỉ ghi phần đổi (nghiêng giữ đậm của ô). **Màu phông XLS**: chỉ số màu của bản
      ghi `FONT` + bảng `PALETTE` (0x0092), không có thì bảng 56 màu mặc định; 0x7FFF/0x40 = tự động. Test `SheetFontTests`
- [x] (14/12) **Chấm lại lớp chữ PDF** bằng `rhwp.exe` Windows (HWPX dựng trên WSL với bộ tra phông giả lập `C:\Windows\Fonts`, chữ trích bằng
      pdfium, so từng từ với bản Word/Excel; máy đo `tsft\tg5\DoTg5Tam.cs.txt` + `phu.py`, kết quả `tsft\tg5\do14-ketqua.log`, không commit).
      **DOCX: 11/11 tệp có lớp chữ đạt thu hồi >= 0,99** (phần lệch còn lại là gạch nối "NĐ-CP"/"NĐCP" và chấm dẫn "……kính"; 1 tệp là ảnh scan,
      không có lớp chữ ở cả bản Word). Lỗi thật tìm được và đã sửa: hộp văn bản `wrap="none"` (PDF chuyển sang Word, mỗi dòng một hộp vừa khít)
      - `DocxReader` bỏ qua thuộc tính này, rhwp đo chữ Việt rộng hơn Word nên ngắt từ cuối xuống dòng vẽ ĐÈ lên hộp dưới ("trực, treo" trên
      "Quốc kỳ"); `lineWrap="KEEP"` rhwp không theo ⇒ hộp không viền/không nền nới thêm 25% về phía chữ mọc ra (theo căn lề). Tệp
      ".signed": 0,964 → 1,000. **XLSX (8 tệp có bản chuẩn) còn 3 nguyên nhân** - mục dưới
- [x] (14/12) Bảng tính: **pdfium đoán nhầm hướng chữ** - trang bảng rộng, chữ thưa (độ phủ ngang 0,64 < dọc 0,66, `phu.py`) bị
      `FindTextlineFlowOrientation` coi là chữ dọc ⇒ mỗi chữ cái một dòng khi tìm/chép trong Edge ("BaoCaoThongKeDonVi" thu hồi 0,087; "đối khớp"
      0,997 trang 1 nhưng các trang sau hỏng; "ĐỀ NGHỊ…" 0,817). Vị trí glyph đúng bề rộng phông (đã kiểm). Đã sửa: `PdfTextFlow` thêm vào mỗi trang
      PDF bảng tính một ký tự ẩn (chế độ vẽ 3, Helvetica `_` kéo ngang, ToUnicode = dấu cách) ở chân trang ⇒ độ phủ ngang 1,00, pdfium đọc
      ngang; tìm/chép không thêm chữ. Mô phỏng thuật toán pdfium trên từng trang: 3 trang hỏng (BaoCao tr.1, "đối khớp" tr.5, "ĐỀ NGHỊ" tr.2) đều
      thành ngang. Đo lại 7 tệp XLSX (TB 0,955): "ĐỀ NGHỊ" 0,817 → 0,989; "đối khớp" → 1,000; "BaoCao" 0,087 → 0,644 (chữ đọc đúng
      hết - phần thiếu là tiêu đề Excel lặp trên 3 trang dọc, ta in 1 trang ngang: thuộc mục số trang dưới). Test `PdfTextFlowTests`
- [x] (14/12) Bảng tính: **đầu/chân trang Excel** (`headerFooter`: `&L/&C/&R`, `&P`, `&N`, `&D`, `&T`, `&A`, `&B/&I/&U`, cỡ, màu; trang đầu
      khác; số trang bắt đầu) - XLSX + XLS đọc vào `Worksheet`, `SheetHeaderFooter` dựng một đoạn canh lề (một phần) hoặc bảng 3 ô không viền
      (rhwp đặt sai chữ sau tab phải/giữa khi có chữ ngoài Latin-1: "Xã Núi Cấm" vẽ "ấm" trước). `&F/&Z` (tên/thư mục tệp) bỏ: bộ chuyển có
      thể chỉ thấy bản sao trong thư mục làm việc. Không có phần giữa ⇒ 2 ô chia theo độ dài chữ. "Báo cáo An Lợi" 0,904 → 1,000. Test
      `SheetHeaderFooterTests`. ODS chưa đọc
- [x] (14/12) Bảng tính: **vùng in + Page Setup** - `Worksheet.PrintRange()` bỏ ô trống chỉ có nền trắng và không nới theo ô gộp vượt qua bảng
      (tiêu đề gộp A2:W2 trên bảng A:E - Excel in A:E); `orientation="landscape"` và `scale` < 100 (không `fitToPage`, kẹp >= 50%) của XLSX được
      giữ. "An Lợi" nay khổ ngang 85% A:E như Excel, nhưng 1 trang (Excel 2) vì lề ta 8 mm, Excel `pageMargins` 0,75 in ⇒ thu hồi 1,000 → 0,804
      CHỈ do bản chuẩn lặp đầu trang + tiêu đề in ở trang 2. Test `SheetPrintSetupTests`
- [x] (14/12, chủ dự án ủy quyền agent chọn) Bảng tính: **lưới in + lề theo tệp** - trước: ta vẽ lưới xám cho mọi ô không viền và lề 8 mm mọi
      phía. Chọn trung thành với Excel/Calc: lưới chỉ khi Page Setup in lưới (XLSX `printOptions gridLines`, XLS `PRINTGRIDLINES`, ODS
      `style:print` có `grid`); lề theo `pageMargins` / LEFT..BOTTOMMARGIN + SETUP / page-layout ODS (lề trái + phải tối đa 2/3 khổ giấy, mỗi lề
      kẹp 0-3 in). CSV/TSV không có thiết lập in ⇒ giữ lưới xám nhạt + lề 8 mm cho dễ đọc. XLS + ODS nay cũng đọc khổ ngang, tỉ lệ, số trang
      đầu. Test `SheetPrintSetupTests` (19)
- [ ] ⏸ (chờ mẫu: bộ đo mất cùng ổ SSD 22/12/2026) Bảng tính: chênh lệch còn lại với Excel - ghi chú cũ "Excel 15 trang, ta 96" bị ĐẢO: dòng log là `chuẩn/ta`, Excel in **96** trang,
      ta 15. Phần thu hồi còn thiếu chủ yếu do bản chuẩn: Excel in 100% khổ dọc nên cắt cột qua nhiều trang và cắt đôi chữ ở biên ("Núi Cấ" |
      "m", "ĐẾN 0" | "1/10/2026"), lặp tiêu đề in trên mỗi trang; ta co vừa bề ngang nên chữ trọn (chủ ý của `SheetDocument`). Máy đo gọi
      `rhwp.exe` từ WSL đôi khi thoát 1 (chạy tay cùng HWPX thì được) ⇒ đo từng tệp, thử lại 3 lần. Chữ tràn sang ô trống bên cạnh: chưa gặp
      trên bộ mẫu (tiêu đề đều là ô gộp) - cần tệp thử
- [x] (14/12) Bảng tính: **đầu/chân trang ODS** - `OdsReader` đọc `style:header`/`style:footer` của kiểu trang (vùng trái/giữa/phải, trường
      số trang, tổng trang, tên trang tính, ngày, giờ; đậm/nghiêng/gạch chân/cỡ/màu của `text:span`; `header-first`/`footer-first` ODF 1.3,
      `display="false"` = giống trang khác) thành mã đầu trang kiểu Excel cho `SheetHeaderFooter`; cỡ mặc định 10 pt như Calc. Tệp Calc mới
      in tên trang tính + "Trang N" như Calc. Trường tên tệp bỏ (như `&F`). Test `SheetHeaderFooterTests` (3 ca ODS)
- [x] (14/12, [ADR-0013](adr/0013-dau-phan-cach-so-tieng-viet-tren-trang-in.md)) Bảng tính: **dấu phân cách số** - Excel trên máy vi-VN in
      `2.370` / `3,0`, `NumberFormatter` in `2,370` / `3.0` ("Báo cáo An Lợi" 0,891). Đã sửa: `SheetDocument.Shown` in số theo dấu tiếng Việt
      (cố định, không đọc vùng Windows) khi dựng tài liệu; chữ ô trong bộ đọc + CSV giữ dấu bất biến; chữ tệp mang theo (ODS, trường CSV) giữ
      nguyên. Test `SheetNumberTests` (#313)
- [ ] ⏸ (chờ mẫu: bộ đo mất cùng ổ SSD 22/12/2026) **Độ rộng chữ tiếng Việt cho rhwp**: đưa bảng độ rộng phông thật (đọc từ tệp phông máy) vào HWPX hoặc bù khoảng chữ theo phông,
      mục tiêu cùng số trang >= 18/20 và F1 > 0,6 trên bộ đo trên
- [x] (15/12) **Văn bản hành chính DOCX qua rhwp - bố cục** (đo lại bộ 12 DOCX bằng `rhwp.exe` Windows, F1 nét mực chấm bằng pdfium):
      bù khoảng chữ có sẵn đã đủ cho chữ Việt dựng sẵn (lớp chữ >= 0,995), F1 thấp do LỆCH DỌC/NGẮT DÒNG. Đã sửa: (a) `secPr` vào đoạn neo
      của bảng đầu tiên (đoạn rỗng riêng đẩy trang 1 xuống một dòng); (b) bảng DOCX `Tight` (bỏ 5 mm + dòng trống dưới bảng); (c) phông
      ghi kèm kiểu ("Times New Roman Bold") → họ phông + đậm/nghiêng (`RhwpInput.ApplyStyledFaces`); (d) `atLeast` không thấp hơn dòng tự
      nhiên của phông (14 pt Times: 16,1 pt); (e) khoảng giữa hai đoạn lấy số lớn hơn như Word, trừ khi tệp bật
      `doNotUseHTMLParagraphAutoSpacing`; (f) đoạn căn đều: lề phải trả lại một dấu cách (rhwp tính dấu cách cuối dòng vào bề rộng;
      `RhwpInput.Justify`). Thử nén dấu cách (`condense` 10-25%): ra thiếu 1 trang ở công văn ⇒ bỏ. Kết quả 12 DOCX: F1 0,510 → **0,588**,
      cùng số trang 7/12 → **9/12**. Còn: (1) vùng đầu trang ẩn ở trang 1 (`titlePg`, số trang từ trang 2 - Nghị định 30) vẫn chiếm chỗ
      ~0,3 inch ở trang 1 (HWPX chỉ một vùng đầu trang cho cả section); (2) chữ NGHIÊNG ngắt dòng sớm hơn Word ("DU THAO" 2/3 trang) -
      giả thuyết: rhwp dàn chữ nghiêng theo bề rộng chữ thường; (3) dòng chấm "……" ngắn hơn Word; số trang đầu trang "Ke hoach" lệch trái,
      sai phông. Bảng tính: "Báo cáo thống kê đối khớp" 3/6 trang, thu hồi 0,915 trên cả `main` (khác lượt 14/12) - cần xem riêng
- [x] (17/12) **Dấu "…" và dấu câu chung qua rhwp**: trong DOCX tiếng Việt, rhwp vẽ dấu nháy cong, gạch ngang dài, `• …` bằng phông ô HANGUL (Calibri,
      Segoe UI) còn Word dùng phông Latin, và dàn "…" của Times New Roman (đứng, đậm) + Arial ở 0,5 em thay vì 1 em ⇒ dòng chấm ngắn 30-50 %.
      `RhwpInput.UseLatinPunctuation` (chỉ văn bản không CJK, đoạn do TsuFiles dựng). Đo 12 DOCX: F1 trung bình nhích ~0,002 ("3.TO TRINH" 0,573 → 0,590),
      số trang không đổi 9/12; trang 2 "DU THAO" khớp dòng với Word. Giả thuyết "chữ nghiêng dàn theo bề rộng chữ thường" (15/12) đo ra SAI. CÒN:
      đoạn nghiêng trang 1 "DU THAO" vẫn dài hơn Word một dòng và thừa trang 3 trống. Đo tiếp 17/12, KHÔNG nhận: nén dấu cách toàn cục
      (`condense` 15/20 kèm trả lề một dấu cách, 20/25 không trả lề) đưa "DU THAO" về 2 trang (F1 0,339 → 0,56-0,58) và nâng F1 12 DOCX
      0,590 → 0,592-0,607, nhưng cả bốn mức làm hai công văn "1. CV ... (1)", "(2)" từ 8 còn 7 trang. Đừng thử lại nén toàn cục.
- [x] (13/12, [ADR-0012](adr/0012-bo-doc-doc-rtf-dung-san.md) **đề xuất**: DocSharp.Binary.Doc + DocSharp.Docx RtfToDocx, MIT, C# thuần,
      không gọi mạng ở hai gói này) Nghiên cứu bộ đọc DOC/RTF dựng sẵn (.NET, giấy phép MIT/BSD, an toàn bộ nhớ, fuzz) để DOC/RTF → DOCX/PDF không cần
      LibreOffice - ADR trước khi chọn thư viện
- [ ] 👤 ADR-0012 mục 5: cho phép chạy nguyên mẫu trên bộ mẫu thật (bộ kiểm tra quyền tự động của phiên agent chặn 13/12) + duyệt thêm phụ thuộc
- [x] (17/12) PDF → DOCX: đo 5 PDF văn bản hành chính có lớp chữ (công văn, thông báo, tờ trình; bộ thật trên máy, không commit) bằng CLI mới
      publish từ `main` (4d3241fb+): PDF → DOCX → PDF qua Word (đường Office của CLI), chấm bằng pymupdf. **Chữ: thu hồi 0,991-1,000** (bảng
      nhận ra 1-4 bảng/tệp, bố cục tiêu đề hai cột giữ). **Bố cục: F1 nét mực 0,17-0,46, số trang +1 ở 3/5 tệp** (2→3, 7→8, 2→3). Nguyên nhân
      đo được trên "23-11 Thong bao" (F1 0,170): khoảng dòng ĐÚNG (18,5 pt cả hai), lề ĐÚNG, nhưng (1) dòng đầu lệch +2,5 pt và tích luỹ +6-8 pt
      sau khối tiêu đề (khoảng `before` quanh đoạn); (2) Word ngắt dòng sớm/muộn khác bản gốc ("…nhân dân" / "xã Núi Cấm…") vì bản gốc căn đều
      còn ta ra chữ tự nhiên; (3) số "13174" là chữ đóng dấu riêng (trường biểu mẫu) trong PDF ký, sang DOCX thành chỉ số nâng cao cạnh "Số:" và
      "Số:          /TB-VP" dùng dấu cách để căn. Việc kế: xem `PdfDocumentReader.Layout.cs` (tính `before`) và căn đều đoạn
- [x] (17/12) PDF → DOCX **căn đều đoạn**: nguyên nhân thật - `ContainerRight` = mép phải xa nhất trang (dòng ngày, khối ký) nên mép chữ căn đều
      cách 13 pt ⇒ MỌI đoạn thân bài ra căn trái ("Thong bao truc le": 0 đoạn căn đều, nay 7). `MarkJustifyEdge`: mép phải mà >= 3 dòng không-cuối
      (>= 40 %) cùng kết thúc (0,5 pt) của trang. Test `Paragraphs_ending_together_are_justified...`. Chưa đo lại số trang/F1 bằng Word
- [x] (17/12, Windows + Word) PDF → DOCX **đo lại 5 PDF hành chính** (CLI publish từ nhánh, PDF → DOCX → PDF qua Word, chấm pymupdf 60 dpi): số trang
      +1 ở 3/5 tệp → **+1 ở 1/5** ("Thông báo trực lễ" 2→3 thành 2→2; "CV_Y kiến" 7→8 thành 7→7, F1 0,309 → 0,468). Hai nguyên nhân thật:
      (1) khoảng dòng - thân bài 14,5 pt, PDF giãn ~16,1 pt, dòng tự nhiên của Word 1,15 × cỡ = 16,7 pt, "atLeast" không xuống dưới được nên mỗi
      dòng dôi ~0,6 pt, cộng dồn ~25 pt/trang ⇒ `FixedPitch`: đoạn nhiều dòng có pitch < 1,15 × cỡ dùng khoảng dòng CỐ ĐỊNH (không khi có chữ lớn
      hơn); (2) khối "Nơi nhận / chữ ký": hai băng (tiêu đề "Nơi nhận:" + chức danh, tên ký ở dưới) không gộp vì danh sách nằm giữa ⇒ hai bảng,
      dòng trống giữa, và "Lưu: VT." chạy lên TRƯỚC "Các trường học…" (sai thứ tự đọc) ⇒ `Absorb` gộp hai băng thành một bảng, danh sách vào cột
      trái. CÒN: "(kèm TTr1604)" 3→4 trang vì Word đặt chữ rộng hơn PDF ở bảng tiêu đề (quốc hiệu ngắt "NAM" xuống dòng; cột cuối không có chỗ nới)
      và lề trái của bảng chữ ký (79,7) lệch lề thân bài (85,1). Thử loại bảng khỏi phép tính lề: tệ hơn (CV_Y 7→8), bỏ. Chưa có test tự động cho
      `Absorb` (PDF tổng hợp không tái hiện được cấu trúc băng thật)
- [x] (17/12 tối, Windows + Word) PDF → DOCX **"kèm TTr1604" 3→4 trang** - nguyên nhân KHÔNG phải quốc hiệu bị co chữ: (1) dòng 2 của hai
      tiêu đề ("XÃ NÚI CẤM" + "Độc lập - Tự do") cùng đường chân, tâm chung trùng tâm trang ⇒ `CentredLine` coi là một dòng căn giữa có chỗ trống,
      băng bị loại, cả khối tiêu đề vỡ thành đoạn rời ("NAM" xuống dòng, "Số:" và "/QĐ-UBND" tách) ⇒ `StacksUnder`: dòng có từng phần căn dưới
      cột của băng ngay trên (khe khớp sau `Reduced`) vẫn là băng; (2) lề trang là lề NHỎ NHẤT mọi trang (trang 3 có danh sách nhận nhô ra
      70,3) nhưng thụt lề đo từ mép chữ của chính trang ⇒ trang 1-2 lệch trái 14,8 pt, dòng dài hơn PDF, ngắt khác ⇒ `ShiftRight` thụt cả trang
      về đúng chỗ (<= 36 pt); (3) `SpaceBefore` không trừ phần khoảng dòng riêng của đoạn ngay dưới bảng/ảnh. Kết quả (Word, 5 PDF): cùng số
      trang **5/5** (trước 4/5); F1 0,150 → 0,279, 0,468 → 0,465, 0,475 → 0,602, 0,466 → 0,766, 0,176 → 0,260 (CV_Y giảm 0,003 - trong mức
      dao động giữa các lượt Word). Test `The_second_line_of_two_headings...`, `A_page_starting_right_of_the_shared_margin...` (đỏ khi bỏ sửa)
- [x] (17/12 đêm, Windows + Word) PDF → DOCX **CV_Y lệch dọc + test `Absorb`**: (1) "Kính gửi: …" (22,5 pt trên "Căn cứ Luật…", thân bài ~16 pt)
      bị gộp chung đoạn vì đoạn MỘT dòng chưa có khoảng dòng riêng để so ⇒ so với khoảng dòng chủ đạo của trang (> 1,3 lần, chỉ khi khoảng đó
      hợp cỡ chữ); (2) `KeepJustifiedWidth`: lề phải là lề nhỏ nhất mọi trang ⇒ đoạn căn đều thụt phải về mép của chính trang; (3) test tự động cho
      `Absorb`. Cả ba test đỏ khi bỏ phần mã tương ứng. F1 trước → sau: TTr1604 0,279 → 0,330; CV_Y 0,465 → **0,444**; công văn ANM 0,602 → 0,610;
      tờ trình 0,766 → 0,765; thông báo VHVN 0,260 → 0,272; số trang 5/5. CV_Y giảm điểm dù cấu trúc đúng hơn: "Kính gửi" lệch +10 → +5 pt,
      nhưng cuối trang 1 từ +0,5 thành -5 pt (trước đó hai sai lệch bù nhau)
- [ ] ⏸ (chờ mẫu: bộ đo mất cùng ổ SSD 22/12/2026) PDF → DOCX: CV_Y còn lệch +5 pt ở "Kính gửi" và -5 pt cuối trang 1 (PDF in co ~0,986: chữ 14,3 pt thành 14,5; "nhân dân" lọt thêm một chữ)
- [x] (17/12 đêm) **PDF → XLSX đo trên 3 PDF bảng thật có lớp chữ** (so từng ô với bảng PyMuPDF đọc từ bản gốc, số so theo giá trị): sao kê 2 trang ghép
      thành MỘT bảng 27 × 10 (19 + 8 hàng), 225/225 ô khớp; danh sách đơn vị 58/58; báo cáo ngày 25 × 25, 310 ô, không ô nào sai (10 ô gộp đúng).
      Không số dài > 15 chữ số hay số 0 ở đầu nào bị đổi thành số. Không phải sửa mã. Giới hạn: chỉ một mẫu nhiều trang, 2 trang, không lặp tiêu đề
- [x] (12/12) `docs/ENGINES.md` còn ghi "Microsoft Office ... never used" - lệch với `MicrosoftOfficeConverter` (#133): sửa cùng G6
- [x] (13/12: thư viện mới xếp PDF, Văn phòng, Bảng tính, Bản trình bày lên đầu danh sách vòng tròn và trang Thanh công cụ; thư viện đã có giữ thứ tự; test chứng minh không phần mở rộng nào đổi vòng tròn) Hồ sơ trên trang chủ App: nhóm "Văn phòng" (PDF ↔ Word/Excel, gộp/tách/nén PDF, in bảng tính) lên đầu

Nghiệm thu: số đo trước/sau trong PLAN; ADR cho thư viện mới; THREAT_MODEL cập nhật nếu thêm bộ đọc tệp không tin cậy.

## Phase TG6 - PDF scan/PDF sang Word: chữ sửa được, không text box (14/12/2026, chủ dự án ủy quyền toàn diện) - XONG 15/12 (#330; còn mục ⏸ chờ mẫu)

Chủ dự án báo (ảnh Word 14/12, `2324_UBND-VP`): sau khi chuyển sang Word, chữ màu trắng và bị chia vào các ô shape. Nguyên nhân đo được:
(1) PDF scan đã OCR đi bố cục Exact: 170 text box trên ảnh scan cả trang, chữ màu tự động ⇒ Word giao diện tối vẽ chữ TRẮNG trên ảnh trắng;
(2) Tesseract ghi mỗi dòng theo góc nghiêng của bản scan (0,34°), PdfPig gọi mọi góc ≠ 0 là "Other" ⇒ bộ đọc BỎ 1167/1562 ký tự trang 1
(cả đoạn "Căn cứ…" và bảng) - phần đó còn là điểm ảnh scan, không sửa được.

- [x] (14/12) Chữ nghiêng <= 3° đọc như chữ ngang (`Level`, cả đường chữ cần định hình); chữ xoay thật (20°) vẫn để ngoài
- [x] (14/12) PDF đã OCR sang tài liệu (DOCX/ODT/RTF/DOC, mọi `WordLayout`) luôn ra bố cục liền mạch sửa được (`PdfDocumentReader.ScanLayout`):
      đường kẻ bảng dò từ điểm ảnh scan (`ScanRules`, nối qua hàng điểm ảnh khi scan nghiêng) đưa vào bộ dựng bảng sẵn có ⇒ bảng Word
      thật; "|" Tesseract đọc từ đường kẻ bị bỏ; chữ OCR được xếp ô theo tâm (hộp chữ theo đường chân dòng của Tesseract); bảng một hàng
      đủ viền >= 3 cột (phần nối của bảng trang trước) nhận ở trang scan; cỡ/đậm/nghiêng từ nét mực, Times New Roman, chữ đen để màu tự
      động; con dấu/chữ ký màu cắt thành ảnh nền trong suốt (chữ màu trong dấu đi theo ảnh); vết OCR 1-2 ký tự không có mực bị bỏ; mặt sau
      trắng của tờ scan bị bỏ. Đo 5 văn bản scan thật (2324_UBND-VP, 13nd, 154-cp, 59-cp, BC rà soát): đủ chữ, bảng dựng lại, mở bằng Word
      không còn text box. Test `PdfScanLayoutTests`
- [x] (15/12) **Bố cục mặc định PDF thường (không scan) sang Word = liền mạch** (schema 90 chuyển preset cũ; Exact còn là tuỳ chọn
      "Giữ nguyên trang để in"; CLI `--word-layout` mặc định `flowing`). Đo 15 PDF có lớp chữ của bộ mẫu thật (bỏ 5 PDF scan: đường OCR
      đã liền mạch), CLI Windows → Word 16 xuất PDF → chấm: số trang khớp 6/14 → **13/14** (còn tờ rơi `TỜ RƠI` 2 → 4 trang: ấn phẩm thiết
      kế, nên dùng Exact), chữ F1 0,992-1,000 (Exact 0,905-1,000). Bù phần thiếu: đường kẻ ngắn dưới quốc hiệu/tên cơ quan/tiêu đề → đoạn
      viền dưới đúng bề rộng (`LoneRules`); đường kẻ trùng mép từ → gạch chân; giãn ký tự âm của văn bản gốc (`Condensed`); hàng bảng cao
      đúng PDF (Word cộng lề ô + viền vào `trHeight`; lề dọc ô theo hàng chật nhất); ô trống cỡ chữ của bảng; dòng căn giữa chừa chỗ số/ngày
      giữ một dòng; hai dòng quốc hiệu căn giữa trong ô; đoạn "- …" kết thúc khi dòng sau bắt đầu ở vị trí dấu "-"; tên phông
      "Times New Roman Bold,Bold" → "Times New Roman"; DOCX ghi viền đoạn (`w:pBdr`). Test `PdfFlowingFitTests`, `FlowingWordLayoutTests`
- [ ] ⏸ (chờ mẫu, không chặn nghiệm thu) Liền mạch: khung/hình vẽ trang trí (hộp màu, khung chữ không phải bảng) chưa giữ - chỉ ảnh hưởng ấn phẩm thiết kế (tờ rơi); làm khi
      có mẫu văn bản hành chính cần
- [x] (15/12) Chất lượng OCR trong ô bảng: trang scan có bảng kẻ ⇒ Tesseract đọc trang đã xoá bảng + từng ô riêng (`--psm 6`, một lượt
      chạy cho mọi ô) rồi ghép lớp chữ đúng chỗ (`TableCellPictures`, lưới ô từ `ScanCells` = cùng bộ dò bảng của bộ đọc); viền ô dò theo đường
      kẻ nghiêng thật, phần nhô của đường kẻ bị xoá; Tesseract lỗi ⇒ đọc cả trang như cũ. Bộ đọc: cỡ chữ OCR trong ô đồng đều, dòng sau bắt đầu
      chữ thường và dòng trước không kết câu ⇒ cùng đoạn. `2324_UBND-VP`: "Kếtnối với Hệ thống / giámsá," → "Kết nối với Hệ thống giám sát,
      đo lường..." liền đoạn; còn sai dấu lẻ của Tesseract ("tính An Giang") và dính chữ ngoài bảng ("côngnghệ"). Test `ScanTableOcrTests`
      (gồm Tesseract thật khi có)
- [x] (15/12) Đường kẻ ngắn dưới quốc hiệu/tên cơ quan ở trang scan → viền dưới đoạn (đã có từ #323 qua `LoneRules`). Sửa lỗi #323 chưa phát
      hành: chân chữ scan dính nhau bị nhận là đường kẻ ⇒ viền dưới giả dưới hàng trăm đoạn (`ScanRules.IsPrint`: mực cao hơn nét kẻ trên
      > 15% chiều dài = dòng chữ). Số viền dưới đoạn trên 5 văn bản scan: 13nd 137 → 6, 154-cp 40 → 1, 59-cp 35 → 5, 2324 3 → 1, BC 2 → 2
      (còn lại đều là kẻ thật dưới quốc hiệu/tên cơ quan/trích yếu)
- [x] (18/12, chủ dự án yêu cầu: 59-cp.signed.pdf sang DOCX không lỗi chữ) **Sửa dấu chữ OCR từ chính tài liệu** (`Ocr/RecognizedAccents`,
      `PdfDocumentReader.Accents`): scan 150 dpi làm chữ IN HOA đậm mất dấu ("TÔ CHỨC", "PHÓ", "CU"); dạng cùng khung chữ mà thân văn bản
      dùng là ứng viên, chọn theo cặp từ trước/sau (gấp >= 4 lần, >= 2 cặp). Tesseract không cứu được: ảnh gốc 150 dpi tốt nhất, phóng
      Lanczos/450 dpi, Otsu, `--psm 4/6`, mô hình `script/Vietnamese` đều không hơn. 59-cp trang 2: từ sai 8,5% → 1,9%, ký tự 2,2% → 0,7%;
      cả 29 trang 131 từ được sửa, phông Times New Roman, Word dựng lại 29/29 trang.
- [x] (18/12) 59-cp: **chữ đậm theo nét của chính trang** (`ScanText.BoldFrom`): ngưỡng cố định 0,132 em bỏ sót tiêu đề của scan nét mảnh
      (59-cp: thân bài 0,083-0,105 em, tiêu đề 0,115-0,165). Nay đậm khi nét >= 0,132 HOẶC >= 1,2 lần trung vị nét các dòng >= 4 từ của trang
      (>= 5 dòng). Đo 5 văn bản scan (59-cp, 13nd, 154-cp, 2324, BC): tiêu đề thường >= 1,2 lần, dòng khác 95 % <= 1,1 lần ở 3 nghị định (2324, BC tới 1,4 vì lẫn dòng đậm thật); thêm đậm 59-cp+13nd
      109 dòng, 154-cp 7, 2324 23, BC 13 - phần lớn là đậm thật (rà danh sách, đối chiếu ảnh 2324 trang 3 và BC trang 1; dòng thứ hai của tiêu đề, đầu bảng, "Nơi nhận:", tên người ký); sai vài dòng ngắn
      ("cấp xã.", số trang, "- LĐVP; đ/c Tươi;"). **Số chương theo thứ tự** (`Ocr/ChapterNumbers`): "Chương" mất số → "Chương II", "Chương HI" →
      "III", chỉ khi >= 2 số đọc đúng khớp vị trí. "Chương I" + "NHỮNG QUY ĐỊNH CHUNG" KHÔNG phải lỗi: hai dòng một đoạn nối bằng ngắt dòng
      `w:br` như bản gốc (công cụ xem cũ bỏ qua ngắt dòng). Test `ChapterNumbersTests`, `PdfScanExactTests.Bold_is_measured_against_...`.
      Máy đo Linux (không cần cầu WSL-Windows): Tesseract 5.5 giải nén ở `~/.cache/tsufiles-tg6` + `vie.traineddata` của app, phông Times
      chép từ Windows nạp qua bản vá tạm `TG6_FONTDIR` (SkiaSharp Linux chỉ quét `/usr/share/fonts`) - KHÔNG commit.
      Kiểm lại trên Windows sau khi gộp #384 (CLI dựng từ `main`, OCR Windows, Word xuất PDF): 29/29 trang, "Điều N." đậm 31/31 (trước 4/31),
      Chương I-VI đủ số và đậm.
- [x] (22/12) **Lề trang scan quá hẹp** (có từ trước, thấy khi so ảnh 18/12): 59-cp ra lề trái 33 pt, bản gốc ~103 pt, nên đoạn văn rộng hơn bản gốc.
      `PdfDocumentReader.Margins` lấy khoảng cách nhỏ nhất trong mọi trang; dấu "CÔNG VĂN ĐẾN" ở trang 1 (chữ từ x = 33) kéo lề cả tài liệu.
      Hướng: ở trang scan lấy lề theo thân bài (đa số trang), chữ/ảnh ngoài lề vẫn giữ chỗ bằng thụt âm hoặc khung nổi. Đo lại 5 văn bản scan.
      ĐÃ LÀM: `MarkScanBody` lấy lề trái theo dòng nối của các đoạn rộng (>= 40 % bề ngang trang, >= 3 dòng nối; mép trái nhất mà một phần tư số dòng
      cùng chia sẻ); dấu, tiêu đề hai cột, vết đọc nhầm nằm ngoài lề giữ chỗ bằng thụt âm; trang lệch quá 36 pt so với trung vị không kéo lề
      cả tài liệu. PDF có lớp chữ thường không đổi. Test `A_stamp_beside_the_text_does_not_widen_the_margin_of_a_scan`; nhóm Pdf + OCR + DOCX +
      Word 621 đạt, 0 trượt.
- [x] (23/12) **Lề phải + tâm trang của trang scan** (đo trên bộ mẫu mới của chủ dự án: 113-ubnd-hp, 49/2026, 30, 64-l). Lề trái của lần sửa 22/12 đúng (85 so với
      ~90 pt, 91 so với ~94), nhưng lề phải ra 18 pt trong khi trên giấy 47-64 pt: `MarkScanBody` chỉ tính mép trái, còn `KeepJustifiedWidth` bỏ qua mức
      lệch > 36 pt nên dòng chạy rộng hơn bản gốc ~45 pt; tâm trang lệch làm tiêu đề căn giữa thành thụt trái. Nay có `BodyRight` (mép phải các dòng đầy, một phần tư số
      dòng cùng chia sẻ), `KeepScanWidth` thụt theo từng trang và cho chữ vượt lề thụt âm. Số ký tự không đổi. Test `A_speck_near_the_right_edge_...`
- [x] (23/12) **Lề trên của trang scan + chữ dưới con dấu + tràn trang** (#399; Word cài lại 23/12, 16.0.20625). Số trang Word so với giấy: 113-ubnd-hp 5 → **4**/4, 49/2026
      8 → **7**/7, 64-l 2 → **1**/1, 30 80 → **77**/76. 113 trang 3 từng MẤT 5 dòng chữ dưới dấu đỏ, nay đủ. Lề trên các trang thường ~56-72 pt như trên giấy (trước 18 pt).
      `ScanRules.RemoveSeals` bỏ mực dấu đỏ đè lên chữ đen trước khi OCR (Tesseract coi dấu là hình; ảnh hiển thị giữ nguyên; chữ đỏ thật giữ nguyên);
      `FloatMarks`: dấu/chữ ký đè lên chữ là ảnh nổi, không chiếm đoạn riêng; `IsPartOfPrint` bỏ vết đọc từ dấu thanh; `ScanTop`: lề trên theo số đông trang, trang có chữ ký số ở mép
      giấy có lề riêng, trang bắt đầu thấp hơn giữ chỗ bằng khoảng cách trước; trang có bảng gần đầy bắt đầu cao hơn (`TableGrowth`). Test trong `PdfScanLayoutTests`.
- [x] (23/12) **Chữ ký số, chữ nghiêng, bảng có khung chữ trong ô** (4 mục còn lại đo 23/12). Số trang Word khớp giấy cả 4 văn bản: 113-ubnd-hp 4/4, 49/2026 7/7, 64-l 1/1, 30 **76/76** (trước 77).
      Chữ ký số ở mép giấy không còn đưa vào ảnh OCR (`SignatureLooks`), chép sang PDF kết quả thành annotation ⇒ Word hiện đúng hình; hàng chữ rác của nó trước đó nhập
      vào bảng quốc hiệu làm lệch cột, nên "Số: 49/2026/NQ-CP" xuống dòng. Trang có thêm ô đánh dấu, trường biểu mẫu hay dấu khác, trang xoay/cắt vẫn đọc như cũ. Chữ trong hình chữ ký số (kể cả số, ngày đóng bằng trường ký) là hình, không tìm kiếm được. Trang đa số chữ nghiêng lấy chuẩn chữ đứng từ các dòng
      đứng nhất (`ScanText.Upright`). Khung chữ vẽ trong ô ("HỎA TỐC") làm hỏng lưới bảng trang 34 của văn bản 30, là trang dư: bỏ khung rồi dựng lại lưới (`WithoutFrames`).
      Phần bù chiều cao trang có bảng tính theo bảng (`TableGrowth`), bảng quốc hiệu nhỏ không còn đẩy trang 1 lên mép giấy.
- [x] (23/12) **Hình đen trắng của trang scan** (`PdfDocumentReader.ScanFigures`, `ScanRules.BlackMarks`): trước đây chỉ mực màu được cắt thành ảnh. Nay giữ quốc huy, dấu tròn, chữ ký,
      mã QR đen (văn bản 30: 9 trang; 64-l: quốc huy); sơ đồ khung (>= 4 khung rời trong một khung, <= 60 từ: văn bản 30 trang 31, 36) là một ảnh nền trắng thay cho chữ vụn và bảng sai;
      dấu "ĐẾN" đen (khung rời ở nửa trên trang 1) được OCR riêng nên "NGHỊ ĐỊNH / Về công tác văn thư" bên cạnh đọc đúng, còn dấu là ảnh; chữ ký chạy ra ngoài dấu đỏ được giữ trọn.
      Chữ trong sơ đồ và dấu "ĐẾN" vì thế không sửa được trong Word (PDF tìm kiếm được vẫn có chữ). Số trang Word: 4/4, 7/7, 1/1, 76/76. Test trong `PdfScanLayoutTests`, `ScanTableOcrTests`.
- [x] (23/12) **Tiêu đề dưới dấu treo đen, khung đơn, hàng số cột, quốc huy** (văn bản 30: 5 trang phụ lục; 64-l). Dấu treo đen (tâm ở 1/5 trên của trang) được dò theo vòng tròn
      (`ScanRules.BlackSeals`: 6 dấu thật 156-181 điểm, nhận nhầm cao nhất 79, ngưỡng 110) và xoá khỏi ảnh đưa vào OCR; trước đó Tesseract bỏ cả khối tiêu đề, trang 58 và 64 chỉ còn là ảnh.
      Dấu ở chữ ký để nguyên (xoá đi thì "THỦ TƯỚNG" thành "XƯỚNG"). Mỗi dòng cạnh dấu là một đoạn, dấu nâng lên theo chữ khi trang có bảng bắt đầu cao hơn. Khung đơn quanh chữ (trang 58, 59)
      thành bảng một ô có viền (`FrameOf`). Hàng "(1) (2) (3)..." đọc thành "đ) O) G)" được trả lại số khi ít nhất một ô đọc đúng số cột (`NumberColumns`, 4 trang). Quốc huy giữ chỗ ngang
      như trên giấy. Số trang Word: 4/4, 7/7, 1/1, 76/76; so chữ với bản trước: chỉ 8 trang của văn bản 30 đổi, ba văn bản kia không đổi chữ nào. Test trong `PdfScanLayoutTests`.
- [x] (23/12) Cỡ dòng "Chương II" không còn tính theo số chương thêm vào (bề rộng ước lượng). Chưa đo lại được trên 59-cp vì mẫu mất cùng ổ SSD.
- [ ] ⏸ Còn ở scan, giới hạn của Tesseract: chữ viết tay trong số và ngày đọc sai; chữ nằm hẳn dưới dấu đen chỉ còn trong ảnh dấu; từ sai mà cả thân văn bản cũng sai ("chỉ tiết").
      Làm tiếp khi có bộ nhận dạng khác hoặc chủ dự án gặp mẫu cần.

Nghiệm thu: PDF scan sang Word mở bằng Word (cả giao diện tối) không có text box, chữ đọc được và sửa được, bảng là bảng Word; test tự động.
**ĐẠT 15/12** (5 văn bản scan thật đo trên Word Windows; test `PdfScanLayoutTests`, `ScanTableOcrTests`, `PdfFlowingFitTests`). Còn lỗi OCR nhỏ
(dấu lẻ, dính chữ ngoài bảng "côngnghệ") theo dõi ở Phase sau nếu chủ dự án gặp.

## Phase WEB2 - Chuẩn hoá toàn diện files.tsumind.com (03/12/2026, chủ dự án yêu cầu) - XONG 13/12

- [x] (HD-0182, #268) `website/scripts/cai-bang-lenh.mjs`: bỏ nguồn Homebrew (macOS dừng, cask đóng băng); kho APT/RPM `pkg.tsudev.com` (tên cũ,
      Linux dừng ở 2.4.1) - 👤 chọn: bỏ khối Linux hay giữ lệnh cài 2.4.1 kèm nhãn "tạm dừng"; đổi sang `pkg.tsumind.com` khi kho có
      tên mới (TM11). Bớt 2 lượt tải mạng lúc build
- [x] (HD-0182) `/tai-ve/` dòng nhắc `pkg.tsudev.com` theo quyết định trên
- [x] (13/12: đủ favicon.ico, favicon-96x96, apple-touch, `og-image.png` 1200x630 theo BRAND_ASSETS 12; CSP/HSTS/Permissions-Policy, canonical, sitemap trên production; `check-standards` đạt) Đối chiếu `PRODUCT_POLICY.md` 5.1 + `DESIGN_SYSTEM.md` + `BRAND_ASSETS.md` (bộ quy ước v12.3.0) từng mục; `og.png` ↔
      `og-image.png` theo trả lời của bộ quy ước
- [x] (13/12: build + check-dist 0 lỗi, a11y 15 trang x 2 chế độ 0 lỗi, theme 0, perf 15 trang 0 lỗi; deploy tầng 0 chạy mỗi lần gộp) `npm run build`, `check:a11y`, `check:theme`, `check:perf` xanh; deploy tầng 0 + kiểm production

## Phase CN2 - Cập nhật một chạm + vị trí cài đặt chuẩn (phiếu DP-0003, trước bản phát hành kế)

Bộ quy ước v13.22.0+: `APP_INTEGRITY.md` mục 2.7 + 8.1, `INSTALL_LOCATIONS.md`. Đối chiếu 04/12/2026: bảng ở `docs/ARCHITECTURE.md`
mục "Vị trí cài đặt và dữ liệu". Luồng cập nhật hiện tại (`UpdateService`): tải bộ cài ⇒ SHA-256 theo `SHA256SUMS` ⇒ chữ ký khoá
updater ⇒ phiên bản lớn hơn ⇒ Authenticode cùng nhà phát hành ⇒ chạy `Setup /SILENT /NORESTART` (hiện cửa sổ tiến trình của Setup;
bản cài theo máy hiện UAC); lỗi tải mở trang tải trong trình duyệt. Thứ tự kiểm đã đúng mục 2.7 bước 2.

- [x] 👤 Quyết định (chủ dự án chốt 04/12/2026: phương án đề xuất): cài theo người dùng làm mặc định ⇒ mất menu tầng trên Windows 11 (gói thưa cần phạm vi máy) cho tới khi có chứng
      chỉ ký tin cậy (SignPath, 📅 01/2027). Phương án đề xuất: mặc định theo người dùng, giữ `/ALLUSERS` cho ai cần menu Windows 11.
- [x] CN2a (nhánh `feat/cn2a-cai-theo-nguoi-dung`; không cờ thì `PreviousInstall.ScopeFor`, bản cập nhật giữ lối tắt ở gốc nếu có) - Setup: mặc định `InstallScope.User`; cài mới vào `%LOCALAPPDATA%\Programs\TsuMIND\TsuFiles`, lối tắt
      `Start Menu\Programs\TsuMIND\TsuFiles.lnk`; bản cập nhật giữ thư mục cũ (`PreviousInstall`); bản theo máy hiện có giữ phạm vi
      tới khi người dùng cài lại (không tự hạ quyền giữa chừng). Test `TsuFiles.Setup.Tests` (sandbox).
- [x] CN2b (nhánh `feat/cn2b-du-lieu-tsumind`, PR #225) - Dữ liệu (PR riêng, `INSTALL_LOCATIONS.md` mục 6): `%APPDATA%\TsuMIND\TsuFiles` chép từ `%APPDATA%\TsuFiles` lần chạy
      đầu (theo khuôn `LegacyDataMigration`, ghi dấu, giữ chỗ cũ tới TM11); nhật ký sang `%LOCALAPPDATA%\TsuMIND\TsuFiles\Logs`; engine
      sang `%LOCALAPPDATA%\TsuMIND\TsuFiles\Data\engines` (vài GB ⇒ đổi tên thư mục cùng ổ thay vì chép đôi, lùi về chép khi lỗi;
      ghi lý do). CLI (`CliHost`), Setup (`SetupPaths`), gói Explorer (`TITLE_FILE` trong `TsuFilesExplorerMenu.c`) đọc cùng chỗ.
      Test nâng cấp từ `v2.4.1-vn.1` (`MUST`).
- [x] CN2c - Cập nhật một chạm (mục 2.7, xong CN2c-1..4 08/12; còn kiểm tay Windows thật ở Nghiệm thu): tiến trình tải + Huỷ trong chính hộp cập nhật; Setup chạy `/VERYSILENT` (không cửa sổ);
      lưu và mở lại đúng màn hình sau khởi động lại; lỗi ⇒ một câu + **Thử lại** + liên kết **Tải thủ công** (không tự mở trình
      duyệt); bản cài qua winget/Scoop ⇒ gọi trình quản lý gói, không ghi đè. Test năm ca (a)-(e) trong `TsuFiles.App.Tests`.
      Khảo sát 08/12/2026 (đọc mã, chưa sửa) - chia 4 PR nhỏ, làm theo thứ tự:
  - [x] CN2c-1 (nhánh `feat/cn2c1-huy-loi-cap-nhat`, 08/12: `UpdateFailure` Download/Verify/Start/Install + `update.failure.*`, bỏ `update.failed`/`failed_alert`/`unverified_alert`; test `UpdateOneTouchTests`) Huỷ + lỗi (chỉ App): `UpdateAsync(CancellationToken)` + `CancelUpdate()` (CTS riêng, xoá `.part`, `Step = Idle`);
        `UpdateFailed` → `WindowService.ShowUpdateFailedAsync` (~dòng 858) KHÔNG mở trang tải nữa - đặt `FailureText` một câu theo giai đoạn (`download`/`verify`/`start`) + lệnh
        `RetryCommand`, `ManualDownloadUrl` = `LatestReleaseUrl`; `UpdateProgressWindow`/`UpdateNoticeWindow` thêm nút Huỷ, Thử lại,
        liên kết Tải thủ công (chuỗi chỉ `vi.json`, ADR-0021). Test: (b) SHA-256 sai, (c) chữ ký sai, (d) phiên bản ≤ hiện tại, (e) huỷ
        giữa chừng ⇒ không còn tệp trong `TsuFiles-update` (đã có giả lập `HttpMessageHandler` trong `UpdateServiceTests`).
  - [x] CN2c-2 (nhánh `feat/cn2c2-ngam-mo-lai`, 08/12: `UpdateResume` + `WindowService.PrepareForUpdateAsync`/`ResumeAfterUpdate`, móc `UpdateService.BeforeInstall` hỏi khi Siêu dữ liệu chưa lưu hoặc đang chuyển đổi TRƯỚC Setup; test `UpdateResumeTests`) Ngầm + mở lại màn hình: `InstallerArguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART"` (Setup đã có nhánh
        `SetupUi.VerySilent`, `Program.cs` ~dòng 148). Trước khi chạy Setup, App ghi `update-resume.json` (trang `NavItem.Key` + cửa
        sổ có đang hiện) vào `UserDataStore.DefaultDirectory`; lúc khởi động có `--whats-new` + tệp còn mới (< 30 phút) ⇒ `ShowMain(key)`
        thay vì nằm khay, rồi xoá tệp (`App.axaml.cs` ~dòng 397). Setup gọi `TsuFiles --quit` (`Installer.CloseFilee`) - App đã lưu dữ
        liệu ở đường `--quit`. Test (a): tệp resume ⇒ mở đúng trang.
  - [x] CN2c-3 (nhánh `feat/cn2c3-cai-ngam-that-bai`, 08/12: `InstallResult.Reopen` + `UpdateFailureMarker`, App `SetupEnded` (mã thoát ≠ 0/2 ⇒ `Failure = Install`), bỏ `ShowUpdateRolledBackAsync` + `update.rolled_back_*` (không tự mở trình duyệt); test `UpdateFailureTests`, `Setup_exit_code_decides_what_the_dialog_shows`; rà độc lập opus ĐẠT lượt 2. Giới hạn có chủ đích: Setup tự chạy nâng quyền không qua `/LAUNCHFILE` (app chạy bằng quyền quản trị) chỉ ghi nhật ký, không ghi dấu vào thư mục người dùng) Setup ngầm thất bại: hiện Setup chỉ mở lại app khi thành công ⇒ app đã thoát mà không ai báo. Sửa `Program.cs` Setup:
        `/VERYSILENT` + thất bại + là bản cập nhật ⇒ ghi dấu `.update-failed` (cùng định dạng nhánh Linux, đường dữ liệu từ
        `SetupPaths`) rồi mở lại bản cũ (cài nguyên tử - `FileSwap` đã lùi); App đọc bằng `CheckPendingFailure` sẵn có ⇒ hiện câu lỗi +
        Thử lại. Test `TsuFiles.Setup.Tests` (sandbox).
  - [x] CN2c-4 (nhánh `feat/cn2c4-winget-scoop`, 08/12: `PackageManagerInstall` (Core) nhận biết theo thư mục; `UpdateService.PackageManager.cs` - winget hỏi `list --upgrade-available` trước (chưa có ⇒ `UpdateFailure.Pending`, không đóng), PowerShell ẩn tách rời chờ TsuFiles thoát, chạy trình quản lý gói, dấu `.update-failed` (`pending` hoặc nhật ký) rồi mở lại; CLI `tsufiles update [--json]`; test `PackageManagerInstallTests`, `UpdatePackageManagerTests`, `UpdateCommandTests`. Gói winget dạng Setup.exe nằm ở thư mục cài thường: Setup tự cập nhật, winget đọc lại phiên bản từ mục gỡ cài đặt. Rà độc lập opus ĐẠT, đã sửa: winget theo đường tuyệt đối, Scoop chưa có bản ⇒ `pending`, chờ thoát quá 120 s / mất tệp ⇒ dấu, Scoop `--global` ⇒ `UpdateFailure.Manual`, test chạy thật script trên Windows. Giới hạn còn lại: lúc hỏi winget (tối đa 2 phút) chưa có nút Huỷ) Kênh winget/Scoop: nhận biết thư mục cài (`%LOCALAPPDATA%\Microsoft\WinGet\Packages\…`, `~\scoop\apps\tsufiles\…`) ⇒
        chạy ngầm `winget upgrade --id <id> --silent --accept-package-agreements --accept-source-agreements` / `scoop update tsufiles`,
        không tự ghi đè; winget chưa có bản ⇒ "đang chờ kho winget". `<id>` theo phiếu DP-0006 (`tsumind.TsuFiles` khi đổi xong).
        CLI: `tsufiles update` in đúng lệnh của trình quản lý gói.
      Kiểm tay trên Windows thật trước phát hành: không UAC, không cửa sổ Setup, mở lại đúng trang.
- [x] CN2d - Kênh: manifest winget `Scope: user` + `InstallerSwitches` im lặng; trang `/tai-ve/` ghi rõ cài theo người dùng.
      (08/12: `tools/winget-manifest.py` sinh 3 tệp từ `packaging/package.json` - mã `tsumind.TsuFiles`, Setup.exe, `ProductCode`
      `{C8686E06-…}_is1`, `AppsAndFeaturesEntries` `DisplayVersion` = thẻ bỏ `v` (Setup ghi nguyên `2.4.1-vn.1`), mã thoát 2 = huỷ; `--kiem` chạy ở CI `security.yml`;
      `winget validate` đạt với bản 2.4.1-vn.1. Trang `/tai-ve/` chỉ hiện đoạn cài theo người dùng khi bản mới nhất > 2.4.1.
      Còn ngoài repo: nộp `winget-pkgs` chờ 👤 DP-0006 G8 + `WINGET_TOKEN`; thử `winget install --manifest` trên Windows Sandbox.)
- [x] (đã khai, thử thật #329) CN2e - `app-integrity.json` (làm cùng INT1 đợt 2): `install_scope: "per-user"`, `silent_update: true` chỉ khi CN2c + test xong.

Nghiệm thu: Setup/App/Core tests xanh; test nâng cấp 2.4.1 → bản mới giữ đủ cài đặt/preset/lịch sử; cổng 5e đạt (không LƯU Ý
`install_scope`/`silent_update`); kiểm tay trên Windows thật: cài không UAC, cập nhật không cửa sổ Setup, gỡ không xoá dữ liệu.

## Phase DT2 - Hết tên cũ Filee ngoài định danh tương thích (phiếu HD-0009 + KN-0035, đo 08/12/2026) - XONG 12/12

Đo 08/12/2026 (bộ quy ước v13.62.0): `NAMING_OLD='Filee' NAMING_STRICT=1 .standards/scripts/check-naming.sh` đỏ 1199 dòng. Quét không phân
biệt hoa/thường theo chuỗi con nên ~30 dòng là dương tính giả (`FileExists`, `AddFileEntry`, `MoveFileEx`, `RebuildProfileEditor`,
`SEM_NOOPENFILEERRORBOX`) - dùng mẫu `NAMING_OLD='filee(?!x|ntr|rr|dit)'` (còn 1169 dòng thật). Phân bố: test ~900 (App 330, Core 165,
Engines 148, Platform 122, Setup 121, Cli 15), `src/` ~150, `installer/linux` + `macos` 71 (tạm dừng ở 2.4.1, ADR-0008), `.gitleaksignore` 21
(vân tay chứa đường dẫn), `docs/ARCHITECTURE.md` 14. Không tìm-thay hàng loạt (phiếu HD-0009 mục 2).

- [x] DT2a - Khai phần GIỮ trong `allowlist-legacy.txt` (mẫu hẹp, có chú thích lý do): định danh tương thích bản đã cài 2.4.0-vn.* (thư mục
      dữ liệu `Filee`, dấu `.filee-package`/`com.filee.app`, `filee-cli`, tiền tố `Filee-convert-`, nhật ký `filee-*.log`, tên bộ cài cũ
      `Filee-*-Setup.exe` mà updater đọc), `.gitleaksignore`, `installer/linux|macos` (đóng băng 2.4.1), chú thích nguồn `KnifeLemon/Filee`.
      Thêm bước cổng vào `security.yml` ở chế độ cảnh báo (chưa `STRICT`). Bộ quy ước >= 13.64.0: `check-naming.sh` tự đọc
      `naming-old.txt` ở gốc repo - CHỈ tạo tệp này ở DT2d (tạo sớm thì cổng CI `NAMING_STRICT=1` hiện có đỏ ngay); DT2a truyền `NAMING_OLD`.
- [x] DT2b - `src/`: đổi định danh nội bộ + chú thích (`fileeExe`, `fileeDir`, `CloseFilee`, `FileeExplorerMenu` nếu không phải tên DLL đã
      đăng ký với Explorer...). Build + toàn bộ test xanh.
- [x] DT2c - `tests/`: đổi tên biến, dữ liệu thử, tên test (chia PR theo dự án test). Giữ chuỗi mô phỏng dữ liệu cũ khi test chính là ca nâng cấp.
- [x] DT2d - Tài liệu (`docs/`, README), rồi bật `NAMING_STRICT=1` cho `NAMING_OLD` trong CI; thử thêm một dòng `Filee` mới ⇒ cổng đỏ (KN-0035).

Nghiệm thu: lệnh cổng với mẫu trên thoát 0 ở CI chế độ nghiêm; build + test xanh; mọi dòng giữ có lý do trong allowlist.

Kết quả 12/12 (một PR cho cả DT2a-d): allowlist khai phần giữ theo nhóm có lý do (đóng băng Linux/macOS, ghi công upstream, định danh bản
đã cài, tệp phát hành cũ updater đọc, thư mục dữ liệu cũ, test ca nâng cấp); `src/` đổi tên tạm nội bộ, chú thích, biến (`.tsufiles-tmp`,
`CloseApp`...), `.filee-copy-` vẫn được nhận là thư mục tạm còn sót của bản 2.4.x; ~520 dòng test đổi tên. `naming-old.txt` có mẫu
`filee(?!x|ntr|rr|dit)` nên bước CI `check-naming` sẵn có (STRICT) quét luôn tên Filee - không cần sửa workflow (thay bước "cảnh báo" của
DT2a). Thử một dòng `// Filee mới` ⇒ cổng đỏ 1 dòng. UID lịch `@filee` giữ (đổi là lệch tệp `.ics` người dùng đã xuất).

## Phase REL1 - Phát hành bản kế (bản đầu khuôn `26.M.DDNN`, cài theo người dùng, cập nhật một chạm) (lập 09/12/2026)

Bối cảnh: bản cuối `v2.4.1-vn.1` (14/11/2026); `main` hơn 447 commit chưa phát hành (CN2, TG3, TG4, NB1R...) nên website,
Scoop và người dùng đứng ở 2.4.1. Mọi phiếu ghi "trước/cùng bản phát hành kế" gom vào đây. Mỗi nhóm một PR; nhóm R0-R4 làm theo
thứ tự, R5 là PR phát hành. Bước ký `SHA256SUMS` + Publish là của 👤 (`docs/vi/PHAT-HANH.md` mục 3 bước 4-5).

**R0 - Khuôn phiên bản V1 bước 5** (phiếu `20261117-V1`, `VERSIONING.md` 2.2-2.4; tsuswico/tsutramon đã chuyển) - XONG 09/12 (PR R0;
không cần bản cầu nối; Scoop qua phiếu HD-0063 ở `scoop-bucket`, áp sau Publish):
- [x] Test chứng minh updater ĐÃ CÀI 2.4.0-vn.1 và 2.4.1-vn.1 (`UpdateService.IsNewer/TryParse`, mã của đúng hai thẻ đó) coi
      `v26.M.DDNN` là mới hơn và nhận bộ tệp tên cũ - không chứng minh được ⇒ bản cầu nối + ADR
- [x] `<Version>` `YY.M.DDNN`, FileVersion `YY.M.DDNN.0`, `ForkDefaults.BuildNumber` 3; `packaging/package.json` `tagRegex` nhận
      `v26.M.DDNN` (bỏ hậu tố `-vn.N`); tiêu đề Release `TsuFiles <ver>`; Giới thiệu + `--version` ghi "Dựa trên Filee 2.4.x"
- [x] Tên tệp khuôn mới `tsufiles_<ver>_windows-x64[-setup|-portable].<ext>` + **giữ thêm bộ tệp tên cũ** `tsudev-files-<ver>-win-Setup.exe`,
      `-win-Portable.zip`, `-SHA256SUMS.txt` (+ `.sig`) cho updater 2.4.x; `release.yml`, `tools/winget-manifest.py`, Scoop
      (`checkver`/`autoupdate` ở `tsumind-org/scoop-bucket` - phiếu nếu repo khác), `/tai-ve/`, khối "Cài bằng lệnh" đổi CÙNG PR (2.4 điểm 4)
- [x] Thêm tệp gộp `SHA256SUMS` (PACKAGING 4.1) - chỉ THÊM, không đổi tệp updater đọc

**R1 - Chỉ tiếng Việt** (phiếu HD-0018, ADR-0021): PR riêng `refactor(i18n): chỉ giữ tiếng Việt (ADR-0021)` - XONG 09/12 (PR R1)
- [x] Lần chạy đầu luôn `vi`, bỏ mục chọn Ngôn ngữ, lựa chọn đã lưu `en` ⇒ `vi`; giữ tệp dịch upstream (fork); CLI `TSUFILES_LANG`
      theo phiếu; CHANGELOG/ghi chú phát hành bỏ `### English summary` (sửa `PHAT-HANH.md` mục 3 bước 1 cho khớp)
      (`UserDataStore.Load` đặt `language` = `vi` mỗi lần nạp; App/Setup/CLI không dò ngôn ngữ hệ thống; `TSUFILES_LANG`, `/LANG=`,
      `--language` vẫn nhận nhưng không tác dụng; bỏ hộp chọn ở Cài đặt → Chung và Setup; gỡ `README.en.md`, `MacOSLocale`,
      `NativeMethods.UiLanguage`; `en.json` upstream giữ làm dự phòng chuỗi thiếu; script Linux 2.4.1 giữ nguyên - ADR-0008)
- [x] Website: `lang="vi"`, gỡ `hreflang` (sửa mục "Lệch có lý do" ở `docs/ARCHITECTURE.md`), `/en/*` ⇒ 301
      (`public/_redirects`; `check-dist.mjs` kiểm `lang="vi"`, không `hreflang`, có hai dòng 301)

**R2 - Cổng phiên bản + toàn vẹn** (INT1 đợt 2, HD9R, CN2e; `APP_INTEGRITY.md` 2.1-2.7, 8.1) - R2a XONG 09/12 (#246), R2b XONG phần repo 09/12 (#250):
- [x] Cổng phiên bản theo bản kê chung (`platforms` + `paused`), modal khoá, chuyển tiếp `website/public/phien-ban.json` (2.5)
      (#246: `Core/Updates/ManifestGate` + `ForcedUpdateService`, Xuất dữ liệu, rà độc lập opus ĐẠT; bản kê chỉ cấp kênh, URL có số bản,
      nâng qua `POST /api/pipeline/versions` - phiếu XD-0040; mục `tsufiles` chưa có trong bản kê tới R5 - WEB-0015 MỞ)
- [x] Huy hiệu chấm than vàng/đỏ (HD9R: ghép biểu tượng, khay/thanh tác vụ/trong app; `k` từ `recent`, không thêm lượt mạng; test 0/1/≥2/thiếu)
      (`Assets/UpdateBadge` sinh bằng `ghep-huy-hieu.mjs` + `-hc`; `UpdateBadgeService` nghe `ForcedUpdateService.Checked`; khay đổi biểu
      tượng + tooltip = nhãn nguyên văn; overlay `TaskbarOverlay` (ITaskbarList3) mọi cửa sổ có nút thanh tác vụ, kể cả modal khoá; logo
      đầu thanh điều hướng + trang Giới thiệu; tương phản cao ⇒ `-hc`. Còn kiểm mắt trên Windows thật ở R4)
- [x] `app-integrity.json`: `install_scope: "per-user"`, `silent_update: true`, `update_gate.badge`; cổng 5e ĐẠT (R2b)

**R2c - Cổng cài đặt + cập nhật một chạm** (phiếu HD-0074, bộ quy ước 13.70.0 KN-0049; `check-standards.sh` 5e TRƯỢT từ **23/12/2026**) - XONG 10/12 (#256):
- [x] Đồng bộ bộ quy ước 13.64.0 → 13.73.0 (`scripts/sync-standards.sh`, kèm bản mới của chính script - bản cũ không kéo
      `check-install-update.sh`); cổng không đỏ mới; `version_raise` còn LƯU Ý (hạn 01/01/2027) ⇒ làm ở R5
- [x] `app-integrity.json` thêm `update_gate.silent_test` = `tests/TsuFiles.App.Tests/UpdateOneTouchTests.cs`; đối chiếu (a)-(f)
      `APP_INTEGRITY.md` 2.7: thiếu (f) ⇒ thêm `UpdateService.SignedLatest` (`ForcedUpdateService` nối `Last.Latest` của bản kê đã kiểm
      chữ ký) - gói ký đúng mà khác `latest` ⇒ dừng trước khi tải bộ cài; "Cập nhật ngay" đọc lại bản kê trước (khoá rồi lịch thôi kiểm,
      bản mới ra giữa phiên vẫn cập nhật được - rà độc lập opus lượt 1 chặn, đã sửa); test (f) hai chiều + test nối dây ở `VersionGateModalTests`
- [x] `release.yml` job `install-gate` (ubuntu, chạy `.standards/scripts/check-install-update.sh`) mà `ui-tests` + `windows` cần ⇒ trượt thì
      không có bản nháp Release (làn C: rà độc lập opus); script thoát 0
- [x] Rà phần cổng không đọc được (Setup C# tự viết, không `.iss`/`.nsi`): mặc định theo người dùng `<Programs>\TsuMIND\TsuFiles`
      (`SetupPaths.DefaultInstallFolder`, giữ `/ALLUSERS` theo 👤 chốt 04/12), dữ liệu `%APPDATA%\TsuMIND\TsuFiles` (CN2b, chép không
      chuyển), updater chạy Setup `/VERYSILENT` không UAC (CN2c), một target `win-x64` (ADR-0010: ARM64 chạy giả lập x64, không có gói
      kiến trúc khác để chọn nhầm). Giới hạn ghi nhận: bản di động tải tay (zip, không trình quản lý gói) vẫn mở trang tải - đưa qua
      modal ra ngoài app ở R2d. Kết quả điền HD-0074

**R2d - Gỡ Pro + nút Ủng hộ + modal ra ngoài app** (phiếu HD-0103, bộ quy ước 13.73.0, ADR-0030, `PRODUCT_POLICY.md` v7.0.0 mục 3.7, 3.9;
ưu tiên cao, vào bản phát hành kế; làm sau R2c, trước R4):
- [x] A. Xác nhận không còn Pro (10/12: `git grep` chỉ còn phiếu cũ trong `logs/`; gỡ `SponsorWindow`, `SponsorLinks`, danh sách nhà tài trợ
      `Supporters`/`sponsors.json` - app không được biết ai đã ủng hộ): `git grep -iE "tsulic|pro_until|TsuBadge|ProPurchase|billing|tsumind\.com/pro"` (trừ `.standards/`,
      CHANGELOG) rỗng; rà chuỗi "Pro", nút Ủng hộ/donate/sponsor cũ kế thừa upstream (SponsorTests, `README*`, Giới thiệu)
- [x] B. Nút "Ủng hộ" chỉ ở Cài đặt + Giới thiệu (`SupportWindow`, test so nguyên văn với mẫu; không `TSU_KENH` - mọi kênh phân phối đều "Có", ADR-0011 mục 2.5), modal "Ủng hộ tính năng mới" nguyên văn `.standards/docs/templates/UNG_HO_VA_MO_NGOAI_APP.md`
      mục 2, đích `https://tsumind.com/ung-ho?app=tsufiles`; gỡ kênh ủng hộ cũ (làn C: kênh ủng hộ)
- [x] C. (`LinkPolicy` + `ExternalLinks` + `OpenExternalWindow`; trang phông chữ cố định ngoài danh sách chuẩn ⇒ repo ADR-0011; upstream KHÔNG thêm,
      liên kết ngoài danh sách trong Markdown hiện dạng chữ) Mọi lối ra ngoài app (`Process.Start` URL, `UseShellExecute` với http/https/mailto, mở Release/trang tải, liên kết Giới thiệu,
      `Launcher`) qua một dịch vụ duy nhất: modal xác nhận (focus "Huỷ", Esc = Huỷ, không "Đừng hỏi lại") + danh sách trắng URL ghim trong
      mã; liên kết upstream KnifeLemon/Filee ⇒ ADR repo thêm tên miền; test đủ bảng ca mẫu mục 3 điểm 9 (scheme lạ, chuỗi tuần tự hoá lại,
      tên miền giống, userinfo `@`, IDN); kiểm tĩnh trong test: không còn `Process.Start` URL ngoài dịch vụ đó
- [x] D. (THREAT_MODEL 2.8; website `/ung-ho/` bỏ VietQR/số tài khoản - PRODUCT_POLICY 3.7.5 cấm website sản phẩm tự nhận tiền - chỉ còn
      liên kết `tsumind.com/ung-ho?app=tsufiles`; FUNDING.yml, README cùng đích) `docs/THREAT_MODEL.md` thêm "URL ngoài danh sách trắng"; website `files.tsumind.com` không có khối Pro, nút Ủng hộ (nếu có) chỉ trỏ
      `tsumind.com/ung-ho?app=tsufiles` ⇒ phiếu `WEB` khi đổi; điền Kết quả HD-0103

**R2e - Phiếu gom vào bản kế** (10/12/2026; làm trước R4 để bản ứng viên có đủ) - XONG 10/12 (#259, #260):
- [x] HD-0135 (lotus-share CN2): `LotusShare.Candidates` thêm dự phòng `%LOCALAPPDATA%\Programs\TsuMIND\Lotus Share\` trước hai chỗ cũ,
      `InstallLocation` vẫn đầu; test thứ tự (PR `feat/rel1-lotus-share-theo-nguoi-dung`)
- [x] HD-0124 (bộ quy ước 13.75.0, BRAND_ASSETS 15.1): sync bộ quy ước, `check-logo-nen.py` đạt trên logo nguồn + logo web, bước CI,
      phiếu `WEB` gửi tsumind kèm đường dẫn logo trong suốt
      - 10/12: chủ dự án chọn vẽ lại SVG (nguồn cũ chỉ ~160 px). Nhánh `feat/rel1-logo-svg`: sync 13.76.0, `assets/brand/tsufiles-mark.svg`
        là nguồn duy nhất, sinh lại icon/favicon/huy hiệu/og-image, bước CI `check-logo-nen`. 👤 duyệt hình 10/12,
        rà độc lập opus ĐẠT, gộp #260, production đã dùng logo mới, phiếu WEB-0022 gửi tsumind

**R3 - Liên tục khoá ký** (phiếu DP-0005, hạn **18/12/2026**) - soạn XONG 10/12, chờ cổng nhận `ecdsa-p256` (XD-0045):
- [x] Kiểm kê khoá ký tự quản: 2 khoá ECDSA P-256 (chính - có trong 2.4.0-vn.1/2.4.1-vn.1; dự phòng ngoại tuyến UQ3), không khoá nào
      khác (`docs/key-continuity/README.md`); soạn `docs/key-continuity/tsufiles.json` từ khoá CÔNG KHAI, vân tay = SHA-256 SPKI DER
- [x] (16/12: `--nhap` thoát 3, SHA-256 đã chốt trong DP-0005) Cổng bộ quy ước chỉ nhận minisign/ed25519/openpgp ⇒ phiếu XD-0045 (kèm bản vá thuần Python đã thử) gửi bộ quy ước; có tag ⇒
      sync, `kiem-lien-tuc-khoa.py --nhap` thoát 3 ⇒ chốt SHA-256 vào DP-0005
- [x] (16/12, DP-0005, WEB-0042) 👤 ký bằng hai khoá (`docs/key-continuity/README.md` mục Ký; agent không chạm khoá riêng) ⇒ PR thêm `.sig`, cổng thoát 0 ⇒ phiếu `WEB`

**R4 - Kiểm bản ứng viên trên Windows thật** (bộ nhớ agent "Windows test files"; `PHAT-HANH.md` mục 3 bước 1) - ĐANG LÀM 10/12: bản
ứng viên `26.12.1001` dựng từ `52e873e6` bằng `build-installer.ps1` trên Windows 11 x64; bản giả lập (khoá thử, máy chủ 127.0.0.1) cho
huy hiệu + cập nhật. Lỗi tìm được, sửa ở nhánh `fix/rel1-r4-kiem-windows`: logo 512 px thu nhỏ lốm đốm; Setup quyền quản trị gọi `--quit`
bị ống lệnh từ chối ⇒ buộc dừng app; thẻ "Đã có bản mới" ("Để sau") bật cạnh modal khoá; câu hỏi "chưa lưu" nằm dưới modal khoá - GỘP #263
(CI xanh; CHƯA thử lại trên Windows thật - làm đầu phiên sau bằng bản dựng từ `main`)
- [x] Bản ứng viên từ `workflow_dispatch`/artifact CI: nâng cấp từ 2.4.1 đã cài theo máy giữ cài đặt, dữ liệu sang `TsuMIND\TsuFiles`;
      cài mới theo người dùng `%LOCALAPPDATA%\Programs\TsuMIND\TsuFiles`; menu Explorer (`TITLE_FILE`) hiện tiêu đề
      (10/12: nâng cấp `/SILENT` từ 2.4.1-vn.1 đang chạy: cài đặt không đổi, engine chuyển theo; menu cổ điển đúng tiêu đề. CHƯA thấy được menu
      cấp một Windows 11: UAC máy này dùng tài khoản khác nên gói chưa ký chỉ đăng ký cho tài khoản đó - giới hạn có từ 2.4.1)
- [ ] (10/12 ĐẠT: khay + overlay vàng/đỏ, `-hc`, khởi động lại Explorer. CÒN: chạy quyền quản trị; logo trong app lúc đang chuyển đổi)
      Huy hiệu (R2b): bản ứng viên giả lập chậm 1 / 2 bản ⇒ khay, overlay thanh tác vụ, logo vàng/đỏ; bật High Contrast ⇒ bản `-hc`;
      ẩn xuống khay rồi mở lại, khởi động lại Explorer, chạy quyền quản trị ⇒ overlay vẫn còn. Logo trong app chỉ thấy khi
      modal đang chờ hàng đợi (khoá thì cửa sổ khác ẩn) ⇒ xem lúc đang chuyển đổi một tệp lớn
- [x] (10/12: KHÔNG trống ở 100 % DPI, không cần sửa ico hay phiếu `LO`) Khay ở mức vàng/đỏ có thể TRỐNG (rà độc lập #260): `UpdateBadge/tsufiles-*.ico` có lớp < 256 px dạng PNG, cùng kiểu lỗi đã
      gặp ở `tsufiles.ico` (đầu `tao-tai-san.py`). Trống ⇒ ghi lại lớp BMP ở PR riêng + phiếu `LO` gửi bộ quy ước (`ghep-huy-hieu.mjs`)
- [ ] (10/12 ĐẠT: icon cửa sổ, thanh tác vụ, khay trên nền Tối. nút Ủng hộ (modal nguyên văn, focus "Đóng") + modal ra ngoài app (focus "Huỷ", Huỷ không mở trình duyệt). CÒN: nền Sáng, Setup, Lotus Share)
      Logo SVG mới: icon cửa sổ, thanh tác vụ, khay, Setup trên nền Sáng/Tối; "Gửi bằng Lotus Share" với bản cài theo người dùng (HD-0135)
- [x] (31/12 đo lại đạt ở NB1R; kéo liên kết E5 đã gỡ ở TG8b) (10/12 đo proxy ĐẠT: mở app, kiểm cập nhật, cài exiftool, chuyển md/csv ⇒ chỉ `tsumind.com`, `api.github.com`, `*.sourceforge.net`, 0 kết nối
      thẳng. không mạng (proxy chặn hết) ĐẠT: chuyển md/csv được, cổng `Unknown` không khoá/không huy hiệu, kiểm cập nhật + tải engine chỉ báo lỗi.
      CÒN: kéo liên kết E5) Chế độ máy bay + đo proxy (NB1R): 0 yêu cầu ngoài E1-E5; ghi kết quả vào PR phát hành
- [ ] (10/12 ĐẠT: Setup ngầm thành công; chữ ký sai ⇒ từ chối; tệp bị khoá ⇒ giữ + mở lại bản cũ, báo đúng câu. CÒN: Scoop)
      Cập nhật một chạm: Setup thường, `/VERYSILENT`, thất bại ⇒ mở lại bản cũ; một bản Scoop thật cập nhật qua `scoop update`

- [x] (10/12 phiên R4a, bản dựng từ `main` d3ad5a51) Lỗi mới: `--convert` tới sau khi khoá vẫn mở vòng chọn nổi TRÊN modal khoá
      (dùng được app khi đang khoá) ⇒ chặn ở `RadialController` (`ShowForFiles`/`ShowForDrag`/`TryAddFiles`), test
      `No_donut_opens_beside_the_lock_modal` đỏ khi bỏ bản sửa. Thẻ "Đã có bản mới" cạnh modal khoá (#263): ĐẠT trên Windows thật.
      Còn thử lại: logo thu nhỏ, `--quit` của Setup quyền quản trị, câu hỏi "chưa lưu" trên modal khoá (làm ở R4b)

- (11/12 phiên R4b, bản dựng từ `main` 51745ef4) Kết quả:
  - ĐẠT: logo thu nhỏ trong app (30 px, hết lốm đốm); nền Sáng của app và Setup (logo rõ); "Gửi bằng Lotus Share" mở bản
    Lotus Share cài theo máy đúng tệp (đường dẫn theo người dùng HD-0135 không có bản cài thật, chỉ test đơn vị phủ).
  - Lỗi mới: tên tệp dài ở "Chuyển đổi gần đây" đè lên nút ⇒ sửa, test bố cục, gộp #266.
  - Chưa kiểm được: `scoop update` (máy chưa cài Scoop, bucket chưa có bản mới) ⇒ kiểm sau Publish ở R5.
  - CÒN, cần 👤 ngồi máy (~10 phút): `--quit` của Setup quyền quản trị và huy hiệu khi chạy quyền quản trị (bấm UAC); câu hỏi
    "chưa lưu" trên modal khoá và logo đỏ lúc đang chuyển đổi (thao tác tay trên vòng chọn/trình sửa, cần dựng lại máy chủ
    bản kê giả); kéo liên kết E5; trả `history.json` (phải thoát TsuFiles đang chạy); dọn `tsft`.

- (11/12 phiên R4c, bản dựng từ `main` 287a365d, khoá thử mới + máy chủ giả dựng lại) Kết quả:
  - ĐẠT: cập nhật một chạm 26.12.1201 → 26.12.1202 qua bản kê ký thử; Setup quyền quản trị (UAC) gọi `--quit` mã 0 (đóng êm, không
    buộc dừng), app tự mở lại `--whats-new`; huy hiệu khi TsuFiles chạy quyền quản trị (modal khoá + logo đỏ ở khay + chú thích
    "Đã cũ nhiều phiên bản" + overlay đỏ trên thanh tác vụ); chuyển đổi thật trên `Downloads\test-tsufiles` bằng CLI 7/7 mã 0
    (docx/xlsx/pptx → pdf; pdf → docx/doc có OCR: 13nd 206 s, BC rà soát 40 s, 2324_UBND-VP.doc 53 s, pdf-1 5 s).
  - Đã dọn: `history.json` gộp vào `%APPDATA%\TsuMIND\TsuFiles`, xoá `TsuFiles.r4-giu`; máy trả về bản phát hành thật 26.12.1101
    (SHA-256 khớp `SHA256SUMS.txt`); máy chủ giả đã tắt.
  - CÒN (thao tác tay trên giao diện, chưa tự động hoá được): câu hỏi "chưa lưu" trên modal khoá, logo đỏ trong app lúc đang chuyển đổi,
    kéo liên kết E5, `scoop update` (cần cài Scoop). Giữ bộ thử `tsft` tới khi xong (dọn: xoá thư mục, ~3 GB).

**Chia phiên cho phần còn lại** (lập 10/12/2026; mỗi dòng một ngữ cảnh, làm theo thứ tự):

| Phiên | Việc | Tiêu chí xong |
|---|---|---|
| REL1 R4a ✅ | Thử lại lỗi thẻ cập nhật (#263) trên Windows; chặn vòng chọn nổi trên modal khoá (lỗi mới) | test đỏ/xanh, PR gộp |
| REL1 R4b | Thử lại 3 lỗi #263 còn lại (logo, `--quit`, câu hỏi trên modal) + phần còn lại của R4: huy hiệu khi chạy quyền quản trị (👤 bấm UAC), logo lúc đang chuyển đổi, nền Sáng + Setup, Lotus Share, kéo liên kết E5, `scoop update`; dọn bộ thử `tsft`, trả `history.json` | mỗi mục R4 ghi ĐẠT hoặc lý do không kiểm được |
| REL1 R2f ✅ (11/12, #268 #269) | Sync bộ quy ước 13.81.0; HD-0182 (website/README chỉ Windows, cổng `check-nen-tang-dung` trong CI, thay quyết định WEB2, phiếu WEB-0026 gửi tsumind); HD-0160 (cổng `check-logo-nen` mở rộng + `--css`, phiếu XD-0052 về huy hiệu) - cả hai phiếu HOÀN THÀNH; production đã deploy, `/tai-ve/` 0 chữ Linux/macOS | xong |
| REL1 R2g ✅ (11/12, nút chính + bo góc + bóng; còn kính mờ → R2h) | HD-0146 (chuẩn giao diện app, `DESIGN_SYSTEM.md` mục 5.1, bộ quy ước 13.81.0 đã sync): nút chính gradient `primary-from`→`primary-to` + viền `button-edge` + bóng `primary-shadow`; bo góc `app.radius`; kính mờ chỉ thanh đầu/menu/hộp thoại, nền đặc khi tương phản cao hoặc tắt trong suốt; đọc token qua `StandardTokens` (không chép mã màu); ảnh chụp thật Sáng/Tối trước và sau; Windows thật ở R4 sau đó. Dễ lệch với kiểu Soft/MaterialYou của upstream: chỉ áp cho kiểu Cú đêm (NightOwl) mặc định, ghi lý do vào phiếu | test token + ảnh chụp, phiếu điền Kết quả hoặc `na` có lý do |
| REL1 R2h ✅ (11/12, kính cho menu thả + menu ngữ cảnh, không blur: Avalonia không làm mờ nội dung cùng cửa sổ; hộp thoại/thanh đầu giữ nền đặc; ảnh chụp + Windows thật ở R4) | Kính mờ chỉ ở thanh đầu/menu/hộp thoại của Cú đêm (`app.glass`, `glass-blur`; nền đặc khi tương phản cao hoặc tắt trong suốt), ảnh chụp Sáng/Tối; Windows thật ở R4 | test + ảnh chụp, phiếu HD-0146 điền nốt |
| REL1 R2i ✅ (02/01/2027, ADR-0074) | Thay phần hình thức của R2g và R2h: nút, menu, thẻ và bộ cài một màu, không bóng, không kính mờ, không chuyển màu | test `FlatStyleTests` quét mã giao diện; nhìn trên Windows thật ở lần phát hành kế |
| REL1 R5 | PR phát hành (mục dưới), HD-0086 nâng bản kê; dừng ở 👤 ký + Publish | bản nháp Release đủ tệp |

**R5 - PR phát hành + phát hành**:
- [x] (11/12: nút "Có gì mới 2.3" giữ - changelog nói xem ở mục Giới thiệu; NOTICES bỏ Simple Icons + nhãn hiệu Sponsors đã gỡ và các biến thể Noto Sans ngôn ngữ khác; GIỮ Noto Sans Latin (còn nhúng, OFL 1.1) + Material Design Icons) Giới thiệu còn nút "Có gì mới trong TsuFiles 2.3"; `THIRD-PARTY-NOTICES.md` còn nhắc cửa sổ Tài trợ đã gỡ (R2d), rà thành phần đã bỏ ở TG3/TG4
- [x] CHANGELOG `## <ver>` (khối `<!-- update -->` + chi tiết tiếng Việt), `dotnet test` đủ 6 dự án, `check_i18n_vi.py`,
      `check-network-egress.sh`, `check-standards.sh`, rà sâu HD-0061 = 0 vi phạm; PR làn C có rà độc lập opus
- [x] `release.yml`: sau Publish gọi `POST https://tsumind.com/api/pipeline/versions/tsufiles/github` (và `scoop` khi bucket lên), header
      `x-versions-token` từ secret `TSU_VERSIONS_TOKEN` (ngay sau Publish - khoảng trễ làm người bị khoá không cập nhật được, R2c ca (f)) (Environment `versions`, chỉ `main` + thẻ `v*`, ĐÃ ĐẶT 09/12 - cùng mẫu tsudisk
      `release.yml` job `environment: versions`) - XD-0040; báo WEB-0015 lần đầu; cập nhật
      `update_gate.since` trong `app-integrity.json` = thẻ thật
- [x] Gắn thẻ `v<ver>` ⇒ `release.yml` tạo bản nháp; agent kiểm đủ tệp (khuôn mới + bộ tên cũ, chứng thực, SBOM, VirusTotal C7)
- [x] 👤 ký `SHA256SUMS*` (`tools/sign-checksums-vn.sh`) + Publish ⇒ `website-sau-phat-hanh.yml` (#241) dựng lại website
- [ ] (11/12: xong `/tai-ve/`, `phien-ban.json`, Scoop #64, WEB-0027, `gh attestation verify`; CÒN winget, thử updater 2.4.1 thật) Sau Publish: `/tai-ve/` hiện đúng số bản; `gh attestation verify` (C3); `phien-ban.json` (`moiNhat`); Scoop bucket lên bản mới;
      winget chỉ khi có `WINGET_TOKEN` + DP-0006 G8; phiếu `WEB` tới `tsumind-org/tsumind` (phiên bản, tải về); thử updater
      2.4.1 thật nhận bản mới

**R6 - Bản 26.12.1201** (HD-0202, 12/12/2026) - XONG:
- [x] #287-#289 + #293 (rà độc lập opus: 3 lỗi sửa kèm test), thử Windows thật bản giả lập; 👤 ký + Publish; `phien-ban.json` #294, Scoop #65,
      bản kê github + scoop = 26.12.1201, `/tai-ve/`, phiếu WEB-0034

**R7 - Bản 26.12.1401** (bản vá OCR #311 + TG5, 14/12/2026) - XONG:
- [x] #315 (BuildNumber 5, rà độc lập opus ĐẠT); 👤 ký + Publish; `phien-ban.json` #316, Scoop #67, bản kê github + scoop = 26.12.1401,
      `/tai-ve/`, `gh attestation verify` ĐẠT, phiếu WEB-0037

**R8 - Bản 26.12.1601** (bảo mật LO-0040/SEC-GO, TG5, TG6, HD-0214; 16/12/2026):
- [x] PR chuẩn bị (BuildNumber 6, CHANGELOG mức `required`)
- [x] (16/12, bản di động của bản nháp, Windows 11) Đo proxy: mở app 45 giây + 5 lượt chuyển (md, csv, html có ảnh nhúng từ web) ⇒ chỉ `api.github.com`,
      `tsumind.com`, 0 kết nối thẳng. Proxy từ chối mọi kết nối (mô phỏng mất mạng): chuyển đủ 5/5, app vẫn chạy. CHƯA đo: kéo liên kết (E5, tắt mặc
      định), tải engine (10/12 đã đo), tắt mạng thật bằng chế độ máy bay
- [x] (16/12) Thẻ `v26.12.1601` (`fa9585ef`) ⇒ bản nháp đủ 9 tệp, băm khớp, `gh attestation verify` 4 gói (provenance, SBOM, bundle) ĐẠT, job VirusTotal xanh.
      Lượt đầu trượt ở cổng HD-0211 do hết giờ mạng khi đọc `versions.json`; chạy lại đạt, không bỏ cổng
- [x] 👤 ký 2 tệp SHA256SUMS + Publish (`docs/vi/PHAT-HANH.md` mục 3 bước 4-5)
- [x] (WEB-0041) Sau Publish: `phien-ban.json` (`moiNhat` 6), Scoop, `/tai-ve/`, phiếu `WEB`, thử modal "Cần cập nhật ứng dụng" từ 26.12.1401 (HD-0211), đóng LO-0040 + HD-0211

**R9 - Bản 26.12.2301** (vá YamlDotNet GHSA-r5w3-c3gf-w53h, TG5, TG6; 23/12/2026):
- [x] PR chuẩn bị (BuildNumber 8, CHANGELOG mức `required`)
- [x] (23/12, `ba4face4`) Thẻ `v26.12.2301` ⇒ bản nháp đủ 9 tệp, băm khớp, `gh attestation verify` 4 gói (provenance, SBOM, bundle) ĐẠT, VirusTotal 0/74 cả 5 tệp
- [x] (23/12, bản di động của bản nháp) Đo proxy: mở app + 5 lượt chuyển (md, csv, html có ảnh nhúng từ web, yaml) ⇒ chỉ `api.github.com`, `tsumind.com`,
      0 kết nối thẳng; proxy từ chối mọi kết nối: chuyển đủ 5/5, app vẫn chạy. YAML tự tham chiếu bị từ chối, không sập. CHƯA đo: kéo liên kết (E5, tắt
      mặc định), tải engine, chế độ máy bay thật; lề trang trên văn bản scan thật (thiếu mẫu)
- [x] (23/12) 👤 khôi phục khoá, ký 2 tệp SHA256SUMS (kiểm độc lập: hợp lệ bằng khoá chính); agent Publish 09:04
- [x] (23/12) Sau Publish: `phien-ban.json` (`moiNhat` 8, #395), Scoop (bucket #71), bản kê github + scoop = 26.12.2301, `/tai-ve/` hiện 26.12.2301,
      phiếu WEB-0046, thử thật cập nhật bắt buộc 26.12.1602 lên 26.12.2301 ĐẠT (run 51224920907)

**R10 - Bản 26.12.2401** (thay 26.12.2302, chỉ dừng ở bản nháp) (TG6: mất chữ dưới con dấu, hình đen trắng; URL1, nhãn DT3; 23/12/2026):
- [x] PR chuẩn bị (BuildNumber 9, CHANGELOG mức `required`: bản trước mất chữ dưới con dấu)
- [x] Rà độc lập trước thẻ: chặn `FreeFrames` ở 2.000 đường kẻ (trang A4 toàn vạch ngắn từng tốn 26 giây CPU); sửa câu chữ nghiêng sai trong CHANGELOG
- [x] (26/12, bản sau, mức thấp) `CropMark` chép cả trang cho mỗi hình cắt và số hình không có trần: trang dựng toàn nét chéo tốn ~16 giây, ra 28-54 ảnh chồng nhau.
      Nay điểm ảnh trang chỉ đọc một lần; quá 100 hình hoặc khung chồng quá 1,5 trang thì gộp thành một ảnh (`Bounded`), không mất nét. 4 bản scan mẫu (113, 30, 49/2026, 64-l):
      `document.xml` và mọi ảnh giống từng byte bản 26.12.2401. Test `A_page_full_of_strokes_is_kept_as_one_picture`
- [x] (24/12) Bản nháp 26.12.2302: băm, chứng thực, VirusTotal 0/74 đạt; số trang Word 113 4/4, 49/2026 7/7, 64-l 1/1. KHÔNG phát hành: văn bản 30 (76 trang) hỏng 2/3 lần
      chạy, không xoá được `p2.png`. `SKBitmap.Decode(đường dẫn)` mở tệp bằng handle mà `tesseract.exe` của trang khác thừa kế (thử riêng trên Windows: 8/8 lần không xoá được,
      đọc qua bộ nhớ .NET 0/8); lỗi có từ #330, tức mọi bản từ 26.12.1601
- [x] (24/12, `6ec8e9be`) Thẻ `v26.12.2401` ⇒ bản nháp đủ 9 tệp, băm khớp, `gh attestation verify` (provenance, SBOM) ĐẠT, VirusTotal 0/74 cả 5 tệp. Số trang Word bằng số trang
      giấy cả 4 bản scan (113 4/4, 49/2026 7/7, 64-l 1/1, 30 76/76); trước thẻ văn bản 30 chạy trọn 5/5 lần. Dòng lệnh qua proxy chặn hết: 5 tệp (md, csv, html có ảnh web, yaml), 0 yêu cầu
      mạng, YAML tự tham chiếu bị từ chối. KHÔNG mở app để đo proxy (bản di động dùng chung `%APPDATA%` thật): mã mạng không đổi so với 26.12.2301 (đã xem diff)
- [x] (24/12) 👤 ký 2 tệp SHA256SUMS; agent kiểm chữ ký bằng khoá công khai chính, Publish
- [x] (24/12) Sau Publish: `phien-ban.json` (#413), Scoop (scoop-bucket#76), bản kê github + scoop, `/download/`, phiếu WEB-0047, thử cập nhật thật từ 26.12.2301 ĐẠT (run 51435970381)

**R11 - Bản 26.12.2601** (TG7: PDF có lớp chữ sang Word, số chấm nghìn sang Excel, ghi đè XLSX/ODS; #415, #419, #420; 26/12/2026):
- [x] PR chuẩn bị (BuildNumber 10, CHANGELOG mức `required`: bản trước ghi sai giá trị số trong Excel)
- [x] (26/12) Rà độc lập trước thẻ: lượt 1 KHÔNG ĐẠT (2 lỗi chặn đều do #423: PDF có mảng lồng sâu làm tắt cả tiến trình, con dấu mất khi trường ngày nằm trong khung của nó; cùng 6 lỗi nhẹ
      hơn ở chú thích, giải nén, tốc độ, địa chỉ mạng bị hiểu là số). Đã sửa cả, mỗi lỗi có test; 11 mẫu TG7 ra `document.xml` giống từng byte bản đã đo
- [x] (26/12) Rà độc lập lượt 2: ĐẠT. Sửa thêm số tiền tỷ tròn (`1.200.000.000`) bị coi là địa chỉ mạng
- [x] (26/12, chưa phát hành) Mục mức thấp để lại từ lượt rà:
      - Trang `/Rotate 90`, `270`: số đóng dấu thành chữ. Lỗi thật nặng hơn đã ghi: con dấu, chữ ký ảnh và liên kết trên trang đó **bị mất**, ảnh nằm nghiêng bị đặt sai chiều, vì PdfPig trả
        khung đã xoay có bề ngang bằng 0. Trang có hộp cắt lệch gốc cũng lấy đúng khung (`PdfStampedText.PageBox` đọc khung gốc trong tệp)
      - Trần chung 1.000.000 token cho mọi trường ký của một tệp (60 trang dùng chung mảng 500.000 số: 22 giây còn dưới 4 giây)
      - Chữ đặt ở toạ độ 1e12 trở lên không còn làm hết bộ nhớ khi chuyển sang TXT
      - Trang 40.000 từ: 56 giây còn khoảng 6 giây (dò chữ nâng cao bằng tìm nhị phân, bỏ qua khi không có cỡ chữ nào lớn hơn)
      - Đối chứng: 11 mẫu TG7 ra `document.xml` giống từng byte bản `main`; 415 test PDF xanh
- [x] (26/12, Phase PS1) Chế độ giữ nguyên bố cục (`PdfHiddenText`), ghép và nén PDF vẫn mở tệp bằng PDFsharp nên cùng nguy cơ tràn ngăn xếp với tệp dựng cố ý: chặn độ sâu trước khi mở
- [x] (26/12, `2ff2139d`) Thẻ `v26.12.2601` ⇒ bản nháp đủ 9 tệp, băm khớp, `gh attestation verify` (provenance, SBOM) ĐẠT cả 4 gói, VirusTotal 0/74 cả 5 tệp. Bản di động của bản nháp:
      11 mẫu TG7 ra `document.xml` giống từng byte bản đã đo, 11/11 đúng số trang; 4 bản scan đúng số trang (113 4/4, 49/2026 7/7, 64-l 1/1, 30 76/76). Dòng lệnh qua proxy chặn hết: 5 tệp
      (md, csv, html có ảnh web, yaml), 0 yêu cầu mạng, YAML tự tham chiếu bị từ chối. Chưa mở app để đo proxy: mã mạng không đổi so với 26.12.2401
- [x] (27/12) 👤 cho phép; cài thử gói MSIX của 26.12.2602 trên Windows 11 (26300): `Add-AppxPackage` đạt, trạng thái `Ok`. Gọi mục menu qua COM: ẩn khi tắt cài đặt, hiện với tệp, ẩn với thư mục,
      bấm thì mở `TsuFiles.exe --convert` đúng đường dẫn có dấu
- [x] (27/12) 👤 gỡ bản thử bằng `go-menu.ps1`: gói, lối tắt "Gửi tới", tệp tiêu đề và thư mục thử đều sạch
- [x] (26/12) 👤 ký 2 tệp SHA256SUMS; agent kiểm chữ ký bằng khoá công khai chính, 11/11 tệp trên GitHub giống từng byte tệp đã kiểm, Publish
- [x] (26/12) Sau Publish: `phien-ban.json` (#427), Scoop (scoop-bucket#91), bản kê github + scoop, `/download/`, phiếu WEB-0055, thử cập nhật thật từ 26.12.2401 ĐẠT (run 51919785449)

**R12 - Bản 26.12.2602** (PDF trang xoay mất con dấu, PDF bất thường tắt ứng dụng; #429, #430; 26/12/2026):
- [x] PR chuẩn bị (BuildNumber 11, CHANGELOG mức `required`: bản trước làm mất con dấu, chữ ký ở trang xoay)
- [x] (26/12) Rà độc lập lượt 1: KHÔNG ĐẠT, hồi quy của #430: `/CropBox` thừa kế từ `/Pages` làm mất số đóng dấu (PdfPig không thừa kế `CropBox`). Đã sửa, test bằng PDF viết thô
- [x] (26/12) Rà độc lập lượt 2: ĐẠT, 31 biến thể khung trang so với 26.12.2601 không hồi quy
- [x] (26/12, `5b66fb2e`) Thẻ `v26.12.2602` ⇒ bản nháp đủ 9 tệp, băm khớp, `gh attestation verify` (provenance, SBOM) ĐẠT cả 4 gói, VirusTotal 0/74 cả 5 tệp. Bản di động của bản nháp:
      11 mẫu TG7 và 4 bản scan ra `document.xml` giống từng byte bản 26.12.2601 đã phát hành. Không đo proxy lại: mã mạng không đổi so với 26.12.2601
- [x] (27/12) 👤 ký 2 tệp SHA256SUMS; agent kiểm chữ ký bằng khoá công khai chính, 11/11 tệp trên GitHub giống từng byte tệp đã kiểm, Publish
- [x] (27/12) Sau Publish: `phien-ban.json` (#434), Scoop (scoop-bucket#92), bản kê github + scoop, `/download/`, phiếu WEB-0056, thử cập nhật thật từ 26.12.2601 ĐẠT (run 51981067003)

**Phụ thuộc 👤**: ký + Publish (R5); ký tuyên bố liên tục khoá (R3); quyết định WEB2 khối Linux (ảnh hưởng `/tai-ve/` ở R0 -
mặc định nếu chưa chốt: giữ nguyên khối Linux 2.4.1 như hiện nay). Không chặn bởi: `WINGET_TOKEN` (winget đi sau), SignPath (C6).

Nghiệm thu: thẻ mới nhất khớp `^v\d{2}\.\d{1,2}\.\d{4}$`; Release đã Publish đủ `.sig` + chứng thực; `files.tsumind.com/tai-ve/`, Scoop,
màn Giới thiệu, `tsufiles --version` cùng một số bản; bản 2.4.1 đã cài tự nhận và cài bản mới (thử thật); STATE + phiếu V1, HD-0018,
HD9R, INT1, DP-0005, NB1R điền Kết quả.

## Phase BQ1 - Trang Bản quyền: tác giả, đồng tác giả, contributors, các phiên bản (lập 10/12/2026) - XONG 10/12 #253, #254

Phiếu `logs/handover/20261125-BQ1_trang-ban-quyen-tac-gia-contributors.md` (MỞ từ 25/11; chủ dự án nhắc lại 10/12). Hiện
`website/src/pages/ban-quyen.astro` chỉ có giấy phép MIT + bên thứ ba. Ưu tiên: làm TRƯỚC R2c (R2c hạn 23/12 vẫn kịp).

- [x] Script `website/scripts/tac-gia.mjs`: GitHub REST `GET /repos/{o}/{r}/contributors` (`KnifeLemon/Filee` + `tsumind-org/tsufiles`)
      và `/releases` (tsufiles; bản gốc chỉ liên kết), lọc bot (`[bot]`, dependabot, github-actions), gộp trùng tài khoản; ghi
      `website/src/data/tac-gia.generated.json` (tên, liên kết hồ sơ, số commit theo repo, ảnh đại diện tự lưu/không gọi GitHub lúc
      người dùng mở trang - CSP + ADR-0008: chỉ tệp tĩnh cùng nguồn); dựng không mạng ⇒ dùng JSON đã commit (giống `cai-bang-lenh`)
- [x] Trang `/ban-quyen/` thêm, trên khối giấy phép: Tác giả (TsuMIND - Nguyễn Trang Tình Sử, repo `tsumind-org/tsufiles`), Đồng tác
      giả (tác giả gốc KnifeLemon/Filee theo THIRD-PARTY-NOTICES), Contributors (cả hai repo), Các phiên bản (thẻ, ngày DD/MM/YYYY,
      liên kết ghi chú, đánh dấu mới nhất); dòng ngắn `Tác giả: TsuMIND + N người đóng góp` (N = khác chủ dự án, đếm cả repo gốc);
      giữ nguyên LICENSE/THIRD-PARTY-NOTICES (chỉ bổ sung). Sáng/Tối/Hệ thống, AA, `check-a11y`/`check-theme`/`check-dist` đạt
- [x] Workflow hằng tuần (`schedule` + `workflow_dispatch`, `contents: write` + `pull-requests: write` tối thiểu, action ghim SHA,
      `GITHUB_TOKEN`) chạy script, mở PR khi JSON đổi - làn C (rà độc lập opus)
- [x] Dữ liệu ảnh đại diện/tên người đóng góp là dữ liệu công khai GitHub; ghi rõ nguồn + cách yêu cầu gỡ trên trang; `/privacy/` nếu cần
- [x] Phiếu `WEB` tới `tsumind-org/tsumind` (dòng ngắn trên thẻ app tsumind.com); điền Kết quả BQ1
      - 10/12: XONG phần trang (PR feat/bq1-trang-ban-quyen): 85 người đóng góp (lọc bot + tài khoản công cụ trợ lý), 2 phiên bản,
        85 ảnh 64px (~428 KB, không tải ảnh tài khoản chủ dự án) ở `website/public/anh/tac-gia/`; `/privacy/` thêm một mục; a11y/theme/perf/check-dist đạt.
        Workflow `.github/workflows/tac-gia.yml` ở PR riêng (làn C); repo tắt "Actions tạo PR" ⇒ đẩy nhánh `tu-dong/tac-gia` +
        link compare (AKB DEC-20261125-1630-cfb3), kích `ci`/`security`/`website` bằng workflow_dispatch trên nhánh.
      - 10/12: #253 + #254 gộp (làn C, rà độc lập opus ĐẠT cả hai; 4 phát hiện thấp của #253 đã sửa). Deploy production xanh:
        `files.tsumind.com/ban-quyen/` hiện "Tác giả: TsuMIND + 85 người đóng góp", ảnh cùng nguồn HTTP 200. `tac-gia.yml`
        `workflow_dispatch` run 48431492406 xanh ("Không đổi"). WEB-0017 HOÀN THÀNH (tsumind PR #558, `/apps` hiện 85). Phiếu BQ1 HOÀN THÀNH.

Nghiệm thu: `files.tsumind.com/ban-quyen/` hiện đủ 4 khối từ JSON đã commit, không yêu cầu mạng ngoài lúc xem; workflow tuần chạy
xanh bằng `workflow_dispatch`; phiếu BQ1 HOÀN THÀNH.

## Phase SEC-UP - Chép bản vá bảo mật của dự án gốc sau 2.4.0 (lập 16/12/2026, ưu tiên trước mọi việc khác)

Phát hiện 16/12 khi soạn advisory LO-0040: dự án gốc (nền của ta là 2.4.0) đã công bố 3 advisory vá ở 2.5.0 (16/11/2026) mà repo chưa chép:
GHSA-x2fp-2ch7-5fvx (cao), GHSA-vq2m-qq38-mxx3 (= LO-0040, đã vá ở 26.12.1601), GHSA-vcp3-99h4-v3wx (trung bình). Các bản tới 26.12.1601 còn bị ảnh hưởng.

- [x] (16/12, #350) PR 1 (Setup, chạy quyền quản trị): xoá cây thư mục không đi theo junction/liên kết (`f607b78c`); Skia/HarfBuzz không để .NET giải nén ra
      `%TEMP%\.net` (`23dac2c0`), DLL khác chỉ từ System32; test + thử thật trên runner Windows
- [x] (16/12, #351) PR 2 (bộ đọc tệp): ODS `64ff12b9`, bảng `92959d82`, thư mục lồng `70ed9afa`, MOBI `18ee0115`, gói nén lại `9894e09b`, ImageMagick `83098cd4`,
      PDFsharp `c8e4b30a`, danh sách concat FFmpeg `079eba94` + `f939438d`, test `7a6a1d6e` + `60a8b318`
- [x] (16/12, #350-#352) THREAT_MODEL: mối đe doạ + cách chặn; quy trình theo dõi advisory của dự án gốc định kỳ (nguyên nhân gốc: ADR-0002 nói "theo dõi thủ công" nhưng
      không có bước nào nhắc)
- [x] (16/12) Trước phát hành (rà độc lập #350, không chặn gộp): `~setup-*` xoá với `userFolder=false` (`FileSwap.Cleanup`, `Installer.RemoveLeftoverWorkFolders`,
      `Uninstaller`), xoá trượt thì `DeleteAtRestart` theo đường dẫn bằng quyền SYSTEM - khi thư mục cài không xác nhận được chỉ quản trị ghi thì dùng
      `userFolder: true`; rà cùng lớp `Uninstaller.DeleteFolderAtRestart`, `GiveUpOnLockedFiles`; thêm test `DeleteUserFile` với thư mục cha là junction.
      Làm ở một chỗ chung: `SetupSystem.DeleteAtRestart` chỉ lên lịch khi `MachineInstallFolder.SafeToDeleteByPath`
- [x] (23/12) Sau #351 (rà độc lập, không chặn): thư mục cấu hình ImageMagick (`MagickSecurity.Folder`) ở temp dùng chung, tên đoán được, không kiểm chủ sở hữu -
      ngoài Windows chuyển vào `WorkFolders.Root` (`~/.cache/tsufiles`, quyền 700); Windows giữ `%TEMP%` (vốn riêng từng người dùng). Có test
- [x] (16/12, HD-0228) (ghi chú rà #354, mức thấp) báo đúng tệp không lên lịch xoá được (`Uninstaller` RemoveFile/DeleteFolderAtRestart); `SafeToDeleteByPath`
      thêm `WriteAttributes`, bắt `ArgumentException`. Siết thêm, không mở đường khai thác mới ⇒ đi cùng bản phát hành kế, không phát hành riêng
- [x] (16/12, `v26.12.1602`) Bản phát hành mức `required` (👤 ký)
- [x] (16/12, công bố GHSA-qpqg-8mqx-h6hr) Sau phát hành: một advisory gộp LO-0040 + SEC-GO + Phase này (bản nháp riêng tư GHSA-qpqg-8mqx-h6hr đã soạn 16/12), 👤 duyệt công bố

Nghiệm thu: mọi test chép từ dự án gốc xanh trên Windows; `thu-that-cai-dat.ps1` đạt; rà độc lập opus ĐẠT.

## Phase SEC-GO - Nâng quyền chỉ nhắm tệp chỉ quản trị ghi được (phiếu LO-0040, 15/12/2026)

Chuẩn: bộ quy ước `INSTALL_LOCATIONS.md` v1.4.0 mục 1B. Mối đe doạ: `docs/THREAT_MODEL.md` 2.2, 2.4, 6.

- [x] Gỡ bản cài theo máy: xin quyền cho chính `uninstall.exe` trong thư mục cài; tiến trình đã nâng quyền chép bản sao vào
      `%ProgramData%\TsuFiles-Uninstall-<GUID>` (ACL chỉ quản trị ghi) - `UninstallPlan`, `AdminOnlyFolder`, test `UninstallPlanTests`.
- [x] Rà `ExplorerMenuRegistration` (PowerShell `runas` với `-Command` nguyên văn): chấp nhận, ghi THREAT_MODEL 2.4.
- [x] (15/12, #329 - workflow `Thử cài đặt thật`, runner Windows Server 2025) Thử thật: gỡ bản cài theo máy (thư mục cài + bản sao trong
      `%ProgramData%` biến mất, không còn `uninstall.exe` sót), gỡ bản theo người dùng
- [ ] 👤 Thử một lần trên máy thường: gỡ bản theo máy hỏi UAC đúng một lần (nhánh xin nâng quyền chưa chạy thật), gỡ bản theo người dùng không hỏi (runner không có UAC)
- [x] (16/12, bản 26.12.1601) CHANGELOG bản phát hành kế: mức `required` (bảo mật), một dòng "sửa lỗi bảo mật khi gỡ bản cài cho mọi người dùng" - không nêu cách khai thác.
- [x] (16/12) Thư mục cài theo máy tự chọn ngoài Program Files (`MachineInstallFolder`): bản cài mới tạo thư mục (và thư mục cha chưa có) với quyền
      `AdminOnlyFolder`, từ chối khi thư mục cha ai cũng thay được; bản cập nhật không bao giờ bị chặn, siết quyền khi thư mục chỉ có tệp TsuFiles.
- [x] (16/12) Tiến trình đã nâng quyền không mở tệp trong `%TEMP%` của người dùng bằng quyền của nó: nhật ký + `/LAUNCHFILE` ghi dưới quyền người
      đang đăng nhập (`/USERLOG`), nhật ký không ai chỉ định và tệp lỗi PowerShell nằm trong thư mục chỉ quản trị ghi ở `%ProgramData%`.
      `/LAUNCHFILE` + tệp lỗi PowerShell là hai chỗ tìm thêm khi sửa mục này. Thử thật: `tools/thu-that-cai-dat.ps1` mục 5.

Nghiệm thu: không `runas` tệp nào dưới `%TEMP%`/`%LOCALAPPDATA%` khi gỡ bản theo máy (test); CI xanh; thử thật đạt.

## Phase KY1 - Ký mã Windows + modal "Phiên bản không chính thức" ⏰ (chờ chứng thư SignPath, C6; phiếu HD-0211)

Chuẩn: bộ quy ước `APP_INTEGRITY.md` 2.3. Hiện `app-integrity.json` khai `update_gate.unofficial_test` = `{"na"}` vì bản Windows chưa ký Authenticode.

- [ ] Ký Authenticode `TsuFiles.exe` + Setup trong `release.yml` (SignPath Foundation, khi đủ điều kiện).
- [ ] Ghim chủ thể chứng thư; khi chạy `WinVerifyTrust` chính tệp chạy: khớp ⇒ không modal; khác hoặc không đọc được ⇒ modal "Phiên bản
      không chính thức" (câu chữ mục 2.3, nút "Tải bản chính thức" + "Xuất dữ liệu").
- [ ] Test 3 ca (khớp / khác / không đọc được) và đổi `unofficial_test` thành đường dẫn test.

Nghiệm thu: test 3 ca xanh; cổng `check-install-update.sh` luật G ĐẠT không cần `na`.

## Phase HD0217 - Mã gói/định danh `tsudev` → `tsumind` (phiếu HD-0217.tsufiles) - XONG 15/12/2026

Chuẩn: bộ quy ước `NAMING_CONVENTION.md` 21.4 + `PACKAGING.md` 2.2 (v13.98.0, PR tsumind-standards #434). Đo 15/12: cổng
`check-ma-goi.py` (bản PR #434) ĐẠT trên `main` - winget `tsumind.TsuFiles`, Scoop `tsumind/tsufiles` đã đúng từ trước.

- [x] `packaging/package.json`: `name` `tsudev-files` → `tsufiles` (tên thương hiệu đã duyệt, `PACKAGING.md` mục 2) + `linux.formerNames`
      `["tsudev-files"]` để kho gói sinh gói chuyển tiếp. Kho gói đang đóng băng TsuFiles ở `v2.4.1-vn.1` (ref ghim) ⇒ chưa đổi gì với máy đã cài.
- [x] User-Agent website `tsufiles-website`; `doi-ten-tsufiles.py --kiem` sạch (bỏ qua 2 tệp nguyên văn có chủ đích).
- [x] Giữ có chủ đích (rào 21.4 mục 3): bộ tên tệp cũ `tsudev-files-<ver>-*` (trình cập nhật 2.4.x đã cài chỉ tìm tên này -
      `LegacyUpdaterCompatTests`), đường `/.well-known/tsudev/`, khoá ký/updater, `security@tsudev.com` (`EMAIL.md`), lịch sử.
- [x] Đồng bộ bộ quy ước v13.98.0 rồi v13.98.1 (16/12/2026); `check-standards.sh` đạt, mục 5m (`check-ma-goi.py`) ĐẠT.
- [x] (16/12, v13.98.1) `linux.command` → `tsufiles-app` (không trùng liên kết `tsufiles` của CLI). Khi khôi phục Linux, kho gói thêm `tenRieng: "tsufiles"` (XD-0070).
- [x] Không có kênh mới ⇒ không cần phiếu `WEB` (website đã in `tsumind.TsuFiles`, `tsumind/tsufiles`).

Nghiệm thu: `check-ma-goi.py` ĐẠT với bộ quy ước đã đồng bộ; `doi-ten-tsufiles.py --kiem` sạch; CI xanh.

## Phase DT3 - Danh tính chủ sở hữu + hạn chế tiếp cận mã nguồn (phiếu HD-0243, HD-0248; 23/12/2026) - XONG #405, #408

- [x] Đồng bộ bộ quy ước `v13.126.0`
- [x] `LICENSE`, `Authors`, trang Bản quyền chỉ ghi `TsuMIND`; giấy phép MIT và dòng bản quyền gốc Filee giữ nguyên
- [x] (23/12) Sau deploy: `quet-lien-ket-web.py files.tsumind.com` ĐẠT
- [x] (23/12, #408) Lệnh Scoop đổi sang `https://tsumind.com/git/scoop-bucket` (README, website, `check-dist.mjs`); production đã hiện lệnh mới, quét liên kết 14 trang ĐẠT

Nghiệm thu: CI xanh, trang production quét ĐẠT.

## Phase URL1 - Đường dẫn website tiếng Anh (phiếu HD-0245, `URL_AND_UI_TERMS.md`) - XONG #406, #409 (nhãn app ra cùng bản phát hành kế)

- [x] Đổi tên trang: `/download/`, `/docs/`, `/changelog/`, `/security/` (gộp `/bao-mat/` với `/security/` đang có), `/security/architecture/`, `/license/`, `/cli/`, `/feedback/`, `/formats/`; `/ung-ho/` 301 về `https://tsumind.com/ung-ho`
- [x] 301 vĩnh viễn thẳng tới đích cho mọi đường dẫn cũ, giữ chuỗi truy vấn, có test từng đường dẫn. `/phien-ban.json` và `/tai/<thẻ>/<tệp>` KHÔNG đổi: bản đã cài đọc trực tiếp, không theo chuyển hướng
- [x] Liên kết nội bộ, sitemap, canonical, JSON-LD, README, workflow đọc `/tai-ve/`, `tools/winget-manifest.py`
- [x] Liên kết trong app/Setup (`ForkDefaults.cs`, `SetupInfo.cs`, `vi.json`) đổi trên `main`, đi cùng bản phát hành kế
- [x] CI: `check-url-terms.py`, `npm run check:redirects` (bộ xử lý `_redirects` thật của wrangler); `tsumind.com` không có liên kết tới trang đã đổi nên không cần phiếu `WEB`
- [x] (23/12, #406: 20 đường dẫn cũ, 0 lỗi; 14 trang ĐẠT) Sau deploy: job deploy tự chạy `check-redirects.mjs` và `quet-lien-ket-web.py` trên production, phải xanh
- [x] (23/12) 11 nhãn trong `vi.json` theo `ui-terms.vi.json` ("Xóa"/"Hủy" thành "Xoá"/"Huỷ", "Tải xuống" thành "Tải về", "OK" thành "Xác nhận"), sửa cả câu có cùng từ, dòng lệnh và website; hộp chỉ báo tin dùng nút "Đóng". Cổng `check-url-terms.py --chuoi` chạy ở `security.yml`

Nghiệm thu: mọi đường dẫn cũ trả 301 đúng trang mới trên production, cổng `check-url-terms.py` đạt trong CI.

## Phase TG7 - PDF có lớp chữ sang Word trên mẫu 26/12/2026 (phiếu BG-0034) - XONG #423

Mẫu: 10 văn bản hành chính mới + `172-2026` ở `Downloads\test-tsufiles` (không commit). Cách đo và bẫy ở phiếu.

- [x] (26/12) Đo mốc trên `main`: số trang Word, chữ thu hồi, F1 nét mực từng tệp; bảng số ở dưới
- [x] (26/12) Sửa các lỗi đo được, test ở `PdfSignedLetterTests` (9 ca đỏ trên mã `main`, các ca còn lại canh cho mã mới không đi quá tay)
- [x] (26/12) PDF sang XLSX trên 5 tệp có bảng (`1084`, `702`, `233`, `1097`, `1541`): mọi ô khớp bản gốc. Sửa hai lỗi gặp khi đo: đơn giá `36.000` vào Excel thành số 36
      (dấu chấm nghìn bị đọc thành dấu thập phân), và ghi đè XLSX/ODS đã có thì báo lỗi "already exists"
- [x] (26/12) Ảnh chụp `.jpg` sang Word: chữ sửa được. Giới hạn: ảnh chụp màn hình lịch họp, chữ chỉ cao khoảng 4,5 pt nên Tesseract sai dấu lác đác; lưới kẻ nhạt
      không nhận đủ, vài cột dồn vào một ô
- [x] (26/12) Không thoái lui: 4 bản scan cũ vẫn 4/4, 7/7, 1/1, 76/76

Nghiệm thu: 11/11 tệp cùng số trang với bản gốc khi mở bằng Word, chữ thu hồi >= 0,99, không bảng nào mất hoặc sai ô; F1 không tệp nào giảm so với mốc.
Tệp nào không đạt thì ghi nguyên nhân đo được.

Kết quả 26/12 (trang gốc/trang Word; F1 nét mực trung bình các trang; thu hồi = phần chữ của trang gốc có trong kết quả):

| Mẫu | Trang trước | Trang sau | F1 trước | F1 sau | Thu hồi trước | Thu hồi sau |
| --- | --- | --- | --- | --- | --- | --- |
| 27574 | 1/1 | 1/1 | 0,698 | 0,784 | 0,993 | 1,000 |
| Thư mời | 2/3 | 2/2 | 0,513 | 0,944 | 0,997 | 1,000 |
| 1079 | 2/2 | 2/2 | 0,559 | 0,864 | 0,996 | 1,000 |
| 1098 | 2/2 | 2/2 | 0,674 | 0,978 | 0,997 | 1,000 |
| 1670 | 2/2 | 2/2 | 0,543 | 0,985 | 0,996 | 1,000 |
| 1084 | 3/3 | 3/3 | 0,610 | 0,940 | 0,998 | 1,000 |
| 702 | 3/4 | 3/3 | 0,152 | 0,891 | 0,994 | 0,999 |
| 233 | 4/4 | 4/4 | 0,512 | 0,817 | 0,995 | 1,000 |
| 1097 | 5/8 | 5/5 | 0,130 | 0,921 | 0,996 | 1,000 |
| 1541 | 6/6 | 6/6 | 0,704 | 0,964 | 0,998 | 1,000 |
| 172/2026 | 2/2 | 2/2 | 0,805 | 0,932 | 0,959 | 0,963 |

Đạt 11/11 về số trang, F1 và bảng. `172/2026` không đạt mốc thu hồi 0,99: chữ thiếu nằm trong khung "Người ký: ..." của chữ ký số có kèm hình, được giữ thành ảnh đúng vị trí
(khung có hình thì không đọc thành chữ; trường chỉ có chữ như số và ngày văn bản nay là chữ thật).

Nguyên nhân chính đã sửa: tài liệu dựng bằng Word cũ không nén dấu cách khi căn đều (nay ghi chế độ tương thích 14 khi đo thấy); số và ngày đóng dấu là trường ký; chú thích chân trang và
số trang là đoạn rời; khung bảng vẽ bằng nhiều mẩu ngắn; khoảng cách dọc tính từ khung chữ thay vì đường chân chữ; chân trang rỗng đẩy chữ trang đầu.

Tiếp theo là **R11 - bản phát hành kế** (#415, #419, #420, TG7): lập checklist theo mẫu R10; agent làm tới bản nháp đã kiểm, 👤 ký và Publish.

## Phase PS1 - PDF lồng quá sâu không còn tắt được ứng dụng (lập 26/12/2026)

PDFsharp đọc mảng và từ điển bằng đệ quy không trần: tệp dựng cố ý làm tràn ngăn xếp, tắt cả tiến trình, `catch` không bắt được. TG7 đã tránh ở `PdfStampedText`; các đường khác còn nguyên.

Đã khảo sát (26/12): mọi đường mở tệp của người dùng qua `PdfSharpConverter.OpenTolerant` (gồm bản đã vá của `PdfRepair`), trừ `XPdfForm` ở `PdfSheets.Write` (mở lại đúng tệp vừa qua `Open`).
`TesseractConverter` dòng 345 chỉ mở PDF do Tesseract vừa tạo. `PdfContentNesting` đã có bộ đếm độ sâu nhưng cho nội dung trang, không cho cấu trúc tệp.

- [x] (26/12) Cách chặn: `PdfSharpGuard` cho chính bộ phân tích của PDFsharp đọc thử trên luồng ngăn xếp 64 MB, đo ngăn xếp ở mỗi byte đọc (kể cả trong luồng đối tượng nén), quá 256 KB thì
      từ chối; sau đó duyệt không đệ quy: đối tượng lồng tối đa 256 cấp, cây trang tối đa 256 tầng. Không tự viết bộ tách cú pháp nên không lệch cách hiểu với PDFsharp, chạy cả với tệp mã
      hoá mật khẩu rỗng. Đổi lại dùng thành phần nội bộ của PDFsharp 6.2.4 qua reflection: nâng phiên bản mà đổi tên thì `PdfSharpGuardTests` đỏ
- [x] (26/12) Tìm thêm ba lối ngoài mảng và từ điển: cây trang tự trỏ vào mình, chuỗi `/Length` gián tiếp (cả hai tắt tiến trình), cây trang nhân đôi mỗi tầng (chạy chưa xong sau 15 giây)
- [x] (26/12) Chi phí tuyến tính vì chỉ đọc thêm một lượt. 23 PDF thật, 46 lượt mở: thêm trung bình khoảng 9 ms, nhiều nhất 33 ms; không từ chối nhầm lượt nào
- [x] (26/12) Test: 14 tệp bẫy × mở đọc, mở sửa, ghép, nhiều trang một tờ, bỏ trang trắng, giữ nguyên bố cục; ngưỡng 256/257/600...5.000 cấp; tệp có mật khẩu chủ. Test quét mã nguồn giữ mọi chỗ mở PDF
      (nén, OCR, trích trang cho Draw) đi qua lớp chặn
- [x] (26/12) Rà độc lập lượt 1: KHÔNG ĐẠT, ba đường lách chạy thật làm sập tiến trình, đã sửa và có test trên ngăn xếp 1,5 MB: `/Length` của luồng nén nằm trong luồng nén khác (nay gắn bộ đo
      ngay lúc tra đối tượng); chuỗi `/Length` 50-300 mắt xích kết thúc bằng lỗi (nay mở thật cũng trên ngăn xếp lớn); `/Root` của trailer cũ thay `/Root` mới (nay kiểm mọi trailer). Sửa kèm
      `/Prev` tự trỏ làm đọc mãi không dừng
- [x] (26/12) Rà độc lập lượt 2: ĐẠT, chạy lại mọi tệp bẫy. Gộp ở #429
- Ghi chú (không chặn): số mục cây trang cộng dồn qua danh mục của mọi trailer; tệp hàng chục nghìn trang mà mỗi lần cập nhật lại tạo danh mục số mới có thể bị từ chối nhầm. Chưa gặp tệp thật nào.

Nghiệm thu: các tệp trên báo lỗi đọc được, tiến trình không tắt; rà độc lập ĐẠT.

## Phase TG8a - Tối giản: thư viện cố định, 4 trang (chủ dự án chốt 27/12/2026, [ADR-0014](adr/0014-chi-chuyen-doi-word-excel-pdf-anh.md))

- [x] (27/12) Core: thư viện chỉ còn 5 preset dựng sẵn và 5 vòng chọn, không đọc hay ghi `presets.json`, `profiles.json`; bỏ mã di trú thư viện. Mật khẩu PDF dạng chữ
      thường của bản tới 26.12.1601 được gỡ khỏi `presets.json` khi nâng cấp
- [x] (27/12) Lược đồ 91: thư mục theo dõi dùng preset đã bỏ thì tắt, chờ chọn lại; giao diện, vòng tròn, lĩnh vực về mặc định vì không còn trang để đổi
- [x] (27/12) Ảnh sang Word luôn nhận dạng chữ; đường nhận dạng sang Excel đã nối, chất lượng đo ở TG8d
- [x] (27/12) Cửa sổ chính còn Trang chủ, Cài đặt, Công cụ chuyển đổi, Giới thiệu; Cài đặt có chọn Sáng, Tối, Theo hệ thống và phần Theo dõi thư mục
- [x] (27/12) Bỏ trang Phím tắt, Thanh công cụ, Preset, Lĩnh vực, Chia sẻ, Giao diện; làm luôn phần cửa sổ công cụ của TG8b vì chúng ghi vào thư viện cũ: cắt video, cắt, che, chú
      thích, nền, sửa ảnh, metadata, sửa trang PDF, in bảng tính, sửa preset và nhóm, chọn trang, đổi tên hàng loạt

Nghiệm thu: build 0 cảnh báo; test Core, App, Cli xanh; `dotnet format`, i18n, `doi-ten --kiem`, CI xanh.

## Phase TG8b - Xoá chia sẻ, tải từ trình duyệt, mã công cụ còn lại

- [x] (29/12) Core: bỏ loại công cụ, chép hoặc chuyển vào thư mục, hỏi nơi lưu, hỏi trang PDF, `AnnotateTool`, `BackgroundTool`, `ImageEditTool`, `MetadataTool`.
      Lịch sử của bản cũ có các loại này đọc thành loại không rõ, không chạy lại. Phép tính engine còn gọi (`HideTool`, `ClipTool`, tuỳ chọn ảnh và media) xoá cùng engine ở TG8c
- [x] (27/12) Xoá máy chủ chia sẻ ở Core, lệnh `share`, nút Lotus Share, tải từ trình duyệt; `network-egress.json` không còn ngoại lệ E5 và mạng nội bộ, đóng ADR-0009 và phiếu NB1R.
      Kéo ảnh từ trình duyệt vẫn chạy khi trình duyệt đưa sẵn tệp hoặc điểm ảnh
- [x] (29/12) Gỡ trang chiếu "Có gì mới" 2.0.0 và 2.3.0 (cửa sổ, liên kết ở Giới thiệu, thẻ tiến trình của bộ cài): chúng giới thiệu các tính năng đã bỏ.
      Giữ cờ `--whats-new` vì bộ cài và trình cập nhật dùng nó để mở lại ứng dụng
- [x] (29/12) Dòng lệnh: `--to` chỉ nhận docx, xlsx, pdf; `formats` chỉ nêu ba đích đó; `--zip` và `share` báo đã bỏ; khoá JSON giữ nguyên
- [x] (29/12) Vòng chọn một mặt: bỏ mặt sau, vòng nhóm, chế độ chỉnh sửa, phím và con lăn lật. Móc toàn cục thôi nghe con lăn; trên macOS vòng chọn thôi giành bàn phím.
      Preset nhóm còn trong lịch sử của bản cũ đọc thành loại không rõ, không chạy được
- [x] (27/12) Cử chỉ và ứng dụng loại trừ đặt từ bản cũ: giữ nguyên, Cài đặt hiện mục "Cách mở vòng tròn" kèm nút Đưa về mặc định, chỉ khi khác mặc định
- [x] (27/12) Thử lại từ lịch sử: từ chối đích ngoài Word, Excel, PDF; gỡ ngoại lệ `RenderTests.cs` thừa trong `.tsuguard.toml`

## Phase TG8c - Xoá engine và định dạng ngoài phạm vi

- [x] `FormatRegistry` chỉ còn định dạng ở ADR-0014 mục 2.1 và 2.2; định dạng trung gian dùng nội bộ không hiện cho người dùng
- [x] (29/12) Phần 1: xoá email (EML, MSG, MHTML), chữ ký P7M, dữ liệu (JSON, YAML, TOML, XML, vCard, HAR, ICS), bản đồ và danh sách lĩnh vực;
      bỏ gói MimeKitLite, MsgReader, YamlDotNet, Tomlyn
- [x] (29/12) Phần 2: xoá video, âm thanh, phụ đề, công cụ Siêu dữ liệu, ghi HEIC; bỏ FFmpeg, ExifTool và job CI `metadata (linux-x64)`. Đọc HEIC giữ nguyên, có test mẫu.
      Cài đặt cũ có các engine này được dọn ở schema 92
- [x] (30/12) Phần 3: xoá tệp nén, CAD, sách điện tử, đồ hoạ vector (SVG, DXF, PLT, tô nét) và nhận thư mục trên vòng chọn; bỏ gói ACadSharp,
      Svg.Skia. 7-Zip còn trong gói, chỉ để mở bộ cài Tesseract
      Khoảng trống test chấp nhận tới phần 4: ảnh PSD/XCF nhiều lớp, RAW, JPEG XL, netpbm (các định dạng này bị bỏ hẳn ở phần 4)
- [x] Xoá engine CAD, bản đồ, sách, phụ đề, media, nén, email, chữ ký P7M, dữ liệu, metadata, vector cùng test, gói NuGet, FFmpeg và ExifTool
- [x] (30/12) Phần 4a: xoá định dạng tài liệu ngoài phạm vi (văn bản thuần, Markdown, HTML, PowerPoint, OpenDocument, CSV, biến thể Office có macro và mẫu)
      cùng trình đọc, trình ghi và test; bỏ gói AngleSharp
- [x] (30/12) Phần 4b: xoá chuyển ảnh sang ảnh, PDF sang ảnh, ghép ảnh và mọi định dạng ảnh ngoài JPG, PNG, TIFF, BMP, WEBP, HEIC, GIF
      (ICO, AVIF, JPEG XL, JPEG 2000, PSD, RAW, JPEG XR...) cùng tuỳ chọn, trình đọc, trình ghi và test
- [x] (30/12) Phần 4c: xoá tuỳ chọn PDF không vòng chọn nào dùng (nén, xoay, nhiều trang một tờ, chữ mờ, số trang, mật khẩu, tách trang, PDF/A)
      cùng mã, test, tuỳ chọn dòng lệnh `--pages`; bỏ gói `Avalonia.Controls.ColorPicker` và tham chiếu trực tiếp `HarfBuzzSharp`.
      Nợ sang TG8e: tuỳ chọn `ReplaceOriginal` không còn nơi nào bật, xoá cùng mã và test
- [x] Trang Công cụ chuyển đổi chỉ còn LibreOffice và Tesseract, bỏ danh sách xếp thứ tự bộ xử lý
- [x] Đo trước và sau: dòng mã, kích thước gói, thời gian CI; bộ mẫu PDF, scan, Word, Excel cho kết quả không đổi
      Trước (main `ffeddcbf`): 190.273 dòng C# (Engines 70.005, test Engines 45.602); bản 26.12.2602 Setup 107,8 MB, Portable 119,2 MB;
      CI: build-core 604 giây, ui-tests 139-277 giây, format 236 giây, metadata 118 giây. Bộ mẫu 28 tệp đã đo bản trước
      Sau (30/12, PR #463): 115.276 dòng C#, giảm 39% (Engines 29.222, test Engines 19.409); Portable ước tính 101 MB (ghép từ bản dựng trên máy),
      Setup chưa đo, đo lại ở bản nháp phát hành (TG8e); CI: build-core 466 giây, ui-tests 161-215 giây, format 95 giây, không còn job metadata.
      Bộ mẫu trên Windows giống 28/28 tệp (gồm 6 lỗi "không có bảng" như trước), 193 giây so với 196

## Phase TG8d - Scan và ảnh sang Excel

- [x] (30/12) PDF có chữ kèm trang trống sang Word: trang trống đang thành một ảnh trắng cả trang, nên bỏ
- [x] (31/12) Đo và chỉnh bảng dựng từ PDF scan và ảnh trên bộ mẫu scan
      Ảnh lịch họp: đủ 13 cột x 9 hàng (trước 6 cột). 30 (76 trang): 22 bảng; 30d: 8 bảng; y1: 32 x 3. 49/2026 và 64-l không có bảng nào trên trang, báo
      "không có bảng" là đúng. Dấu của chữ bị đọc thành dòng riêng (`À`, `.Ẳ`) nay bị bỏ: 6 ô ở 30d, 8 ô ở 30, số bảng và số ô không đổi.
      Còn sót: vài dấu lẻ (`Ñ` ở một ô), lỗi đọc chữ của Tesseract ở bản scan mờ ("Gôm", "điệm"). Scan sang Word (113, 64-l, y1): chữ, bảng, ô, hình không đổi

## Phase TG8e - Tài liệu, website, phát hành

- [x] (31/12, #471) README, website, ảnh chụp, hồ sơ cửa hàng, ghi chú phát hành nêu rõ phần đã bỏ; phiếu `WEB-0062`
      Chỗ còn nêu định dạng đã bỏ: `README.md`, `website/src/pages/` (`cli`, `docs`, `privacy`, `terms`, `index`, `formats`), `skills/tsufiles/SKILL.md`,
      `tools/signpath/don.json`, `.github/ISSUE_TEMPLATE/format_request.yml`
- [x] (31/12) HD-0322: trước khi phát hành, nâng SHA ghim `virustotal.yml` trong `release.yml` từ `4c8e4229` (#24, đã ghim) lên
      `f212c03f972438a69f58081ec6ffa16956ce7ecd` (`tsumind-org/.github` #25); đọc diff trước khi nâng
- [x] (31/12) Bản FFmpeg, ExifTool mà người dùng đã tải ở bản cũ còn chiếm đĩa: ứng dụng tự xoá khi mở (`EngineInstaller.RemoveRetired`),
      chỉ các thư mục có tên trong `RetiredComponents` và mô hình phóng ảnh `upscale-models` (tới 274 MB), trong thư mục engine do TsuFiles tải
- [x] (31/12) Xoá tuỳ chọn `ReplaceOriginal` cùng mã và test (nợ TG8c, không còn nơi nào bật)
- [x] (31/12) Đo ở bản nháp `v26.12.3101`: Setup 107,8 còn 90,8 MB, Portable 119,2 còn 104,6 MB (nợ TG8c)
- [x] (31/12) Bản 26.12.3101 (BuildNumber 12, mức `recommended`; mức này chỉ đổi nhãn, `ManifestGate.Decide` vẫn khoá mọi bản cũ
      hơn bản kê, nên người dùng bản cũ đều phải cập nhật):
  - [x] (31/12) PR chuẩn bị (#470: phiên bản, CHANGELOG), rà độc lập
  - [x] (31/12) Thẻ `v26.12.3101` ra bản nháp: đủ 9 tệp, băm khớp, `gh attestation verify`, VirusTotal 0 cờ, 11/11 mẫu PDF sang Word rồi PDF
        đúng số trang bằng bản di động, cài thử nâng cấp từ 26.12.2602 (dựng lại từ đúng commit của thẻ) đạt (run 52828751819)
  - [x] (31/12) 👤 ký 2 tệp SHA256SUMS và Publish; agent kiểm chữ ký 2/2 hợp lệ theo khoá chính
  - [x] (31/12) Website #471, `phien-ban.json` #473, Scoop (scoop-bucket#96), bản kê `github` và `scoop`, `/download/` đều hiện 26.12.3101; thử thật
        từ 26.12.2602 qua modal bắt buộc ĐẠT (run 52867410126)

## Phase TV1 - Trang Tải về theo thiết bị (HD-0290, `PACKAGING.md` 8.2)

- [x] Một nút chính theo máy kèm phiên bản, dung lượng, 3 bước cài; phần còn lại trong `<details>`, neo cũ (`#kiem-tra`, `#cai-bang-lenh`...) tự mở.
- [x] Trang chủ và `/download/` dùng chung `website/public/thiet-bi.js`; bài thử 30 ca chạy trong `npm run build` nên CI luôn chạy.
- [x] Thử trình duyệt thật: Windows, Android, máy lạ, tắt JavaScript, khổ 320 và 1280 không tràn ngang; các cổng a11y, theme, redirects, perf đạt.
- [x] (31/12) Gộp #476, deploy xong; thử trình duyệt trên `files.tsumind.com` (trang chủ, `/download/`, neo `#kiem-tra`, thẻ chọn máy): 20/20 ca đúng, không tràn ngang.

Điểm 6 đến 9 của mục 8.2 về Android (QR, APK, mở trong Zalo) không áp dụng: chưa có bản điện thoại để tải.

## Phase chờ bên ngoài (giữ ở TM7b)

- TM7XR: đồng bộ bộ quy ước v10.10.0 khi `tsumind-standards` có tag.
- B9: **XONG 01/12** - PR #160 gộp (EcosystemDomain = tsumind.com); website deploy lại qua phiên điều phối.

## Kế hoạch huy hiệu

> Chuẩn: bộ quy ước `docs/CERTIFICATION.md` (ADR-0012, v13.2.0; phiếu `logs/handover/20261203-HH1-tsufiles_ke-hoach-huy-hieu.md`).
> Loại sản phẩm: website `files.tsumind.com` + app Windows ⇒ C1-C7, C9; không Android (C8). Linux/macOS DỪNG (ADR-0008) ⇒ không lập hồ sơ
> mới cho hai nền tảng này. Nguyên tắc chi phí 0 (👤 chốt 03/12/2026): chương trình có phí ⇒ không áp dụng. Mục lục hồ sơ: `docs/certification/README.md`. Rà lại 03/12/2026.

| Mã | Huy hiệu | Trạng thái | Hồ sơ | Hạn | Người làm |
| --- | --- | --- | --- | --- | --- |
| C1 | OpenSSF Best Practices | đạt passing 100% (16719), silver 13% ⇒ silver; `homepage_url` sửa sang `files.tsumind.com` 03/12 | `docs/best-practices.md` + `.json` | silver 31/03/2027 | agent (👤 đăng nhập) |
| C2 | OpenSSF Scorecard | đạt 7.7 (03/12); Fuzzing/Maintained có lý do `THREAT_MODEL.md` 6.1; Branch-Protection chờ ruleset ADR-0011 | `.github/workflows/scorecard.yml` | giữ >= 7 | agent |
| C3 | Chứng thực bản phát hành (provenance + SBOM) | đã có trong `release.yml` (`attest-build-provenance`, `attest-sbom`); kiểm `gh attestation verify` ở bản phát hành kế | `docs/vi/PHAT-HANH.md` | bản phát hành kế | agent (CI) |
| C4 | Microsoft Store (Partner Center + IARC) | chưa nộp - đã có tài khoản Partner Center chung cả hệ, 0 đồng (24/12, KN-0074), không mở thêm; MSIX dùng `Publisher` ghi ở phiếu KN-0074, `Identity Name` do Partner Center cấp, chỉ giữ tên khi sắp nộp (hết hiệu lực sau 3 tháng). Sau khi Windows đạt cổng ADR-0009 2.3 | `docs/certification/microsoft-store.md` (lập khi soạn) | sau winget | agent soạn/điền, 👤 nộp |
| C5 | winget / Scoop | Scoop đạt (`tsumind-org/scoop-bucket`, gói `tsudev-files`); winget chưa có trong `winget-pkgs` - chờ 👤 `WINGET_TOKEN` | `docs/ARCHITECTURE.md` (thứ tự nền tảng), repo `tsumind-org/scoop-bucket` | bản phát hành kế | agent (CI) |
| C6 | Ký mã Windows (chỉ SignPath Foundation, `CERTIFICATION.md` 2.1) | chưa đủ điều kiện (đo 01/12: 1/6) | phiếu `20261125-02` mục 5 | đo lại đầu 01/2027 | 👤 |
| C7 | Microsoft WDSI báo nhầm | đạt 0/74 bản 2.4.1-vn.1 (25/11); quét mỗi bản qua job `virustotal` | `docs/store/antivirus.md` | mỗi bản | agent (👤 đăng nhập) |
| C8 | Google Play | không áp dụng: không có kế hoạch Android (`docs/ARCHITECTURE.md`) | - | - | - |
| C9 | Google Search Console + Bing Webmaster | chưa - 👤 chốt 03/12: xác minh một lần mức tên miền `tsumind.com` cho cả hệ (phiên điều phối, phiếu tsumind-standards HD4); ưu tiên sản phẩm hiện ra khi tìm kiếm. Repo đã có `sitemap.xml`, `robots.txt`, JSON-LD `SoftwareApplication` | `docs/certification/README.md` | chờ điều phối | điều phối + agent theo dõi lập chỉ mục |
| C10 | Nhãn hiệu (Cục SHTT) | không áp dụng: có phí (nguyên tắc chi phí 0, 👤 chốt 03/12/2026); dùng ™ | - | - | - |
| C11 | Quyền tác giả phần mềm | không áp dụng: có phí (nguyên tắc chi phí 0, 👤 chốt 03/12/2026); bảo vệ bằng `LICENSE` + thông báo bản quyền | - | - | - |

- [x] Lập kế hoạch + rà hồ sơ C1 (03/12/2026, phiếu HH1)
- [x] (16/12, #338) C1 silver: soạn 43 câu trả lời vào `docs/best-practices.json`; độ phủ cả sản phẩm 83,1%, đo hằng tuần (`do-phu.yml`)
- [ ] C1 silver, còn mở trước khi nộp (bảng ở `docs/best-practices.md`):
  - [x] (16/12) Mật khẩu mở PDF trong cấu hình sẵn: mã hoá bằng DPAPI theo người dùng, chuyển đổi tệp cài đặt cũ, có test (`crypto_credential_agility`); ghi ghi chú phát hành ở bản kế
  - [x] (17/12, #366) Chạy test menu Explorer (C) dưới AddressSanitizer (`dynamic_analysis_unsafe`): `build/test-explorer-menu-asan.ps1` + `tests/TsuFiles.ExplorerMenu.Asan`, bước trong job `build-core` (MSVC `/fsanitize=address`; tự kiểm bằng một lần tràn có chủ ý; CI xanh)
  - [x] (26/12, #420) `build_repeatable`: CI dựng cùng commit trên hai máy riêng bằng `build-installer.ps1` và so băm, 336/336 tệp giống; giờ đóng gói trong MSIX đặt cố định. Câu trả lời
        Met đã soạn ở `best-practices.json`, nộp cùng đợt silver. Số đo trước đó: (17/12) đã bật `ContinuousIntegrationBuild` trên CI + ghi điều kiện cùng thư mục ở PHAT-HANH.md; `DebugType=embedded` cũng không bỏ được đường dẫn PDB. Đo 16/12 (commit 8e1226e9, publish win-x64 R2R từ Linux, hai thư mục
        khác tên): không cờ ⇒ 7 DLL + PDB của TsuFiles khác; `-p:ContinuousIntegrationBuild=true` ⇒ 292/294 tệp giống từng byte, chỉ
        `TsuFiles.dll` (app, qua trình biên dịch XAML Avalonia) + `TsuFiles.pdb` khác, DLL app chứa đường dẫn PDB tuyệt đối. Việc kế: dựng
        lại ở hai thư mục CÙNG độ dài để tách lỗi đường dẫn khỏi lỗi tất định của Avalonia; đặt `ContinuousIntegrationBuild` cho bản phát hành
        17/12 đo lại (commit 42aed936, `ContinuousIntegrationBuild=true`): cùng thư mục thì 294/294 tệp giống từng byte (kể cả PDB); khác thư mục (cùng độ dài tên) chỉ
        `TsuFiles.dll` lệch 53 byte = đường dẫn PDB mà bước biên dịch XAML của Avalonia ghi lại sau Roslyn (`PathMap` đặt đúng nhưng không tới được, đã thử và gỡ) + `TsuFiles.pdb`. Việc kế: tìm
        cách bỏ/ánh xạ đường dẫn ở bước XAML (hoặc chốt đường dẫn dựng cố định ở CI rồi ghi rõ) trước khi trả lời Met
  - [x] (16/12) `build/build-explorer-menu.ps1` nhận `CFLAGS`/`LDFLAGS` (`build_standard_variables`)
  - [x] (16/12) Thêm mục lập luận nguyên tắc thiết kế an toàn vào THREAT_MODEL (`assurance_case`, mục 7)
  - [ ] 👤 Người thứ hai giữ quyền tổ chức GitHub, tên miền, khoá ký (`access_continuity`)
- [x] Advisory LO-0040 + SEC-GO: đã công bố trong GHSA-qpqg-8mqx-h6hr; chuyển vào Phase SEC-UP (chờ vá xong mới công bố)
- [x] Sync bộ quy ước `13.2.0` khi phát hành (phiếu HH1 mục 2.4) - nay 13.98.1
