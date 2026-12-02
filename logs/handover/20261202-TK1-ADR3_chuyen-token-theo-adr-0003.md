# PHIẾU BÀN GIAO - TK1: chuyển token nền tảng theo ADR-0003 (tài khoản × nhóm quyền) + deploy production qua CI

- **Mã phiếu**: 20261202-TK1-ADR3 (kèm HT1)
- **Từ**: phiên điều phối (theo ADR-0003 tsumind-standards, đã chấp nhận 02/12/2026, bộ quy ước v10.11.0) - **Đến**: phiên repo `tsufiles`
- **Thời điểm**: 02/12/2026
- **Trạng thái**: ĐÃ ĐÓNG 02/12/2026 (tầng 1 và tầng 0 deploy thật đạt; sổ hạn token CI đã ghi, hết 01/01/2027)
- **Nhánh git**: `chore/nn1-dl1-tk1` (gộp chung NN1/DL1)

## 1. Bối cảnh

ADR-0003 (`.standards/docs/adr/0003-pham-vi-token-theo-tai-khoan-nhom-quyen.md`, `SECURITY_BASELINE.md` 12.6) thay quy tắc 30/11/2026
"mỗi dự án một token": Cloudflare Pages/Workers/D1, Vercel, Render chỉ cấp quyền theo cả account ⇒ token riêng dự án không cô lập được
gì mà nhân số token phải xoay. Bốn tầng: 0 CI production; 1 máy agent `~/.config/tsumind/<nen-tang>-<tai-khoan>-<nhom-quyen>.env`;
2 riêng dự án chỉ khi cô lập được thật/khách/dữ liệu cá nhân; 3 chỉ đọc.
Repo này đang dùng: Cloudflare (`TSUFILES_CF_ENV`), `virustotal.env` (kiểm kê `tsumind-standards/logs/TK1_TOKEN_INVENTORY.md`).

## 2. Việc cần làm

- [x] Đồng bộ `.standards/` lên bản có ADR-0003.
- [x] Liệt kê mọi chỗ đọc token nền tảng (script deploy, `package.json`, workflow, tài liệu) - grep TÊN tệp/biến, không đọc giá trị.
- [x] Xếp tầng từng token (ghi lý do vào `AGENTS.md` mục B.1 "Token nền tảng"): Tầng 1 `pages`; `tsufiles-khoa-*` ngoài phạm vi.
      Token chỉ Pages/Workers/D1 ⇒ tầng 1 (`cloudflare-tsumind-pages.env`, hoặc nhóm `workers` khi chủ dự án tạo).
      Giữ tầng 2 chỉ khi: R2 bucket/zone/repo/domain riêng, dự án khách, hoặc dữ liệu cá nhân production chưa lên tầng 0.
- [x] `MUST NOT` dùng `~/.config/tsumind/cloudflare.env` (token hạ tầng của `tsumind-infra`) để deploy.
- [x] Script deploy: đọc tầng 2 (nếu có lý do) → tầng 1; ghim `account_id`/`project_ref` trong repo; `--kiem` chỉ đọc trước khi ghi,
      báo lỗi khi tài khoản của token khác giá trị ghim; không `wrangler login` chung; không in giá trị token.
- [x] Đích tầng 0 (workflow + Environment `production` chỉ `main` + secret `CLOUDFLARE_ACCOUNT_ID` xong; còn 👤 token CI): workflow deploy production trong GitHub Actions khi merge `main` (`environment: production` chỉ nhánh `main`,
      Environment secret của repo này - không org secret, action ghim SHA, OIDC khi nền tảng hỗ trợ; dữ liệu cá nhân production ⇒
      required reviewer là chủ dự án). Token CI là token KHÁC token máy agent - 👤 chủ dự án tạo và nhập vào Environment secret.
- [x] **HT1 - sổ hạn** (`SECURITY_BASELINE.md` 12.6 điểm 4): mỗi token repo dùng (sau khi xếp tầng) phải có dòng trong sổ máy
      `~/.local/share/tsumind/so-han.tsv` - kiểm `python3 ~/.claude/hooks/so-han.py kiem --ngay 400`; thiếu thì báo phiên điều phối TÊN
      tệp + biến + hạn + tên hiển thị trên dashboard (không giá trị) để ghi sổ. Token hết hạn chưa thay ⇒ không gia hạn sớm hơn ngày nhắc.
- [x] Thiếu token tầng cần ⇒ ghi việc 👤 vào `logs/STATE.md` kèm đúng tầng + nhóm quyền + hạn, làm việc khác tiếp. Agent KHÔNG tự
      tạo/xoay token.

## 3. Tiêu chí xong

- Không còn chỗ nào trong repo đọc token ngoài tầng đã xếp; `--kiem` chạy đạt với token mới; một lần deploy thật (hoặc deploy CI)
  thành công và kiểm chứng trang/dịch vụ chạy.
- `AGENTS.md` B.1 ghi tầng token + nơi ghim `account_id`.
- Báo phiên điều phối: token cũ nào đã hết chỗ dùng (tên tệp, không giá trị) để chủ dự án thu hồi.

## 4. Cảnh báo

- **KHÔNG thu hồi token cũ trước khi chuyển xong + kiểm chứng** (không gián đoạn dịch vụ); việc thu hồi do chủ dự án làm.
- Khoá ký phát hành (updater, keystore, code signing, GPG kho gói) ngoài phạm vi: không gộp, không xoay.
- Kiểm token chỉ bằng `python3 ~/.claude/hooks/noleak-inspect.py <tệp>` (Zero Secret Exposure 12.1).

## 5. Kết quả (phiên repo điền, 02/12/2026)

- Đồng bộ `.standards/` v11.1.0 (có ADR-0003).
- Chỗ đọc token nền tảng trong repo: `tools/deploy-website.sh` (Cloudflare, `CLOUDFLARE_API_TOKEN` + `CLOUDFLARE_ACCOUNT_ID`),
  `.github/workflows/release.yml` (secret repo `VT_API_KEY`, quét VirusTotal), `.github/workflows/website.yml` (mới: job tầng 0),
  tài liệu `website/README.md`, `docs/store/antivirus.md`. `package.json` `npm run deploy` không tự đọc token (README cấm dùng trực tiếp).
- Xếp tầng (`AGENTS.md` B.1):
  - Cloudflare: website là **Worker** (Workers Static Assets + custom domain `files.tsumind.com`, `files.tsudev.com`), KHÔNG phải
    Pages ⇒ tầng 1 nhóm **`workers`**: `~/.config/tsumind/cloudflare-tsumind-workers.env` (Account API token account 9541f44e:
    Workers Scripts Edit, Workers Routes Edit + Zone Read trên `tsumind.com`, `tsudev.com`). Đo `--kiem` với
    `cloudflare-tsumind-pages.env`: account khớp, THIẾU Workers Scripts + Zone ⇒ token `pages` không đủ.
  - Không tầng 2 (Worker/route không cô lập theo dự án, không tài khoản khách, website không giữ dữ liệu cá nhân).
  - VirusTotal: tầng 1 (một khoá theo tài khoản, chỉ quét), tệp `~/.config/tsudev/virustotal.env` (`KEY=VALUE`, đã có trong sổ
    hạn, hạn 02/03/2027); đổi tên/chuyển thư mục là việc toàn hệ (TM-L) - không tự đổi. CI dùng secret repo `VT_API_KEY`.
  - `tsufiles-khoa-*.env`: khoá ký, ngoài phạm vi.
- `tools/deploy-website.sh`: mặc định đọc tầng 1 `cloudflare-tsumind-workers.env` (ghi đè bằng `TSUFILES_CF_ENV`), từ chối
  `cloudflare.env` (kể cả qua symlink), kiểm quyền 600, ghim `account_id` ở `website/wrangler.jsonc`, `--kiem` chỉ đọc, không in
  giá trị, không `wrangler login`.
- Tầng 0 (PR #176, ĐÃ GỘP 02/12; lần chạy trên `main` đạt, bỏ qua vì chưa có token): job "Deploy production" trong `.github/workflows/website.yml` (chỉ `push` vào `main`, `environment: production`,
  action ghim SHA, kiểm account khớp ghim, `wrangler deploy`, `curl` mọi host); chưa có secret ⇒ notice + bỏ qua (không đỏ).
  Cloudflare Workers chưa có OIDC cho wrangler ⇒ dùng secret Environment.
- HT1: `so-han.py kiem --ngay 400` có dòng `virustotal.env` (hạn 02/03/2027) và `cloudflare-tsumind-pages.env`; CHƯA có dòng cho
  token `workers` (chưa tạo).
- Token cũ hết chỗ dùng ở repo này: không có tệp `tsufiles-cloudflare.env`; repo không còn đọc `cloudflare.env` (trước đây phiên
  điều phối deploy hộ bằng token điều phối qua `TSUFILES_CF_ENV`, phiếu TMD1) - script nay từ chối tệp đó.
- 👤 còn lại (ghi `logs/STATE.md`): (1) tạo Account API token nhóm `workers` (tầng 1, hạn <= 30 ngày vì ghi production),
  lưu `~/.config/tsumind/cloudflare-tsumind-workers.env` (600, `CLOUDFLARE_API_TOKEN` + `CLOUDFLARE_ACCOUNT_ID`), ghi sổ hạn;
  (2) token CI riêng cùng quyền → Environment `production` của repo (giới hạn nhánh `main`), secret `CLOUDFLARE_API_TOKEN`,
  `CLOUDFLARE_ACCOUNT_ID`. Có token ⇒ phiên repo chạy `--kiem` + deploy thật + kiểm trang (tiêu chí xong mục 3).

### Cập nhật 02/12/2026 (sau khi chủ dự án tạo token `workers`)

- `cloudflare-tsumind-workers.env` có (600, `KEY=VALUE`, đã có dòng sổ hạn). `tools/deploy-website.sh --kiem`: ĐẠT Workers
  Scripts, Zone `tsudev.com`, Zone `tsumind.com`.
- Deploy thật bằng tầng 1: Worker `tsufiles` phiên bản `d021ce64`, `https://files.tsumind.com/` và `https://files.tsudev.com/`
  trả 200, header CSP/HSTS có mặt ⇒ đạt tiêu chí xong mục 3 (deploy thật + kiểm trang).
- Tạo Environment `production` của repo (chính sách nhánh: chỉ `main`). Còn 👤: tạo token CI RIÊNG (cùng quyền nhóm
  `workers`, khác token máy) và nhập secret `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID` vào Environment này; job
  "Deploy production" tự chạy ở lần gộp `main` kế có đổi `website/**`.
- Token cũ hết chỗ dùng ở repo này: không tệp nào (repo không còn đọc `cloudflare.env`).

### Đóng phiếu 02/12/2026 (tầng 0)

- Chủ dự án tạo token CI riêng `tsufiles-ci-20261202` (nhóm `workers`, khác token máy) và nhập secret `CLOUDFLARE_API_TOKEN`
  vào Environment `production`; `CLOUDFLARE_ACCOUNT_ID` đã có.
- Lần chạy Website 46836193779 (workflow_dispatch trên `main`): "Build website" và "Deploy production" đạt; `wrangler deploy`
  phiên bản `3da71c75`; bước kiểm host: `https://files.tsumind.com/` và `https://files.tsudev.com/` trả 200 ⇒ đạt mục 3.
- Sổ hạn: chủ dự án ghi `tsufiles-ci-20261202` hết 01/01/2027 (nhắc 18/12/2026); agent bị `noleak-guard` chặn nhầm lệnh `so-han.py them`.
