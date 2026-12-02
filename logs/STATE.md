# STATE.md - Trạng thái project TsuFiles (repo tsumind-org/tsufiles)

> **Phiên kế tiếp (phiếu toàn hệ 20261117-P2):** đọc `~/projects/logs/handover/20261117-P2_ke-hoach-phan-phoi-tin-cay-da-nen-tang.md` hàng 4 (`tsufiles`) ở mục 3
> + `.standards/docs/DISTRIBUTION_TRUST.md` (chuẩn v3.7.0) + `.standards/docs/VERSIONING.md` mục 2. Khuôn thẻ/tên tệp mới chỉ áp
> cho bản phát hành KẾ TIẾP, đọc mục 2.4 (updater đã cài) trước khi đổi.

> Agent đọc file này ở đầu mỗi phiên và cập nhật ở cuối mỗi phiên.
> Quy trình: `.standards/docs/AGENT_PROTOCOL.md`.

## Hàng đợi task (làm từ trên xuống)

- [x] 02/12: Phase VP1 ĐÓNG - bộ lọc COM bận cho Microsoft Office (Excel 8/10 tệp thật, 2 tệp còn lại chậm thật: nhường
      đường), sự kiện JSON báo đúng lỗi engine khi không còn đường. Đề xuất Phase sau ghi cuối Phase VP1 trong PLAN.
- [x] 02/12: Phase NN1 (PLAN) - bộ quy ước v11.1.0; phiếu NN1 (ARCHITECTURE "Nền tảng theo giai đoạn" + "Website sản
      phẩm", AGENTS B.1), DL1 (không định danh thư mục dữ liệu nào đổi so với 2.4.1-vn.1), TK1-ADR3 (tầng token, script deploy
      đọc tầng 1, job deploy tầng 0) đã điền kết quả. Khoảng trống thành Phase NN1-B (5.2) và NN1-W (website 5.1).
- [x] 02/12: TK1 tầng 1 - token `cloudflare-tsumind-workers.env` (chủ dự án tạo): `--kiem` đạt, deploy thật Worker `d021ce64`,
      hai host 200. Environment `production` (chỉ `main`) đã tạo; secret `CLOUDFLARE_ACCOUNT_ID` đã đặt (phiên điều phối).
- [x] 02/12: TK1 tầng 0 - chủ dự án nhập token CI `tsufiles-ci-20261202` vào Environment `production`; lần chạy Website
      46836193779 (workflow_dispatch trên `main`): job "Deploy production" deploy thật Worker `3da71c75`, `files.tsumind.com`
      và `files.tsudev.com` trả 200. Phase NN1 XONG, phiếu TK1-ADR3 đóng.
- [ ] 👤 Ghi sổ hạn token CI `tsufiles-ci-20261202` (cần ngày hết hạn; lệnh `so-han.py them` bị luật quyền chặn với agent ⇒
      chủ dự án tự chạy `! python3 ~/.claude/hooks/so-han.py them ...` rồi `so-han.py ics <tệp>`).
- [x] 02/12: ĐÃ GỘP #174 (Phase NN1: bộ quy ước v11.1.1, NN1/DL1/TK1-ADR3) và #176 (job "Deploy production" tầng 0;
      #175 tạo nhầm bằng tài khoản người duyệt khi nó đang active - đã đóng). Nhật ký duyệt (ADR-0005): #176 Approve bằng
      `nguyentrangtinhsu` theo uỷ quyền trực tiếp chủ dự án, TRƯỚC rào chắn ADR-0005 - ngoại lệ đã ghi trong phiếu AM3
      (`~/projects/logs/handover/20261202-AM3_*`); từ nay PR chạm workflow deploy chờ chủ dự án.
- [x] 02/12: TMP1 - dọn scratchpad các phiên tsufiles đã đóng + `/tmp/filee-engine-tests` (~580 MB). Bộ quy ước v11.3.0
      (ADR-0005; `kiem-tai-khoan-may.sh` ở repo bộ quy ước, không nằm trong `.standards/`).
- [ ] ⚡ TIẾP THEO: Phase NN1-B (bắt đầu bằng đo cảnh báo .NET / THREAT_MODEL) hoặc NN1-W, theo `docs/PLAN.md`.
- [x] 01/12: XK1 + XK2 ĐÓNG - hai khoá (cùng khoá) mã hoá lại bằng passphrase mới; `.enc.pem` trên OneDrive, passphrase
      trong trình quản lý mật khẩu (hai nơi); tệp passphrase giữ trên máy 600/700, `sign-checksums-vn.sh` tự nạp + kiểm quyền.
- [x] 01/12: gộp #165 (mã hoá khoá chính), #163 (Dependabot website, bản vá/minor), #164 (codeql-action 4.39.5, SHA
      915412ff khớp thẻ chính thức) theo uỷ quyền chủ dự án. Phiếu toàn hệ MH1 (mã hoá bí mật lúc lưu trữ) đã ghi vào
      `~/projects/tsudev/logs/handover/20261201-MH1_*.md` và nhắn phiên điều phối projects-40 để phát cho mọi repo.
- [x] 01/12: mã hoá khoá chính (cùng khoá, khoá công khai không đổi; ký thử sh + .NET đạt; bản rõ đã `shred -u`).
- [x] 01/12: TM7XR ĐÓNG - đồng bộ bộ quy ước v10.10.0 (check-naming hết fail-open: OK, không cảnh báo; không đổi chuỗi/tên job).
- [x] 01/12: MH1 ĐÓNG - phiếu con (phiên điều phối đặt) xong qua #169: settings/presets/profiles/history.json quyền 600,
      thư mục dữ liệu 700 trên Linux/macOS (tệp 644 bản cũ về 600 ở lần lưu kế), có test; đã báo projects-40 đánh tracker.
- [x] 01/12: ĐÃ GỘP #167 (XK1/XK2, script ký tự nạp passphrase), #168 (bộ quy ước v10.10.0, TM7XR), #169 (MH1).
- [x] 01/12: Phase VP1 (PLAN) - rà định dạng PDF↔Word/Excel bằng Word thật: đường kẻ PDF→Word đã giữ trên `main` (2.4.1 mất,
      cần phát hành); sửa PDF phông không nhúng (sang Excel nhận bảng) + chữ hai bên đường kẻ dọc tách hộp (nhánh
      `fix/pdf-word-tach-o-bang`); làm sạch worktree/nhánh cục bộ. Chủ dự án đã xoá 77 nhánh xa đã gộp + bật tự xoá nhánh khi gộp (01/12). Còn 👤: Excel COM trên máy thử.
- [ ] Lỗi môi trường đã biết (không do mã): `AnnotationTests.A_pen_line_text...` đỏ cục bộ cả trên `main` (thiếu phông Hàn
      trên WSL sau TG1); `ArchiveTests.Combine...` đỏ khi /tmp (tmpfs) còn < 100 MB.
- [x] 01/12 (uỷ quyền làm tới hết): ĐÃ GỘP #157 (PLAN UQ), #159 (UQ2: repo `tsumind-org/tsufiles-assets` 3 Release bất biến,
      bỏ dl.filee.sh + bước gương R2 upstream), #158 (UQ1: bỏ HWP/HWPX, schema 82), #161 (UQ3: vòng khoá + khoá dự phòng
      mã hoá), #160 (B9: tsumind.com). Đóng #42, #44 (lỗi thời). Duyệt code owner bằng `nguyentrangtinhsu` (chủ dự án đăng nhập
      gh trên máy, uỷ quyền 01/12) - không sửa ruleset/CODEOWNERS/team. Tự merge theo ADR-0002/ADR-0007 - mọi check xanh.
- [x] 01/12 (phiên tsufiles-7b): ĐÃ GỘP #152 (CODEOWNERS → team), #155 (ADR-0007: code owner chỉ vùng nhạy cảm; agent
      tự gộp PR của phiên khi check xanh, không `--admin`), #145 (TG1 G3b, schema 81), #156 (TMD1), #138 (Dependabot,
      lock NuGet sinh lại sau #145). PR tài khoản ngoài máy: thống kê + xin ý kiến chủ dự án (bộ nhớ agent).
- [x] (xong qua #158 UQ1) rebase nhánh cục bộ `feat/tg1-g3a2-bo-hwp` (worktree `../tsufiles-g3b`, TG1 G3a, schema 82, CHƯA đẩy)
      lên `main` sau #145, chạy cổng kiểm, mở PR.
- [x] (THAY BỞI TK1-ADR3 02/12: deploy tầng 1 `tools/deploy-website.sh` + tầng 0 CI; không nhắn điều phối deploy hộ nữa) **TMD1** (phiếu `20261201-TMD1`; chủ dự án chốt (a) 01/12): repo KHÔNG có token Cloudflare; phiên điều phối gắn
      `files.tsumind.com` + deploy hộ website bằng token điều phối (`TSUFILES_CF_ENV=... tools/deploy-website.sh`). Việc
      agent: #156 ĐÃ GỘP + đã nhắn điều phối (tsuswico-30); host mới 200 ⇒ làm B9. Mỗi lần cần deploy website: nhắn phiên điều phối.
- [ ] GH1 (30/11, phiếu `logs/handover/20261127-GH1_*.md` mục 4): CI `main` chập chờn đã sửa (#150), Dependabot #136/#137 gộp. Còn: **#138** xanh nhưng chờ duyệt code owner; **#152** CODEOWNERS → `@tsumind-org/chu-so-huu` (👤 duyệt, gộp trước rồi #138). B11 CHANGELOG #151 đã gộp.
- [ ] ⚡⚡⚡⚡⚡⚡ TIẾP THEO (30/11/2026): **TM7 đổi tên TsuMIND** - `docs/PLAN.md` + phiếu
      `logs/handover/20261130-TM7_doi-ten-tsudev-tsumind.md` mục 7. Xong: B11 (#147 đã gộp), TM7a (#148 đã gộp), TM7c
      (B8 định danh app + di trú, PR nhánh `chore/tm7c-dinh-danh-app`). Kế: **Phase TM7b** khi
      `curl -sI https://files.tsumind.com` và `https://tsumind.com` trả 200 (đo 30/11 tối và 01/12 00:15: chưa phân giải DNS, mã 000 cả hai).
      Máy mới: .NET SDK ở `~/.dotnet` (chưa vào PATH - chạy `export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH`).
- [x] 🔐 Phiếu XK1 `logs/handover/20261126-XK1_xoay-virustotal-api-key.md` ĐÓNG 26/11 (chấp nhận rủi ro: VirusTotal gói miễn phí, không tạo lại khoá). KHÔNG nhắc nữa; mở phiếu mới chỉ khi đổi tài khoản hoặc thấy lạm dụng hạn mức.
- [ ] ⚡⚡⚡⚡⚡ TIẾP THEO: phiếu **`logs/handover/20261127-01_ban-giao-mac0.md`** (prompt phiên kế ở mục 5): ưu tiên 👤
      **Windows 10/11 + Microsoft Office + tệp scan** (OCR mặc định `vie`, đo PowerPoint qua Office), rồi TG1 G3a.
      Trước bản phát hành kế: `homebrew-tap` phải đóng băng cask (phiếu `20261127-MAC0` ở repo đó).
- [x] MAC0 (27/11): tạm dừng CHỈ macOS đến Q1/2027 ([ADR-0005](../docs/adr/0005-tam-dung-phat-hanh-macos.md)); CI/release
      chỉ còn Windows + Linux. ADR tinh gọn của TG1 G6 đánh số 0006.
- [x] LG4 tsufiles (26/11): `.standards` v8.2.0, "Có gì mới" không tự bật, gỡ thẻ xin gắn sao, mục Tài khoản thụ động.
- [ ] ⚡⚡⚡ INT1 đợt 2: cổng phiên bản theo bản kê chung + modal khoá (CHỜ phiếu toàn hệ `20261127-CN1` mục 3.3 tách
      nền tảng, nếu không sẽ khoá macOS 2.4.1).
- [ ] ⚡⚡⚡ TIẾP THEO: phiếu `logs/handover/20261125-02_ban-giao-std50-pr2-ui2-signpath.md` mục 2: UI2 phần B khi
      tsudev-standards có bảng màu Sáng dịu; PRO1/PRO2 + QR4 khi có thư viện `TsuSync`; SignPath nộp khi đạt >= 4/6
      (đo 25/11: 1/6). 👤: secret `VT_API_KEY` (GitHub Actions, không phải Render - phiếu mục 3), ĐỔI khóa VirusTotal.
- [ ] 📅 **Đầu tháng 01/2027**: đo lại ngưỡng SignPath theo phiếu `20261125-02` **mục 5** (lệnh đo dùng `tsumind-org/tsufiles`).
      Đo 01/12/2026: **1/6** (chỉ Scorecard 7.2 + Best Practices passing; 1.540 lượt tải) - KHÔNG nộp; đã ghi phiếu SEC2 + phiếu toàn hệ `20261113-02` mục 7.
- [ ] ⚡⚡ TIẾP THEO: phiếu `logs/handover/20261119-02_ban-giao-tc1-ten-goi-rieng.md` mục 2. TC1 việc B (nút "Gửi bằng
      Lotus Share", #119) ĐÃ GỘP 19/11 → 👤 thử thật trên Windows (cài cả hai). T3 (ngôn ngữ + giao diện theo hệ thống):
      #121 ĐÃ GỘP (CI 22/22) + website ĐÃ DEPLOY 19/11 (version `53e4fbfd`, `/` và `/huong-dan/` khớp `dist/`).
      Phase kế của phiếu toàn hệ `20261119-01`: T7 (Pro/Ủng hộ, tsufiles xếp sau sound-db), T8 (ảnh/video website), M4.
- [ ] Phiếu toàn hệ `20261117-V1` (thống nhất phiên bản): tsufiles là bước 5, CHỜ bước 2-4 (tsucwico, tsuswico,
      trafficmonitor - đo 18/11 chưa repo nào theo khuôn mới); test khóa hợp đồng updater ở #107. Khảo sát
      updater đã ghi ở mục 6 của bản sao (phải giữ thêm bộ tệp tên cũ `tsudev-files-*` cho updater 2.4.0-vn.1).
  - Tệp mẫu của chủ dự án `So_Do.pdf`, `pdf-1.pdf`, `pptx-1.pptx` ở thư mục gốc: KHÔNG commit.

- [ ] ⚡ TIẾP THEO: phiếu `logs/handover/20261116-01_ban-giao-lock-nuget-va-intoto.md` (đọc mục 2). Phần agent: chạy
      `tools/cap-nhat-lock-nuget.sh` trên mỗi PR Dependabot NuGet, đo lại Scorecard, kiểm `*.intoto.jsonl` ở bản phát
      hành tới; còn lại là việc 👤: `WINGET_TOKEN`, #42/#44, SignPath, ruleset duyệt.

- [ ] Kế hoạch gia cố + hard fork (11/11/2026), mỗi phase một PR, làm theo thứ tự:
  - P1 PR #42 tải tệp build từ `tsudev-org/tsufiles-assets` - CHỜ chủ dự án tạo repo assets (job win-arm64 đỏ tới lúc đó).
  - P2 PR #43 SBOM CycloneDX + chứng thực - ĐÃ GỘP 12/11/2026 (`70768d88`).
  - P3 PR #44 (nháp) vòng khóa ký - CHỜ chủ dự án tạo khóa dự phòng.
  - P4 PR #45 fuzz bộ đọc tự viết - ĐÃ GỘP 12/11/2026 (`4e2dfd8a`).
  - P5a đổi tên mã nguồn `Filee.*` -> `Tsudev.Files.*` (ADR-0002) bằng `tools/doi-ten-tsudev.py`, nhánh
    `feat/p5a-doi-ten-ma-nguon` - PR #46 (đã dựng lại trên `main` sau P2/P4; CI đỏ thứ tự using, phiếu 20261112-03). P1/P3 gộp sau
    thì rebase rồi chạy lại script. Sửa tay chỉ 4 tệp: AGENTS.md, CONTRIBUTING.md, LICENSE, ADR-0002.
  - P5b định danh lúc chạy + di trú bản đã cài (ADR-0002 mục 3) - bản 2.4.1.
  - **P6 thương hiệu + Ủng hộ** (yêu cầu chủ dự án 11/11/2026), PR #47 trên nhánh `feat/p6-thuong-hieu-va-ung-ho` xếp sau P5a:
    logo riêng `assets/brand/source/logo-tsudev-files.png` + dây chuyền `tools/thuong-hieu/tao-tai-san.py` (thay
    `filee.svg`, `website/scripts/brand_assets.py`, `DonutLogo` vẽ bằng mã -> `AppLogo`); trang `/ung-ho/` (dữ liệu
    `website/src/data/ung-ho.json`) là nơi duy nhất liệt kê kênh ủng hộ - app, README, `FUNDING.yml` trỏ về đó; bỏ
    README dịch của upstream (`docs/readme/`) và ảnh quảng bá Filee (`docs/media/`). Chỉ áp cho tsudev-files (lotus
    là dự án riêng - phiếu gửi nhầm đã rút, đã nhắn `tsudev-lotus-0e`).
  - 12/11/2026: kênh duy nhất VIB `056485506` (NGUYEN TRANG TINH SU). QR sinh lại dạng SVG từ chuỗi VietQR đã đối chiếu
    từng byte với mã của ứng dụng VIB (`tools/ung-ho/tao-vietqr.py`); build kiểm CRC/BIN/số tài khoản + ghim SHA-256;
    CODEOWNERS riêng cho tệp ủng hộ. Phiếu đồng bộ cho cả hệ sinh thái: `~/projects/logs/handover/20261112-01_*`
    (+ phiếu con ở tsudev, lotus, trafficmonitor, cwico, swico, contact; đề xuất quy ước `20261112-02`).
  - Sau khi gộp PR P6: chủ dự án deploy website (`cd website && npm run deploy`).
  - Còn tài nguyên upstream, xử lý ở phase sau: `dl.filee.sh` (P1 #42), tiện ích GNOME `filee-donut@filee.sh`, chữ ký
    Authenticode `/du filee.sh` (P1), `build/sign-release.ps1` + CONTRIBUTING (gương R2 của upstream), Help CLI "bản
    Việt hóa của KnifeLemon/Filee" (P5b); liên kết issue upstream trong `docs/FORMAT-RULES.md` là trích dẫn lịch sử.
  - (Xong 11/11/2026) Chủ dự án đã tải `website/public/og-image.png` làm Social preview của repo GitHub; đổi logo thì
    tải lại ảnh này (chỉ làm được qua giao diện web).

- [ ] Dọn nhánh đã gộp trên `origin` (agent bị chặn xóa nhánh từ xa): chủ dự án chạy lệnh trong phiếu
      `20261111-01` mục 2.1 (+ `feat/packaging-package-json` sau khi gộp) và bật "Automatically delete head branches".
- [ ] Sao lưu các tệp build đang tải từ `dl.filee.sh` (máy chủ upstream: engine Windows ARM, Magick.Native macOS, font -
      `build/fetch-engines.ps1`, `build/fetch-magick-native.ps1`, `build/fetch-fonts.ps1`) sang nơi 0 đồng của tsudev-org,
      giữ nguyên SHA-256 ghim. KHÔNG đặt vào Releases của repo này (trình cập nhật đọc releases/latest) - dùng repo
      riêng trong `tsudev-org` hoặc Cloudflare R2/Pages. Cần chủ dự án duyệt nơi lưu.
- [ ] Gói Windows ARM64 chưa có trong bản phát hành (`release.yml` chỉ build win-x64); upstream đang thêm ở
      KnifeLemon/Filee PR #1339 - lấy về khi gộp upstream.
- [ ] Mua/xin chứng thư Authenticode (hoặc SignPath OSS) rồi điền `FileeExpectedPublisher`/`FileeExpectedIssuer`.

- [ ] Tệp `tsudev-files-<ver>-SHA256SUMS.txt` chính chỉ liệt kê tệp Windows (Linux/macOS ở tệp riêng theo nền tảng);
      PACKAGING.md mục 4.1 muốn một SHA256SUMS liệt kê mọi tệp. Không đổi tên/định dạng tệp hiện có vì trình cập nhật
      đọc chúng - nếu làm thì THÊM tệp gộp mới ở bản 2.4.1 và ghi vào `docs/vi/PHAT-HANH.md`.

## Đang thực hiện

| Task | Agent | Bắt đầu |
| --- | --- | --- |

## Đã hoàn thành (mới nhất trên cùng)

- 01/12/2026 (tiếp) - Gộp #152, #155 (ADR-0007), #145, #156 (TMD1), #138; chủ dự án uỷ quyền agent tự gộp PR của
  phiên. TMD1 chốt (a): phiên điều phối gắn domain + deploy hộ.

- 01/12/2026 - Đo tên miền `*.tsumind.com` (000, bỏ qua B9); SignPath 1/6 (ghi SEC2); #145 rebase lên `main` + CI
  xanh, chờ duyệt; phiếu ACC1R nhận (CODEOWNERS = #152). Bàn giao `20261201-01`.

- 26/11/2026 - #135 gộp (`f9793724`, TG1 G2; GIỮ WIC vì là bộ đọc JPEG XR duy nhất). SEC3 tsufiles: 0 cảnh báo
  CodeQL/Dependabot/secret, 4 cảnh báo tư thế để mở, zizmor/actionlint sạch, 0 cảnh báo trình dịch. Bàn giao
  `20261126-03`.

- 26/11/2026 - #131 gộp (`64896b08`, G1 chỉ vi + en), #133 gộp (`2d239b01`, engine Microsoft Office; sửa test thứ tự
  tuyến Office/LibreOffice), #134 gộp (`a28477c8`). #135 mở: G2 bỏ Pandoc, Calibre, WIC, Apple Vision, Unhwp (schema 77,
  -4 672 dòng). Phiếu SEC3 nhận từ điều phối. Bàn giao `20261126-02`.

- 26/11/2026 - #130 gộp (`8040fdc0`, PDF -> Word giữ bố cục); #132 gộp (`0aed94aa`): PDF scan -> Word chữ sửa được
  đúng chỗ (Word đo 92 trang scan thật: F1 0,932-0,995), OCR tiếng Việt tessdata_best, CLI `--ocr`. Mở #131 (G1 chỉ
  vi + en), #133 (engine Microsoft Office: 9 DOCX + 8 XLSX trùng 100% bản Word/Excel). Kế hoạch tinh gọn TG1. Bàn giao
  `20261126-01`.

- 25/11/2026 - #126 gộp (`391c97e9`): STD50 PR 2 (trang chủ `cong-cu`, hoạ tiết `quy-dao`, og-image) - phiếu STD50
  ĐÓNG; UI2 phần A (tràn ngang /ban-quyen/ 360, trình chép theme.js, font dự phòng đo thật). #127 gộp (`305347a2`):
  trang `/code-signing-policy/` + đơn SignPath nháp (CHƯA nộp, 1/6). Website deploy version `22a79ee0`, rà production
  12 trang x 3 khổ x 2 chế độ sạch, LCP 0,9-1,5 s, CLS <= 0,0003. Bàn giao `20261125-02`.

- 25/11/2026 - #124 gộp (`783437d3`): chuẩn v5.4.0, bản sắc `files` (token chuẩn trên website + app desktop đọc JSON
  chuẩn lúc build, Lexend, bo góc mem, mặc định Hệ thống), trang `/security/` (SEC2), AV1 + SEC1 ĐÓNG, UI1 test viên
  chỉ báo, preload font (UI2 mục 0). Website deploy version `91a753e3`, đã kiểm nội dung production. Bàn giao
  `20261125-01`.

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

## Quyết định quan trọng

- 13/11/2026 - Tiền tố tệp phát hành GIỮ `tsudev-files-` và gói Linux giữ tệp chạy tên `Filee` (launcher): trình
  cập nhật của 2.4.0-vn.1 chỉ nhận như vậy (ADR-0003 mục 5). Cài mới Windows vào thư mục `TsuFiles`, cập nhật giữ thư
  mục cũ. Biến `FILEE_*` và lệnh `filee` bỏ hẳn (gãy tương thích, ghi CHANGELOG). Dữ liệu di trú một lần, không ghi đè.

- 13/11/2026 - Tên còn phụ thuộc bởi bản 2.4.0-vn.1 đã cài (lối tắt `tsudev-files.lnk`, script Nautilus, tiền tố tệp
  phát hành) gom vào `ForkDefaults.InstalledName`; chỉ đổi ở T3b cùng di trú. Trình cập nhật đã nhận cả tiền tố
  `Filee-`, `tsudev-files-`, `tsufiles-`.
- 13/11/2026 - Kiểu Cú đêm: tím logo đo được `#8840F0` không đạt 4.5:1 làm chữ trên nền tối, nên dùng `#A06BF5` (tối),
  `#6A2BD0` (sáng); màu nhấn cố định, ẩn bộ chọn màu nhấn. Bản cài mới (chưa có settings.json) = Cú đêm + Tối; test App
  dựng theo Soft (`TestApp.cs` đặt lại `Theme`).
- 13/11/2026 - Bắt buộc cập nhật so `ForkDefaults.BuildNumber` (1 = 2.4.0-vn.1, 2 = 2.4.1, +1 mỗi bản). Bản cũ còn
  dùng được không thêm hộp thoại (thẻ cập nhật sẵn có đã nhắc). Quy trình: `docs/vi/CAP-NHAT-BAT-BUOC.md`.

- 12/11/2026 - Tên sản phẩm **TsuFiles**, logo con cú, lệnh `tsufiles` (bỏ `filee` không bí danh), namespace
  `TsuFiles.*`, kiểu giao diện Cú đêm mặc định, repo đổi thành `tsudev-org/tsufiles` ở phase cuối:
  `docs/adr/0003-ten-san-pham-tsufiles.md`. Thay thế các quyết định "giữ tên lệnh `filee`" và tên đích `Tsudev.Files.*`.

- 12/11/2026 - **Ủng hộ theo nền tảng** (chủ dự án ủy quyền; đối chiếu chính sách Google Play/App Store 12/11/2026):
  web hiện đầy đủ; desktop/Android chỉ nút mở trang web ("tự nguyện, 100% tới nhà phát triển, không mở khóa gì");
  iOS App Store ẩn hoàn toàn. tsudev-files chỉ phát hành desktop -> nút mở `files.tsudev.com/ung-ho/`. Chi tiết và
  việc của các repo khác: `~/projects/logs/handover/20261112-02_quyet-dinh-ung-ho-theo-nen-tang.md`.
- 11/11/2026 - **Logo riêng của tsudev-files** (chủ dự án): mọi icon/favicon/logo sinh từ
  `assets/brand/source/logo-tsudev-files.png` (SHA-256 `4fa125994ee807234988b31f5d5493d4fcd361202e2fcc19e456e90b212eab3d`)
  bằng `tools/thuong-hieu/tao-tai-san.py`; không sửa tay tệp sinh ra (`assets/brand/README.md`). Cú tsudev chỉ còn ở
  chân trang website (liên kết hệ sinh thái). Lệch `BRAND_ASSETS.md` mục 12.3 - đã đề xuất ngoại lệ: phiếu `20261111-05`.
- 11/11/2026 - **Ủng hộ chỉ trỏ về tsudev** (chủ dự án; thay quyết định 09/11/2026 "giữ nút tài trợ KnifeLemon"): kênh
  ủng hộ khai DUY NHẤT ở `website/src/data/ung-ho.json`, hiện ở `files.tsudev.com/ung-ho/`; build website từ chối URL
  không https hoặc trỏ về dự án gốc; test `SponsorTests` chặn URL ngoài `files.tsudev.com`/`github.com/tsudev-org`.
  Ghi công tác giả gốc và giấy phép MIT giữ nguyên (nghĩa vụ giấy phép, không phải kênh ủng hộ).

- 11/11/2026 - Tài khoản `gh` active là chung cho mọi phiên trên máy (phiên b4djl1h-cmdb hay đổi qua lại). Từ
  11/11/2026 chủ dự án thêm `b4djl1h` làm Owner `tsudev-org` (đã kiểm: org admin, repo admin) - cả `tsudev-tsudev` và
  `b4djl1h` đều ghi được, đổi tài khoản không còn chặn việc. Chỉ tránh đổi đúng lúc phiên khác đang push/merge; lệnh
  ghi lỗi quyền thì chạy `gh api user -q .login` trước.
- 11/11/2026 - Thẻ phát hành của fork dạng `v<x.y.z>-vn.<n>`; trình cập nhật bỏ hậu tố, nên bản sửa riêng tiếp theo
  phải tăng số vá (2.4.1...), không chỉ tăng `-vn.<n>`.
- 10/11/2026 - Website `files.tsudev.com` (thư mục `website/`): Astro trang tĩnh, host Cloudflare Workers Static Assets
  (Worker `tsudev-files`, `custom_domain` trong `wrangler.jsonc`) thay vì Pages - OAuth của `wrangler login` không ghi
  được DNS cho CNAME của Pages. Deploy: chủ dự án chạy `cd website && npm run deploy`. JavaScript phía trình duyệt chỉ
  có `public/theme.js` (CSP `script-src 'self'`, không script nội tuyến). Giao diện: từ 10/11/2026 theo quyết định chung
  của hệ sinh thái (phiếu `20261110-05`): đen tuyền + tím, chỉ Sáng/Tối/Hệ thống, mặc định Tối.
- 16/11/2026 - JavaScript Detections zone tsudev.com ĐÃ TẮT (`enable_js=false`, chủ dự án giao phiên tsudev-swico-34;
  lý do: tsuswico `logs/STATE.md`, PR tsuswico#25). Console files.tsudev.com sạch, CSP giữ nguyên. Bật lại Bot Fight
  Mode thì phải bật lại `enable_js`. THAY quyết định 10/11/2026 dưới đây.
- 10/11/2026 - ~~KHÔNG tắt JavaScript Detections~~ (lỗi thời từ 16/11/2026) - của Cloudflare (thiết lập cấp zone, ảnh hưởng mọi site *.tsudev.com;
  Bot Fight Mode cần nó nếu bật lại). Hệ quả chấp nhận: console files.tsudev.com báo CSP chặn script nội tuyến
  `/cdn-cgi/challenge-platform` do Cloudflare chèn; trang không ảnh hưởng. Không nới CSP. Hết lỗi khi site có phần
  chạy phía máy chủ sinh nonce (như tsudev.com). Web Analytics và Bot Fight Mode đã tắt (chủ dự án, 10/11).
- 10/11/2026 - Dependabot NuGet bỏ qua bản major (PR #27): bản major chờ upstream KnifeLemon/Filee nâng rồi gộp về.
  Từ 11/11/2026 (PR #36) bỏ qua thêm: PDFsharp >= 6.3 (AGPL, kiểm license lúc chạy), PDFtoImage >= 5.3, Svg.Skia
  >= 5.2, SkiaSharp >= 4 (xung đột Avalonia 12.1), Unhwp (ghim cùng `build/build-native.py`).
- 10/11/2026 - Giữ tên lệnh `filee` (không đổi thành `tsudev-files`): script ngoài phụ thuộc, ADR-0001. Muốn có tên
  phụ `tsudev-files` thì cần ADR riêng.

- 09/11/2026 - Spending limit GitHub Actions giữ 0 USD; Dependabot chạy hằng tháng và gom nhóm (PR #16) để tiết kiệm phút.

- 09/11/2026 - Tên hiển thị là `tsudev-files`, định danh nội bộ giữ `Filee` (ADR-0001, `docs/adr/0001-doi-ten-hien-thi-tsudev-files.md`); tệp phát hành đổi thành `tsudev-files-<ver>-...`, trình cập nhật nhận cả hai tiền tố.
- 09/11/2026 - Giữ tên namespace/assembly `Filee.*` để gộp upstream dễ; mọi khác biệt của fork gom vào `src/Filee.Core/ForkDefaults.cs` + `Directory.Build.props`.
- 09/11/2026 - Không sửa em-dash trong mã kế thừa từ upstream (48 file, gồm dữ liệu test cố ý chứa ký tự ngoài Latin-1): sửa sẽ gây xung đột khi gộp và làm yếu test. Mã MỚI của fork tuân thủ mục 7.1. Từ 10/11/2026 các dòng đó được miễn theo dòng qua `.standards-upstream` (quy ước v3.3.0); khi gộp upstream mới thì cập nhật `ref` trong file đó.
- 09/11/2026 - Khóa ký cập nhật ECDSA P-256 riêng; khóa bí mật ở `~/.config/tsudev-files/keys/update-key.pem` (0600, ngoài repo). Bản phát hành của upstream KHÔNG được bản fork chấp nhận.

- 09/11/2026 - ~~Giữ nút tài trợ trỏ về tác giả gốc KnifeLemon~~ - THAY bằng quyết định 11/11/2026 "Ủng hộ chỉ trỏ về tsudev".
- 09/11/2026 - Repo chuyển sang `tsudev-org` và thành Public (Actions miễn phí, CodeQL, Secret Scanning, runner Windows ARM).
  Hạng sản phẩm: C - Ngoại tuyến.

## Sự cố bảo mật

- (chưa có)
