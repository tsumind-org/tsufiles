# ADR-0061: `CLAUDE.md` đi cùng repo, bỏ tầng owner (L1b)

- **Trạng thái**: CHẤP NHẬN - chủ dự án chốt bỏ tầng owner ngày 27/12/2026 (phiếu `KN-0099`), bộ quy ước `v13.175.0`
- **Ngày**: 28/12/2026
- **Thay**:
  - [ADR-0010](0010-bo-cuc-projects-va-tang-dieu-huong-agent.md) mục 3.6: hàng L1, hàng L1b, câu "Claude Code KHÔNG tự đọc `AGENTS.md`" và chỗ của L1b trong thứ tự ưu tiên.
  - [ADR-0049](0049-bo-cuc-owner-repo-cho-moi-may.md) mục 2 điểm 6.
- **Liên quan**: [`PROJECTS_LAYOUT.md`](../PROJECTS_LAYOUT.md) mục 6, `AGENT_PROTOCOL.md` mục 4.3

## 1. Bối cảnh

Đo trên Claude Code 2.1.352 ở máy `lm` ngày 27/12/2026, bằng thư mục thử có mật hiệu riêng cho từng tầng:

| Thư mục cha | Repo | `AGENTS.md` của repo được nạp |
| --- | --- | --- |
| Có `CLAUDE.md` | Chỉ có `AGENTS.md` | Không, và không có cảnh báo |
| Không có gì | Chỉ có `AGENTS.md` | Có |
| Có `CLAUDE.md` | `CLAUDE.md` có dòng `@AGENTS.md` | Có |
| Không có gì | `CLAUDE.md` chỉ ghi link Markdown tới `AGENTS.md` | Không |

Đo lại bốn ca này trên máy `dell` ngày 28/12/2026 với Claude Code 2.1.358: kết quả như trên.

- Claude Code tự đọc `AGENTS.md` chỉ khi không có `CLAUDE.md` nào ở thư mục làm việc hoặc phía trên. Máy nào có `~/projects/CLAUDE.md` thì repo thiếu `CLAUDE.md` mất toàn bộ quy tắc của mình.
- Tệp ở thư mục cha nhập một tệp nằm ngoài thư mục đang làm thì phải được duyệt bằng hộp thoại. Chưa duyệt thì không nạp, nên `@AGENTS.md` ở `~/projects` và `~/projects/<owner>` không chắc chắn.
- Worktree nằm ở `~/worktrees`, không bao giờ nhận tệp ở `~/projects`. Phần lớn việc sửa mã làm trong worktree.
- Tệp ở `~/projects` nằm ngoài git nên không tự đồng bộ giữa các máy.

## 2. Quyết định

1. Quy tắc của repo `MUST` đi cùng repo trong git. Tệp ngoài git chỉ giữ thứ mà thiếu nó việc vẫn không làm sai.
2. Repo có `AGENTS.md` thì `MUST` có `CLAUDE.md` ở gốc, gồm dòng đứng riêng `@AGENTS.md`, mục `# Compact instructions` và phần chỉ dành cho Claude Code. `MUST NOT` chép nội dung `AGENTS.md`
   sang. Mẫu: [`templates/CLAUDE.downstream.md`](../../templates/CLAUDE.downstream.md).
3. **Bỏ L1b**: `MUST NOT` tạo `CLAUDE.md` hay `AGENTS.md` ở `~/projects/<owner>/`. Chính sách của TsuMIND nằm ở bộ quy ước, tới repo qua `.standards/`. Quy tắc chung mọi owner nằm ở L0.
4. L1 còn một tệp `~/projects/CLAUDE.md`, ghi thẳng bản đồ thư mục, không nhập tệp khác, không chứa quy tắc bắt buộc.
5. Vùng mã có quy tắc riêng dùng `.claude/rules/*.md` có `paths:` khi `AGENTS.md` quá 200 dòng.
6. Cổng 5w của `check-standards.sh` kiểm điểm 2: `LƯU Ý` tới hết 31/01/2027, `TRƯỢT` từ 01/02/2027. `AGENTS.md` quá 200 dòng chỉ `LƯU Ý`. `sync-standards.sh` tạo `CLAUDE.md` khi chưa có,
   không ghi đè tệp đã có.

## 3. Phương án đã loại

| Phương án | Lý do loại |
| --- | --- |
| Một `~/projects/CLAUDE.md` chứa mọi quy tắc | Worktree và máy khác không nhận; ngoài git |
| Giữ L1b, duyệt hộp thoại nhập tệp một lần mỗi máy | Phải làm lại ở từng máy, từng thư mục; worktree vẫn không nhận |
| Bỏ `~/projects/CLAUDE.md` để `AGENTS.md` được tự đọc | Chỉ đúng khi không ai tạo lại `CLAUDE.md` ở phía trên; hỏng thì không có cảnh báo |
| Chép `AGENTS.md` thành `CLAUDE.md` | Hai bản lệch nhau dần (đã gặp) |

## 4. Hệ quả

- Repo chỉ có `AGENTS.md` thêm một tệp ngắn. Máy `lm` đã mở PR cho 26 repo của ba owner TsuMIND.
- Máy đã có `CLAUDE.md`, `AGENTS.md` ở `~/projects/<owner>/` thì so nội dung, chuyển phần còn thiếu về bộ quy ước rồi mới gỡ.
- `~/projects/CLAUDE.md` và `AGENTS.md` nằm ngoài git: đổi sang mẫu mới ở từng máy, mẫu [`CLAUDE.workspace.md`](../../templates/projects/CLAUDE.workspace.md).
