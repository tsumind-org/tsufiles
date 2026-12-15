# PHIẾU BÀN GIAO 20261201-TMD1 - Gắn tên miền `*.tsumind.com` cho repo `tsufiles`

- **Từ:** phiên `tsuswico` (01/12/2026, theo yêu cầu trực tiếp của chủ dự án)
- **Tới:** phiên agent của repo `tsufiles`
- **Trạng thái:** HOÀN THÀNH 16/12/2026 - `files.tsumind.com` 200, `files.tsudev.com` 301
- **Phiếu chủ (điều phối):** `~/projects/tsudev-standards/tsudev-standards/logs/handover/20261201-TMD1_hoan-thien-ten-mien-tsumind-com-va-subdomain-toan-he.md` - phiên `tsudev-standards` theo dõi, gắn chuyển hướng 301 và Access.
- **Liên quan:** phiếu `20261130-TM7_doi-ten-tsudev-tsumind.md` của repo này (mục B9), `.standards/docs/TSUMIND_MIGRATION.md`
  mục 3.1 + 4 (Giai đoạn A8: P1-T39, P1-T40) + 5 (Phase 5, 9).

## 0. Vì sao

Chủ dự án yêu cầu (01/12/2026) mỗi dự án **hoàn thiện tên miền `<nhãn>.tsumind.com`** của mình (D-15: cùng nhãn subdomain,
`*.tsudev.com` chỉ còn 301). Zone `tsumind.com` đã active (NS Cloudflare, Email Routing, TLS Full strict, WAF) nhưng **chưa có bản
ghi web nào** - không ai gắn thì mục B9 của phiếu TM7 kẹt mãi ở điều kiện "host mới trả 200".

## 1. Tên miền của repo này (kiểm kê API + DoH 01/12/2026)

| Host cũ | Host mới | Loại tài nguyên | Cấu hình |
| --- | --- | --- | --- |
| `files.tsudev.com` | `files.tsumind.com` | Worker custom domain `tsufiles` | `website/wrangler.jsonc` |

Lưu ý riêng:

- Mã còn tham chiếu `swico.tsudev.com`, `trafficmonitor.tsudev.com` (liên kết chéo) - đổi theo khi host đích bật, không tự đoán host.

## 2. Việc cần làm

> **Chế độ 6b (phiếu chủ):** phiên điều phối có thể đã gắn hộ domain bằng API. Kiểm trước: `curl -sI https://<host>.tsumind.com`.
> Nếu đã gắn: bỏ bước gắn, nhưng **BẮT BUỘC** thêm dòng custom domain mới vào wrangler/cấu hình Pages của repo TRƯỚC lần deploy kế
> (deploy từ cấu hình cũ có thể gỡ domain vừa gắn), rồi làm tiếp các bước còn lại.

- [ ] **Gắn song song** tên miền mới cạnh tên cũ (KHÔNG xoá tên cũ):
  - Worker: thêm `{ "pattern": "<host>.tsumind.com", "custom_domain": true }` vào `routes` cạnh dòng cũ trong wrangler (wrangler tự tạo
    DNS + chứng chỉ; zone `tsumind.com` cùng tài khoản Cloudflare - đã đo).
  - Pages: thêm custom domain `<host>.tsumind.com` vào dự án Pages (API `pages/projects/<tên>/domains` hoặc dashboard); ghi tên dự án
    Pages + cách gắn vào tài liệu triển khai của repo để lần sau không phải dò.
  - R2: *Bucket → Settings → Custom Domains*.
- [ ] **Deploy bằng token của dự án** (`~/.config/tsumind/<repo>-cloudflare.env`, `KEY=VALUE`, 600) qua script deploy có bước kiểm chỉ-đọc.
  KHÔNG `wrangler login`/`logout`, không dùng phiên OAuth chung. Chưa có token/thiếu quyền ⇒ ghi việc 👤 vào `logs/STATE.md` với đúng
  quyền cần (`Workers Scripts:Edit` + `Workers Routes:Edit` trên zone `tsumind.com`, hoặc `Cloudflare Pages:Edit`) rồi làm phần mã trước.
- [ ] **Kiểm (P1-T40):** `curl -sI https://<host>.tsumind.com` trả **cùng mã** với host cũ, chứng chỉ khớp tên, có header bảo mật
  (HSTS do zone quyết - không tự thêm `preload`); nội dung trang giống host cũ.
- [ ] **Ứng dụng nhận cả hai tên** (giữ tên cũ tới TM11, gắn `TMNC-EXCEPTION`): CSP, CORS, OAuth redirect, danh sách host tin cậy,
  origin WebSocket/WebAuthn nếu có.
- [ ] **Bật B9** (phiếu TM7 của repo): canonical, `og:url`, `sitemap.xml`, `robots.txt`, link trong app/README/manifest đổi sang host mới
  qua MỘT chỗ cấu hình. Tên cũ vẫn phục vụ được.
- [ ] **Danh sách miễn trừ 301**: liệt kê mọi tiền tố đường mà bản app ĐÃ CÀI còn gọi vào host cũ (updater, API, tải tệp, kho gói).
  Phiên điều phối dùng danh sách này khi bật 301 `tsudev.com` → `tsumind.com` (TM10). Không có thì ghi "không có".
- [ ] Điền mục 5, nhắn phiên `tsudev-standards` (ListAgents → SendMessage; không có phiên thì để phiếu, phiên điều phối đo định kỳ).

## 3. KHÔNG được làm

- Không gỡ custom domain/route `*.tsudev.com`, không tự đặt 301 trên `tsudev.com` (phiên điều phối làm ở TM10 qua `tsumind-infra`).
- Không sửa bản ghi DNS/rule zone `tsumind.com` bằng tay hay từ repo này (IaC ở `tsumind-infra`); cần rule zone ⇒ nhắn phiên điều phối.
- Không gắn host nằm sau Cloudflare Access trước khi phiên điều phối xác nhận hostname mới đã vào ứng dụng Access.
- Không in/ghi giá trị token; không tạo/xoay token nền tảng. Không đổi tên repo/org; tên `tsudev*` cũ vẫn bất khả xâm phạm.

## 4. Tiêu chí nghiệm thu

- [ ] Mọi host mục 1: `curl -sI https://<host>.tsumind.com` = mã như host cũ, chứng chỉ hợp lệ - dán bảng đo vào mục 5.
- [ ] Host cũ `*.tsudev.com` vẫn chạy như trước.
- [ ] Build/test/cổng kiểm của repo xanh; `check-naming.sh` không báo tên mới sai.
- [ ] Mục B9 phiếu TM7 đánh dấu xong (hoặc ghi lý do chờ); danh sách miễn trừ 301 đã gửi.

## 5. Kết quả xử lý (agent repo `tsufiles` điền)

- 01/12/2026 - tsufiles-7b: `curl -sI https://files.tsumind.com` = 000 (chưa gắn, chế độ 6b chưa chạy cho host này).
  - Mã (PR `feat/tmd1-files-tsumind-com`): `website/wrangler.jsonc` thêm route `files.tsumind.com` cạnh `files.tsudev.com`
    + ghim `account_id` (cùng tài khoản zone `tsumind.com`); script `tools/deploy-website.sh` (token dự án, `--kiem` chỉ
    đọc, kiểm curl mọi host sau deploy); hướng dẫn tạo token ở `website/README.md`. Wrangler `--dry-run` đạt.
  - 👤 **Chưa deploy**: chưa có `~/.config/tsumind/tsufiles-cloudflare.env` (quyền: Account Workers Scripts Edit + Account
    Settings Read; Zone Workers Routes Edit + Zone Read trên `tsudev.com`, `tsumind.com`). Có tệp ⇒ `tools/deploy-website.sh`.
    Hoặc phiên điều phối gắn hộ domain theo 6b - khi đó PR này vẫn phải gộp TRƯỚC lần deploy kế.
  - **Danh sách miễn trừ 301** (bản đã cài gọi host cũ):
    - `files.tsudev.com/phien-ban.json` - **BẮT BUỘC miễn trừ**: bản 2.4.1-vn.1 tải bằng `HttpClientHandler { AllowAutoRedirect = false }`
      (`VersionGate.FetchAsync`) ⇒ 301 làm cổng cập nhật bắt buộc mất tín hiệu âm thầm.
    - `files.tsudev.com/`, `/ung-ho/` và trang khác: chỉ mở bằng trình duyệt (2.4.0, 2.4.1) - 301 được.
    - `tsudev.com` (trang chủ hệ sinh thái): mở trình duyệt - 301 được.
    - Tệp cài/cập nhật tải từ GitHub Releases, không qua `*.tsudev.com`.
  - B9 (phiếu TM7): CHỜ host mới trả 200 sau deploy.
- 01/12/2026 - chủ dự án chốt phương án (a): KHÔNG có token dự án; phiên điều phối gắn domain + deploy hộ bằng token
  điều phối (phiếu tsudev-standards `20261201-TMD1b`). Script nhận tệp token qua `TSUFILES_CF_ENV`, không còn đường cứng.

## Ghi chú phiên điều phối (01/12/2026, TMD1)

- ĐÃ DEPLOY HỘ (TMD1b, phương án a): `tools/deploy-website.sh` từ `origin/main` (gồm #156, f1b6deab) trong worktree sạch; Worker `tsufiles` version `215e7d44`, routes `files.tsudev.com` + `files.tsumind.com`. ĐẠT P1-T40; `/phien-ban.json` 200 ở cả hai host.
- ĐÃ đưa `files.tsudev.com` + `/phien-ban.json` vào `exempt_host_paths` (`tsumind-infra/iac/zone-tsudev/zone.json`) - miễn trừ theo host+đường dẫn, áp TRƯỚC khi host vào `redirect_ready_hosts`. B9 làm được ngay.
