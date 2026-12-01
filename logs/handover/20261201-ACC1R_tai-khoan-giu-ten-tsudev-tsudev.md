# PHIẾU BÀN GIAO - D-19: tài khoản giữ tên `tsudev-tsudev`, gỡ phụ thuộc tên người trên GitHub

- **Mã phiếu**: 20261201-ACC1R
- **Từ**: phiên điều phối `tsumind-standards` (projects-40) - **Đến**: phiên repo `tsufiles`
- **Thời điểm**: 01/12/2026
- **Trạng thái**: XONG 01/12/2026
- **Nguồn**: bộ quy ước `v10.8.0` - `TSUMIND_MIGRATION.md` mục 0.6.2 (D-19), `GIT_WORKFLOW.md` mục 7; phiếu gốc ACC1 ở repo standards

## 1. Bối cảnh (đo 30/11-01/12/2026)

- Tài khoản làm việc của chủ dự án (id `291851597`) nay tên **`tsumind-tsudev`**. Tên **`tsudev-tsudev`** nay là **tài khoản giữ tên**
  khác (id `245447864`, trước là `b4djl1h`): `@tsudev-tsudev` / `github.com/tsudev-tsudev` KHÔNG còn là chủ dự án.
- Chuyển hướng `github.com/tsudev-tsudev/<repo cũ>` vẫn 301 - chỉ chết nếu có repo CÙNG TÊN dưới `tsudev-tsudev`.
  `MUST NOT` tạo/fork/đổi tên repo nào thành tên cũ ở đó.
- Nhãn `gh` trên máy lệch: `gh auth token --user tsudev-tsudev` = tài khoản `tsumind-tsudev`. Kiểm tên thật bằng `gh api user -q .login`.
- Nguyên tắc mới: `CODEOWNERS`, ruleset bypass, URL updater/manifest/tài liệu tải về chỉ dùng team/org
  (`@tsumind-org/chu-so-huu`, `github.com/tsumind-org/<repo>`), không tên người. Cổng `check-standards.sh` mục 5c cảnh báo
  (cần `sync-standards.sh --ref v10.8.0` sau khi bản này phát hành).
- Đo lại: `~/projects/tsudev-standards/tsudev-standards/scripts/b11/gh-url-audit.sh --owner tsudev-tsudev --chi-tiet`.

## 2. Việc của repo này
- [ ] `.github/CODEOWNERS` (dòng 2, 4, 5...) còn `@tsudev-tsudev` - nay trỏ TÀI KHOẢN GIỮ TÊN (có quyền ghi): đổi sang
      `@tsumind-org/chu-so-huu` ở PR riêng (mẫu: tsutramon#113, tsumind-standards#112). Chủ dự án duyệt.
- [ ] Kiểm `GH_TOKEN=$(gh auth token --user tsudev-tsudev) gh api repos/tsumind-org/tsufiles/codeowners/errors` = 0 sau merge.
- [ ] Rà tài liệu chữ ký mã/vai trò (nếu có) ghi `@tsudev-tsudev` như người duyệt/ký: đổi sang `@tsumind-tsudev` (người thật) hoặc team.

## 3. Ràng buộc

- Lịch sử (nhật ký phiên, ADR, CHANGELOG, `.handoff/` cũ) GIỮ NGUYÊN - không viết lại quá khứ.
- `CODEOWNERS`, `NOTICE`, `LICENSE`, dòng bản quyền bị cổng "Bảo vệ bản quyền" chặn ⇒ PR riêng, chờ chủ dự án duyệt; KHÔNG Approve
  bằng tài khoản `nguyentrangtinhsu`, không lách cổng.
- Updater: đổi tiền tố tin cậy chỉ khi manifest ký mới đã phát hành ở URL mới; giữ test âm. KHÔNG xoay khoá ký.
- Không in token; `GH_TOKEN=$(gh auth token --user tsudev-tsudev) <lệnh>` (nhãn này = tài khoản `tsumind-tsudev`).
- Xong: cập nhật STATE của repo, đánh dấu phiếu XONG, nhắn phiên điều phối `projects-40` (hoặc ghi STATE để phiên sau đọc).

## Kết quả xử lý

- 01/12/2026 - tsufiles-7b: mục 2 dòng 1 ĐÃ CÓ PR **#152** (`chore/acc1-codeowners`, mở 30/11, đổi cả 6 dòng `CODEOWNERS`
  sang `@tsumind-org/chu-so-huu`) - 👤 chủ dự án duyệt rồi gộp; sau gộp kiểm `codeowners/errors` = 0. Mục 2 dòng 3: chỉ
  còn `AGENTS.md` B.1 "Người liên hệ" ghi `tsudev-tsudev` ⇒ đổi sang `tsumind-tsudev` (PR `chore/sec2-acc1r-do-01-12`);
  `allowlist-legacy.txt` giữ (miễn trừ cho lịch sử). Phiếu còn MỞ tới khi #152 gộp.
- 01/12/2026 - tsufiles-7b: #152 gộp (`b0dcfb64`), `codeowners/errors` = 0; #155 (ADR-0007) thu hẹp code owner về vùng nhạy cảm. XONG.
