# PHIẾU BÀN GIAO - TM7: đổi tên TsuDEV → TsuMIND trong repo `tsufiles`

- **Mã phiếu**: 20261130-TM7-tsufiles
- **Từ**: phiên điều phối `tsudev-standards` (lane B `TM-B-phieu-repo`, phiếu gốc `20261130-TM7R`) - **Đến**: phiên agent của repo `tsufiles`
- **Thời điểm**: 02:41 30/11/2026
- **Trạng thái**: ĐÓNG 16/12/2026 - repo hết chữ `tsudev-org/` ngoài chứng thực bản cũ và tuyên bố khoá; phần chờ bên ngoài ở Phase TM7b (PLAN)
- **Phiên bản phiếu**: 3 (30/11/2026, theo D-14..D-18; thay bản 1-2 cùng ngày)
- **Nhánh git**: tự tạo `chore/tm7-doi-ten-tsumind` từ `main` (một PR riêng, không trộn tính năng)

## 0. Vì sao

Chủ dự án 30/11/2026: đổi tên gọi TsuDEV → **TsuMIND** trên toàn bộ repo của hệ sinh thái, gồm tên hiển thị và tên
thư mục/tệp/hàm/biến/code theo đúng kiến trúc từng ngữ cảnh. Đây là Phase TM7 (`.standards/docs/PLAN.md`), làm ngay
(D-08). Nguồn quy tắc: `.standards/docs/NAMING_CONVENTION.md` (mục 3.4, 5, 8, 9, 13), `.standards/docs/TSUMIND_MIGRATION.md`
(mục 2.2, Phase 4). Ý "tsumind/TsuMIND/TSUMIND" của chủ dự án được hiểu theo bảng mục 2; chỗ quy ước ghi khác thì **quy ước
thắng**, ghi lý do vào PR.

Bản 2 (chủ dự án 30/11/2026, `TSUMIND_MIGRATION.md` mục 0.4-0.5): **đổi cả tên miền** (`*.tsudev.com` → `*.tsumind.com`,
cũ chỉ còn 301), **đổi cả định danh app/gói đã phát hành** (`com.tsudev.<x>` → `com.tsumind.<x>`, winget/Scoop/APT/Homebrew
theo cầu nối), **mọi tên `tsudev` thành `tsumind`** kể cả org `tsudev-org` → `tsumind-org` (D-18, đổi tên org do phiên điều phối
+ [OWNER] làm một lần cho cả hệ). Khoá ký, khoá updater, keystore: KHÔNG đổi. Agent repo
được ủy quyền tự chọn phương án chuyên nghiệp, không dừng hỏi lại (D-14), trừ HARD STOP bảo mật và việc [OWNER].

Phân loại repo: **sản phẩm (fork Filee)**.

## 1. Việc cần làm

- [ ] **B0. Đồng bộ quy ước** lên bản có cổng kiểm tên đầy đủ: `./scripts/sync-standards.sh --ref v10.6.0` (chạy hai lượt;
      chưa có nhãn `v10.6.0` thì dùng `--ref main` và ghi lại để nâng nhãn sau). PR riêng nếu repo quen tách đồng bộ.
- [ ] **B1. Kiểm kê** (dán số vào PR):
      `NAMING_LEGACY=full .standards/scripts/check-naming.sh | tail -3` và theo nhóm:
      `git grep -I -i -c -E 'tsu ?dev' -- . ':!.standards/' | awk -F: '{print $1}' | sed -E 's|/.*||' | sort | uniq -c | sort -rn`.
      Số đo lúc phát phiếu ở mục 4.
- [ ] **B2. Lập `allowlist-legacy.txt`** ở gốc repo (mỗi dòng một biểu thức đầu dòng `<tệp>:`), chỉ cho phần giữ nguyên văn:
      `^logs/`, `^CHANGELOG.md:` (mục phát hành cũ), tài liệu lịch sử, và dòng trong danh sách KHÔNG ĐỔI (mục 3) không gắn được
      `TMNC-EXCEPTION`. Ngoại lệ tại chỗ: comment `TMNC-EXCEPTION: <lý do>` trên cùng dòng.
- [ ] **B3. Văn bản hiển thị** (UI, i18n, About, title bar, README, tài liệu, mô tả cửa hàng nháp): `TsuDEV` → `TsuMIND`;
      tên sản phẩm có `Tsu` viết liền (`Tsu Cwico` → `TsuCwico`). Câu tác giả/chủ sở hữu: "Nguyễn Trang Tình Sử (Tsu)" giữ nguyên. TMNC-EXCEPTION: trích dạng cũ để chỉ cách sửa.
- [ ] **B4. Định danh code** theo bảng mục 2 (lớp, hàm, biến, namespace, module, khoá cấu hình, khoá i18n, CSS,
      tên tệp/thư mục `tsudev*` thuộc repo). Đổi tên tệp bằng `git mv`. Khoá lưu trạng thái người dùng (localStorage,
      SharedPreferences, registry, tệp cấu hình): **đọc khoá cũ nếu khoá mới trống, ghi khoá mới** - không làm mất cài đặt.
- [ ] **B5. Tài sản thương hiệu**: thay logo/favicon/icon/OG TsuDEV bằng bộ TsuMIND trong `.standards/assets/brand/tsumind/`
      (sau B0) theo `.standards/docs/BRAND_ASSETS.md` mục 16; giữ màu nhấn riêng của sản phẩm (`tokens/products/<id>.json`).
- [ ] **B6. Đường dẫn máy cũ**: thay `/home/devtsuitstmy` bằng `$HOME`/đường dẫn tương đối khi chạm tới (symlink tương thích còn
      giữ; không sửa log lịch sử).
- [ ] **B7. CI**: thêm bước `NAMING_LEGACY=full NAMING_STRICT=1 .standards/scripts/check-naming.sh` vào workflow PR **sau khi**
      B3-B5 xong (cổng đỏ thường trực thì vô tác dụng).
- [ ] **B8. Định danh app/gói** (D-16, mục 0.5 của `TSUMIND_MIGRATION.md`): đổi `applicationId`/bundle ID/AppUserModelID/
      thư mục dữ liệu/registry/URL scheme/mutex/launchd label sang dạng TsuMIND; viết **bước chuyển dữ liệu lần chạy đầu**
      (đọc chỗ cũ nếu chỗ mới trống, không xoá chỗ cũ tới TM11) kèm test; giữ nguyên keystore/khoá ký/khoá updater.
      Nếu app đã có trên cửa hàng: ghi việc [OWNER] tạo listing mới vào `docs/PLAN.md`, không tự gỡ listing cũ.
- [ ] **B9. Tên miền** (D-15): gom mọi URL `tsudev.com` về **một chỗ cấu hình** (hằng/biến môi trường, P4-T01) rồi đổi sang
      `tsumind.com` (cùng nhãn subdomain; sản phẩm theo cột Website `NAMING_CONVENTION.md` mục 3.4). Bật dùng đích mới khi
      `curl -sI https://<host>.tsumind.com` trả `200`; trước đó để sẵn cấu hình, mặc định vẫn tên cũ. Email `@tsudev.com` →
      `@tsumind.com` khi TM10 báo xong. CSP/CORS/OAuth redirect: thêm tên mới, **giữ tên cũ** tới TM11.
- [ ] **B10. Updater + gói** (TM9): kênh cập nhật mới trên `*.tsumind.com`; **bản cầu nối** cuối của kênh/ID cũ cài bản ID mới;
      manifest gói mới theo mục 0.5 (winget ID mới, Scoop/Homebrew rename, APT/RPM gói chuyển tiếp).
- [ ] **B11. Org/repo GitHub** (D-18, `TSUMIND_MIGRATION.md` mục 0.6): repo này **không tự đổi tên org/repo** - phiên điều
      phối đổi tên org `tsudev-org` → `tsumind-org` (và repo `tsudev*` → `tsumind*`) một lần cho cả hệ rồi nhắn/ghi phiếu. Ngay khi
      có thông báo đó: `git remote set-url origin https://github.com/tsumind-org/<repo>.git`, thay mọi `github.com/tsudev-org`
      trong workflow, manifest, updater, README, badge; kiểm Pages/webhook/OIDC subject (`repo:tsumind-org/...`). Trước thông báo:
      chỉ gom các URL GitHub về một chỗ cấu hình để đổi một dòng. **TUYỆT ĐỐI không tạo lại repo tên cũ.**
- [ ] **B12. Phần chờ**: mục nào trong B8-B11 chưa mở khoá (mục 5) thì ghi vào `docs/PLAN.md` của repo dưới
      `## Phase TM7b - ...` kèm điều kiện mở khoá; làm ngay khi điều kiện đạt, không chờ phiếu mới.
- [ ] **B13. Báo về**: ghi mục 7 phiếu này (PR, số dòng trước/sau, ngoại lệ, phần chờ); có phiên `tsudev-standards` đang chạy
      thì `SendMessage` một dòng; không thì phiên điều phối tự đo lại khi cập nhật `logs/TM7_TRACKER.md`.

## 2. Bảng ánh xạ cho repo này

| Ngữ cảnh | Cũ | Mới |
| --- | --- | --- |
| Hiển thị (UI, tài liệu, README, metadata hiển thị) | `TsuDEV`, `Tsu Dev`, `TSUDEV` (hiển thị) | `TsuMIND` |
| Sản phẩm hiển thị | `TsuFiles` | `TsuFiles` (không đổi) |
| Kiểu/lớp/namespace (PascalCase) | `TsuDev*`, `TsuDEV*`, `Tsudev*` | `TsuMind*` (MIND là một từ thường: `TsuMindClient`) |
| Hàm/biến camelCase (TS/JS, Dart, Kotlin, Swift) | `tsuDev*`, `tsudev*` | `tsuMind*` |
| snake_case (Python, Rust, SQL, khoá cấu hình, sự kiện) | `tsudev_*`, `tsu_dev_*` | `tsu_mind_*` cho định danh code; `tsumind_*` cho khoá cấu hình/bảng/sự kiện (`NAMING_CONVENTION.md` mục 5) |
| Hằng / biến môi trường **không chứa secret** | `TSUDEV_*` | `TSUMIND_*` (hoặc tiền tố sản phẩm `TSUFILES_`) |
| Tệp, thư mục, CSS, slug, khoá i18n | `tsudev-*`, `.tsudev-*`, `tsudev.*` | `tsumind-*`, `.tsumind-*`, `tsumind.*` |
| Gói Dart / npm | `tsudev_ui`, `@tsudev/*` | `tsumind_ui`, `@tsumind/*` |
| Reverse-DNS (cả đã phát hành, D-16) | `com.tsudev.<x>` | `com.tsumind.<x>` (chỉ thay đoạn `tsudev`) |
| Winget / Scoop / APT-RPM / Homebrew | `tsudev.<X>`, `tsudev-<sp>` | `tsumind.<TênChuẩn>`, slug sản phẩm (`tsucontact`) |
| Tên miền, email | `*.tsudev.com`, `@tsudev.com` | `*.tsumind.com`, `@tsumind.com` |
| Dữ liệu cục bộ, registry, mutex | `TsuDEV\<Sp>`, `tsudev.<khoá>` | `TsuMIND\<Sp>`, `tsumind.<khoá>` (có bước chuyển) |

## 3. KHÔNG ĐƯỢC ĐỔI / giữ song song

- **Khoá** (`MUST NOT`): keystore Android, chứng chỉ ký mã, khoá Ed25519/Velopack updater, khoá GPG kho gói, khoá JWKS. Agent không
  bao giờ tự xoay khoá ký phát hành.
- **Giữ song song tới TM11** (gắn `TMNC-EXCEPTION`): bản cầu nối ở ID/kênh cũ, tên miền cũ trong CORS/CSP/OAuth redirect, tệp
  nguồn gói cũ, đọc khoá dữ liệu cũ.
- **Tên repo bất khả xâm phạm**: không tạo/fork/đổi tên repo nào thành tên cũ (`tsudev-*`, `swico`...) ở `tsudev-org`,
  `tsudev-tsudev`, `tsumind-org`.
- **Hạ tầng đang chạy**: tên Worker/D1/KV/R2/Durable Object, Cloudflare Access team domain, tên DB - giữ (D-07); chỉ thêm custom
  domain/route mới. Biến môi trường production **chứa secret**: chỉ đổi tên khi có cơ chế đọc-cả-hai, ghi tên mới, phối hợp đợt
  xoay `~/xoay-secret`.
- **Biến của bộ quy ước** (`TSUDEV_STANDARDS_REF`, nội dung `.standards/`): đổi ở trung tâm.
- Tên do bên thứ ba quy định; trích dẫn nguyên văn (changelog cũ, log, issue); dòng upstream của repo fork (`.standards-upstream`).
- Không đọc, in hay đổi giá trị secret.

## 4. Riêng repo `tsufiles` (đo 02:41 30/11/2026, không tính `.standards/`)

- Số dòng khớp `tsu ?dev` (không phân biệt hoa/thường): **1108** (ngoài `.standards/`: mã ~194, cấu hình ~78, CI 32, tài liệu 173, tài sản/HTML/XML 3, log/CHANGELOG 628). `/home/devtsuitstmy`: 0.
- Biến/hằng `TSUDEV_*` thấy được: `TSUDEV_FILES_`, `TSUDEV_FILES_SKIP_PROPS_CHECK`, `TSUDEV_FILES_UPDATE_KEY`, `TSUDEV_FUZZ_ITERATIONS`, `TSUDEV_STANDARDS_REF`, `TSUDEV_UNSIGNED_WINDOWS`. `TSUDEV_STANDARDS_REF` thuộc bộ quy ước: giữ.
- **KHÔNG đổi** `TSUDEV_FILES_UPDATE_KEY` và khoá cập nhật Velopack (khoá updater, `MUST NOT`).
- Biến build/test không secret `TSUDEV_FILES_SKIP_PROPS_CHECK`, `TSUDEV_FUZZ_ITERATIONS`, `TSUDEV_UNSIGNED_WINDOWS`: đổi `TSUFILES_*`, đọc cả tên cũ trong CI một thời gian.
- Winget `tsudev.Files`/`tsudev.TsuFiles` → `tsumind.TsuFiles`; `com.tsudev.tsufiles*` → `com.tsumind.tsufiles*`; Homebrew/Scoop/APT-RPM theo mục 0.5 (phối hợp phiếu các repo gói). Tên `tsudev-files` bất khả xâm phạm.
- Dòng kế thừa upstream (`.standards-upstream`): không sửa. Nhánh hiện `feat/tg1-chi-vi-en`: tạo nhánh TM7 từ `main` sau khi nhánh đó chốt.

## 5. Phụ thuộc: làm ngay / chờ

| Phần | Trạng thái | Mở khoá khi |
| --- | --- | --- |
| B0-B8 (hiển thị, code, logo, CI, định danh app) | **làm ngay** | logo + token TsuMIND đã có từ `v10.2.0` |
| B9 bật URL `*.tsumind.com` | để sẵn cấu hình ngay; bật khi đích `200` | TM4 (zone, chờ [OWNER] cấp token Cloudflare mới) + TM6 (repo `tsudev`) |
| Đăng nhập `id.tsumind.com`, OAuth, issuer | chờ | TM5 (repo `tsudev`) |
| B10 updater, gói, cầu nối | làm sau B8 + B9 | kênh `*.tsumind.com` phục vụ được |
| B11 đổi URL GitHub sang `tsumind-org` | chờ | phiên điều phối báo đã đổi tên org (D-18 bước 2-3) |
| Email `@tsumind.com` | chờ | TM10 |

## 6. Tiêu chí nghiệm thu

- [ ] Build + test + lint của repo xanh; không đổi hành vi (trừ chuỗi hiển thị), cài đặt người dùng cũ vẫn đọc được.
- [ ] `NAMING_LEGACY=full NAMING_STRICT=1 .standards/scripts/check-naming.sh` thoát 0 (mọi dòng còn lại nằm trong
      `allowlist-legacy.txt` hoặc có `TMNC-EXCEPTION`); `./scripts/check-standards.sh` + `sync-standards.sh --check` đạt.
- [ ] Ảnh chụp UI/OG image/favicon hiện logo và chữ TsuMIND (đính kèm PR nếu repo có giao diện).
- [ ] Một PR riêng `chore(brand): đổi tên TsuDEV → TsuMIND (TM7)`, mô tả: ánh xạ đã áp, số dòng trước/sau, ngoại lệ, phần chờ.
- [ ] Định danh app/gói mới đã áp (B8), bước chuyển dữ liệu có test; khoá ký/updater không đổi (so `git diff` keystore/khoá công khai = rỗng).
- [ ] Không còn URL `tsudev.com` rải rác: chỉ một chỗ cấu hình (B9) + ngoại lệ song song có `TMNC-EXCEPTION`.
- [ ] Mục 7 phiếu này đã điền; `docs/PLAN.md` có Phase TM7b cho phần chờ (B9-B11 nếu chưa mở khoá).

## 7. Kết quả xử lý (agent repo `tsufiles` điền)

- 30/11/2026, phiên `tsufiles-64` (agent-tsufiles). Bản tóm tắt; kế hoạch chi tiết ở `docs/PLAN.md`.
- **B11 + B0** - PR #147 `chore/tm7-b11-tsumind-org`: ~108 dòng `tsudev-org/` → `tsumind-org/` (gồm 9 dòng gãy:
  `uses: tsumind-org/.github/...@8a393ebd...` giữ SHA, `gh attestation verify -R tsumind-org/tsufiles`). Bản tới
  2.4.1-vn.1 chứng thực dưới `tsudev-org/tsufiles` ⇒ README/CODE_SIGNING_POLICY/trang bảo mật ghi rõ tên cũ cho bản cũ.
  Bộ quy ước `v10.7.0`. **Bẫy**: `sync-standards.sh` cũ tìm thư mục `tsudev-standards-*` trong tarball ⇒ "Không giải nén
  được" với repo đã đổi tên; phải chép script của chính v10.7.0 rồi chạy (AKB lesson).
- **TM7a** (B1-B7, B9 cấu hình) - PR `chore/tm7-doi-ten-tsumind`: số dòng `tsu ?dev` ngoài `.standards/`: **1108 → 958**
  (ngoài `logs/`+CHANGELOG: 278, đều trong allowlist/TMNC); `tsudev-org/` còn 7 dòng (lịch sử ADR + chứng thực bản cũ).
  `NAMING_LEGACY=full NAMING_STRICT=1 check-naming.sh` thoát 0 và đã vào CI (`security.yml`).
- Ngoại lệ: lịch sử (`logs/`, CHANGELOG, ADR-0001..0003), script đồng bộ trung tâm, công cụ đổi tên, `@tsudev-tsudev`,
  tệp phát hành `tsudev-files-*` + repo cũ (updater 2.4.0-vn.1), `TSUDEV_FILES_UPDATE_KEY`, đọc biến/khoá cũ (TMNC).
- **VƯỚNG 30/11 (👤)**: #147 CI 22/22 xanh nhưng không gộp được - ruleset "Bảo vệ main" (id 26937532) **mất
  `bypass_actors`** sau đổi tên org (trước: RepositoryRole 5 = Admin, mode `pull_request`, phiếu 20261112-03 mục 2);
  `gh pr merge --admin` báo "Waiting on code owner review from tsudev-tsudev". Agent KHÔNG tự sửa ruleset (thay đổi bảo
  mật). Chủ dự án chọn: (a) Approve #147 rồi #148 bằng tài khoản `tsudev-tsudev` trên web; hoặc (b) khôi phục bypass
  (lệnh ở `logs/STATE.md`). Đề nghị phiên điều phối kiểm `bypass_actors` của MỌI repo sau D-18.
- **TM7c (B8) - 30/11 tối**, nhánh `chore/tm7c-dinh-danh-app`: #147 + #148 đã gộp (`--admin`, bypass đã có lại).
  `ForkDefaults.BundleIdentifier` = `com.tsumind.tsufiles` (+ `PreviousBundleIdentifier`, `LegacyBundleIdentifiers`);
  LaunchAgent macOS của mọi mã cũ dọn ở lần chạy đầu (tránh khởi động đôi); `uninstall.sh` macOS nhận cả hai mã.
  Linux: `com.tsumind.tsufiles.desktop`, tiện ích `tsufiles-donut@tsumind.com` (`git mv`); `install.sh --upgrade` gỡ
  lối tắt/tiện ích tên cũ CÓ dấu của TsuFiles, giữ trạng thái bật; `uninstall.sh` gỡ mọi tên. Lotus Share: `open -b
  com.tsumind.lotusshare`, gói còn Info.plist mã cũ thì dùng mã cũ. Windows: không có chuỗi cần đổi. Khoá ký/updater
  không đổi. Mục TẠM "B8" đã xoá khỏi `allowlist-legacy.txt`; strict gate = 0. Repo gói (`linux-packages`,
  `homebrew-tap`): đo 30/11 không có tệp nào đặt tên `.desktop`/UUID cũ (chỉ phiếu lịch sử) - không cần phiếu.
- **Phần chờ** (`docs/PLAN.md`): TM7c = B8 định danh app (làm ngay ở phiên kế); TM7b = B9 bật tên miền (đo 30/11:
  `files.tsumind.com`/`tsumind.com` chưa phân giải), email (TM10), B10 updater/gói.

---

## 8. THÔNG BÁO B11 - org đã đổi tên (30/11/2026)

Phiên điều phối (`tsudev-standards`, nay `tsumind-standards`) đã làm bước 2-3 mục 0.6: org `tsudev-org` → `tsumind-org`;
repo `tsudev` → `tsumind`, `tsudev-standards` → `tsumind-standards`, `tsudev-ui-flutter` → `tsumind-ui-flutter`,
`TsuGameLabs/tsudev-*` → `tsumind-*`. Bảo mật trước/sau: không lệch. URL cũ còn chuyển hướng tới bước 5. **B11 mở khoá - làm ngay:**

- [x] `git remote` trên máy đã đổi: `https://github.com/tsumind-org/tsufiles.git`
- [ ] Sửa 108 dòng còn `tsudev-org/` hoặc `TsuGameLabs/tsudev-` (ngoài `logs/`, `.standards/`, CHANGELOG):
      `git grep -nE 'github\.com/tsudev-org|tsudev-org/|TsuGameLabs/tsudev-' -- . ':!logs/' ':!.standards/'`
- [ ] **Ưu tiên - 9 dòng GÃY thật** (chuyển hướng không cứu; bản phát hành kế sẽ đỏ/sai):
      - `.github/workflows/release.yml:148:      # `gh attestation verify <tệp> -R tsudev-org/tsufiles` (docs/vi/PHAT-HANH.md).`
      - `.github/workflows/release.yml:156:      # (`gh attestation verify <tệp> -R tsudev-org/tsufiles --bundle <bundle>`) và để OpenSSF Scorecard nhận`
      - `.github/workflows/release.yml:219:    uses: tsudev-org/.github/.github/workflows/virustotal.yml@8a393ebd89349300637c8c57e89c12492b174e4d # main 18/11/2026`
      - `README.en.md:33:and build provenance: `gh attestation verify <file> -R tsudev-org/tsufiles`.`
      - `README.md:36:gốc build: `gh attestation verify <tệp> -R tsudev-org/tsufiles`.`
      - `docs/CODE_SIGNING_POLICY.md:73:- Build provenance (SLSA) and the SBOM are attested: `gh attestation verify <file> --repo tsudev-org/tsufiles`.`
      - `docs/vi/PHAT-HANH.md:53:   gh attestation verify "$D"/*linux-x64.tar.gz -R tsudev-org/tsufiles`. Có thêm SBOM`
      - `docs/vi/PHAT-HANH.md:55:   `gh attestation verify "$D"/*linux-x64.tar.gz -R tsudev-org/tsufiles --predicate-type https://cyclonedx.org/bom`.`
      - `docs/vi/PHAT-HANH.md:58:   chúng) - kiểm ngoại tuyến được: `gh attestation verify <gói> -R tsudev-org/tsufiles --bundle <bundle>`. Không ký`
      `certificate-identity-regexp`/`--repo`: đổi sang `tsumind-org` cho bản MỚI; tài liệu kiểm bản CŨ giữ tên cũ.
      `uses: tsudev-org/.github/...@<SHA>` → `uses: tsumind-org/.github/...@<SHA>` (giữ nguyên SHA).
- [ ] Nâng bộ quy ước: `./scripts/sync-standards.sh --ref v10.7.0` (mặc định mới `tsumind-org/tsumind-standards`).
- [ ] Tên repo cũ BẤT KHẢ XÂM PHẠM (`~/.claude/CLAUDE.md`); KHÔNG tạo lại.
- [ ] Xong: ghi mục 7, PR xanh. Bước 5 (tạo org trống `tsudev-org`) chỉ làm khi mọi repo về 0 dòng.
