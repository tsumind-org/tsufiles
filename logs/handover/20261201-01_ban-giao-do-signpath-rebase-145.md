# PHIẾU BÀN GIAO - 01/12/2026: đo tên miền, SignPath, rebase #145, phiếu ACC1R

- **Từ**: phiên `tsufiles-7b` (AKB `SES-20261201-0012-f45d`) - **Đến**: chủ dự án + phiên tsufiles kế tiếp
- **Trạng thái**: ĐÓNG 01/12/2026 - chủ dự án duyệt; #152, #155, #145, #156, #138 đã gộp

## 1. Kết quả theo yêu cầu

| # | Việc | Kết quả |
| --- | --- | --- |
| 1 | TM7b B9 | `curl -sI https://files.tsumind.com` và `https://tsumind.com` = **000** (DNS chưa phân giải) ⇒ bỏ qua, ghi STATE |
| 2 | Gộp #138 | Chưa đủ điều kiện: **#152 chưa gộp** (chờ 👤 duyệt) |
| 3 | Ngưỡng SignPath | **1/6** (giống 25/11) - không nộp; ghi phiếu SEC2 + phiếu toàn hệ `20261113-02` mục 7; hẹn 01/2027 |
| 4 | PR #145 | Rebase lên `main` (21 commit, không xung đột) ⇒ `344c3e97`; CI xanh toàn bộ; trạng thái `BLOCKED` chỉ vì cần duyệt code owner |
| + | Phiếu ACC1R (từ `projects-40`) | Việc CODEOWNERS = #152 đã có sẵn; `AGENTS.md` B.1 người liên hệ đổi sang `tsumind-tsudev`; đã nhắn `projects-40` |

## 2. 👤 Cần chủ dự án quyết định / làm

1. **Duyệt #152 trước** (bằng `tsumind-tsudev`, không dùng `nguyentrangtinhsu`): `CODEOWNERS` trên `main` vẫn là
   `@tsudev-tsudev`, nay là tài khoản GIỮ TÊN (người khác) ⇒ duyệt của chủ dự án có thể không được tính là code owner
   cho #145/#138 tới khi #152 gộp.
2. **#145 - xác nhận gỡ tính năng người dùng đang thấy** (đã duyệt kế hoạch 26/11, nhắc lại vì là thay đổi phá vỡ):
   - bỏ hẳn chuyển đổi phông chữ (ttf/otf/woff/woff2/eot/fon) và tab/preset/donut Phông chữ;
   - bỏ Ghostscript: không còn EPS/PS; `.ai` thuần PostScript báo lỗi `error.ai_postscript`; nén PDF chỉ còn PdfCompressor;
   - bỏ tạo ảnh ISO từ thư mục (DiscUtils); ISO vẫn đọc/giải nén bằng 7-Zip; kéo thư mục vào ⇒ nén ZIP;
   - di trú schema 81 xoá preset/donut dựng sẵn liên quan (preset người dùng giữ nguyên).
   Đồng ý ⇒ duyệt PR; agent phiên sau gộp khi check xanh rồi rebase nhánh G3a2.
3. Ghi chú phát hành bản kế phải nêu 3 mục gỡ trên (CHANGELOG vi/en trong #145 đã có).

## 3. Lưu ý kỹ thuật

- Máy WSL 7 GB: chạy cả `TsuFiles.Engines.Tests` cục bộ bị kill (mã 137) sau ~53 phút; 2 test lỗi chỉ ở máy này do thiếu
  phông (`CadTests.Dxf_to_svg_has_paths_and_text` chữ Hàn, `AnnotationTests.A_pen_line_text_...` độ đậm mực). CI chạy đủ
  2704 test trên Windows + Linux đều xanh. Cục bộ nên lọc `--filter` theo vùng sửa.
- Worktree `../tsufiles-g3a` đang ở nhánh #145; tệp chưa theo dõi cũ `logs/handover/20261127-GH1_*.md` (bản cũ hơn
  `main` 1 dòng) đã chuyển ra scratchpad để rebase được - không cần khôi phục.
- Nhánh `feat/tg1-g3a2-bo-hwp` (worktree `../tsufiles-g3b`, schema 82) chưa đẩy - rebase sau khi #145 gộp.
