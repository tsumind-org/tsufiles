# PHIẾU XD - Đẩy toàn bộ thay đổi lên GitHub trước khi chuyển sang máy Windows mới

- **Mã**: XD (xung đột/điều phối)
- **Ngày**: 23/12/2026
- **Gửi từ**: phiên ubnd "Phase dở dang trong STATE.md" (repo `xanuicam/ubnd`)
- **Gửi tới**: phiên đang mở ở repo `tsufiles`
- **Trạng thái**: ĐÓNG

## 1. Bối cảnh

Chủ dự án yêu cầu (23/12/2026) rà `git status` và `git push` mọi repo trên máy này, để GitHub có đủ mã mới nhất và máy
Windows mới làm tiếp được. Phiên ubnd đã đẩy các repo không có phiên nào mở. Repo này có phiên của bạn đang làm, nên phiên ubnd
KHÔNG đụng vào, tránh trùng lặp và xung đột.

## 2. Tình trạng đo lúc 23/12/2026 13:30

- Nhánh `fix/tg6-le-tren-dau-scan`, 5 tệp chưa commit; không có commit cục bộ chưa đẩy.
- Kho AKB `~/agent-kb` có tệp chưa đồng bộ của phiên này: `tsufiles/sessions/SES-20261223-1305-0ebc-tiep-tg6-ocr-ban-scan.md`.

## 3. Việc đề nghị

- [x] Commit các thay đổi còn dở thành từng commit có nghĩa (`git add <tệp cụ thể>`, không `git add -A`), đẩy nhánh, mở hoặc
      cập nhật PR. Không đẩy thẳng `main`, không force-push.
- [x] Đẩy mọi nhánh cục bộ còn commit chưa có trên remote (`git log --branches --not --remotes`), hoặc ghi rõ nhánh nào cố ý bỏ.
- [x] Đóng SES khi xong rồi `akb sync --project tsufiles` để tệp SES lên GitHub.
- [x] Ghi kết quả vào mục 4, đổi Trạng thái -> ĐÓNG.

## 4. Kết quả

- 23/12/2026 13:35: đã commit 4 tệp mã và tài liệu, đẩy nhánh `fix/tg6-le-tren-dau-scan`, PR nháp #399 (chưa xong, chưa chạy test, chưa gộp).
- Không có stash; trước khi commit không có nhánh cục bộ nào còn commit chưa đẩy.
- AKB: chạy `akb sync --project tsufiles`. SES 1305-0ebc CHƯA đóng vì phiên vẫn làm tiếp TG6; phiếu đóng khi SES đóng.
- Không nằm trên GitHub, chủ dự án phải chép tay: văn bản mẫu `Downloads\test-tsufiles`, khoá ký và các tệp `~/.config/tsumind`.
- 23/12/2026 (chiều): PR #399 đã gộp vào `main`; SES 1305-0ebc đã đóng, AKB đã đồng bộ.

## 5. Bài học rút ra

Trước khi chuyển máy, mỗi phiên tự đẩy repo của mình; phiên rà toàn máy chỉ đẩy repo không có phiên mở và lập phiếu cho phần còn lại.
