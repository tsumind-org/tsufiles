# PHIẾU KN-0054 - workflow-dinh-ky-chi-kiem-mo-issue

- **Mã phiếu**: KN-0054
- **Trạng thái**: XONG (11/12/2026, #276)
- **Từ**: `tsumind-org/tsumind-standards` (phiên điều phối, phiếu gốc KN-0053) - **Thời điểm**: 11/12/2026
- **Ưu tiên**: thường - trước lần đổi dữ liệu đầu tiên của workflow chụp số liệu bản quyền (BQ1)

## 1. Việc cần làm

Bộ quy ước `v13.84.0` thêm `GIT_WORKFLOW.md` mục 4.8: workflow dữ liệu định kỳ `MUST` chỉ kiểm + mở issue, không để
`github-actions[bot]` commit + mở PR (commit của bot trượt cổng tài khoản máy của `duyet-pr.py`, repo thường tắt quyền Actions tạo PR).

- [ ] Nếu repo có workflow chụp số liệu GitHub (BQ1, mẫu tsutramon #119) hoặc job định kỳ tự commit: đổi sang khuôn mới, mẫu
      `.standards/templates/workflow-chi-kiem/chi-kiem-mo-issue.yml` (gốc lotus-share #169). Quyền job chỉ `contents: read` + `issues: write`.
- [ ] Sau khi gộp: chạy `workflow_dispatch` một lần và thử cả nhánh lệch.

## 2. Bài học rút ra

Job CI tự commit xung đột với cổng "chỉ duyệt PR của tài khoản máy"; chọn từ đầu ai là tác giả commit.

## 3. Kết quả

Đổi `tac-gia.yml` sang khuôn chỉ-kiểm (#276, rà độc lập opus ĐẠT, quyền `contents: read` + `issues: write`). `workflow_dispatch` chạy
xanh, nhánh lệch mở issue #277 (nhãn `ban-quyen-lech`) - nhánh khớp chưa gặp thật. Việc còn: cập nhật dữ liệu `/ban-quyen/` trên máy rồi đóng #277.
