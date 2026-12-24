# ADR-0007: Code owner chỉ cho vùng nhạy cảm, agent tự gộp PR của phiên

- **Trạng thái**: Chấp nhận - chủ dự án chọn 01/12/2026 (phương án "Thu hẹp CODEOWNERS").
- **Thay đổi bảo mật**: nới duyệt người cho mã thường (`SECURITY_BASELINE.md` mục 12.4 - cần ADR + chủ dự án duyệt;
  chủ dự án duyệt bằng chính PR thêm ADR này vì PR đó sửa `.github/CODEOWNERS`).

## 1. Bối cảnh

- Ruleset "Bảo vệ main" bắt buộc duyệt của code owner. Sau phiếu ACC1R (#152) code owner là team
  `@tsumind-org/chu-so-huu`, chỉ có tài khoản `nguyentrangtinhsu` - không đăng nhập trên máy agent.
- Agent mở PR bằng tài khoản `tsumind-tsudev`; GitHub không cho tác giả tự duyệt PR. Mọi PR, kể cả chỉ sửa tài liệu
  (`logs/STATE.md`), đều phải chờ chủ dự án thao tác tay.
- Chủ dự án uỷ quyền 01/12/2026: agent được tự xử lý, sửa và gộp các PR do chính phiên agent mở; PR/mục do tài khoản
  không đăng nhập trên máy đưa vào thì agent phải thống kê và xin ý kiến.

## 2. Quyết định

1. `.github/CODEOWNERS` bỏ dòng `*`; chỉ giữ code owner cho vùng nhạy cảm: `.github/` (gồm chính CODEOWNERS và
   workflow), định danh fork + đường cập nhật + kiểm chữ ký (`ForkDefaults.cs`, `Core/Updates/`, `UpdateService.cs`,
   `UpdateSignature.cs`, `Authenticode.cs`, `phien-ban.json`, `Directory.Build.*`), chuỗi cung ứng
   (`Directory.Packages.props`, `global.json`, `build/`, `installer/`, `packaging/`, `engines/`, script ký/tải engine,
   `tools/signpath/`), bản quyền và chính sách (`LICENSE`, `THIRD-PARTY-NOTICES.md`, `SECURITY.md`,
   `CODE_SIGNING_POLICY.md`, `docs/adr/`), kênh ủng hộ (đã gỡ 24/12/2026, ADR-0047 bộ quy ước), `website/wrangler.jsonc`.
2. Ruleset giữ nguyên: check bắt buộc (`build`, gitleaks), cấm force-push/xoá `main`, `require_code_owner_review`.
3. PR không chạm vùng trên: agent gộp khi mọi check bắt buộc xanh, KHÔNG `--admin`, KHÔNG dùng tài khoản thứ hai để
   tự duyệt (không duyệt bằng `tsudev-tsudev` giữ tên hay `nguyentrangtinhsu`).
4. PR của tài khoản/bot không đăng nhập trên máy (vd. Dependabot, người đóng góp ngoài): agent KHÔNG tự gộp; thống kê
   và gợi ý cách xử lý cho chủ dự án.

## 3. Hệ quả

- Lỗi logic ở mã thường có thể vào `main` mà không có người duyệt; chặn bằng test, `dotnet format`, CodeQL, gitleaks,
  GitGuardian. Bản phát hành vẫn qua workflow `release.yml` (vùng có code owner) và khoá ký không nằm trong repo.
- Thêm vùng nhạy cảm mới (vd. thư mục ký mới) thì phải bổ sung CODEOWNERS trong cùng PR.
- Thu hồi: chủ dự án khôi phục dòng `* @tsumind-org/chu-so-huu`.
