# Sự cố CI: PR không có run, run kẹt hoặc bị huỷ

Quy trình cho chủ dự án và agent khi CI của PR không chạy hoặc không xong. Script: `tools/kich-lai-ci.sh`. Bài học gốc:
PR #194, #195 (03/12/2026) không có run nào suốt sự cố "Incident with Webhooks and Actions" của GitHub; ruleset bắt buộc
check xanh nên không gộp được.

## 1. Nhận dạng

| Triệu chứng | Nguyên nhân thường gặp | Xử lý |
| --- | --- | --- |
| PR mở > 10 phút, 0 run Actions (có thể vẫn có check ứng dụng ngoài như GitGuardian), `mergeStateStatus` = `BLOCKED` | GitHub rơi sự kiện `pull_request` (sự cố Webhooks/Actions) | Mục 2 |
| Run `queued` rất lâu, không runner nhận | Sự cố Actions hoặc hết lượt runner (ARM, Windows) | Chờ, mục 2 bước 1 |
| Run `cancelled` trên `main` hoặc nhánh | Cơ chế `concurrency`: lần đẩy/gộp mới huỷ run cũ của cùng nhánh | Không phải lỗi: xem run của commit mới nhất |
| Job đỏ do runner (mạng, tải gói, "Resource busy", runner mất kết nối), lỗi không lặp lại | Chập chờn của runner | `gh run rerun <id> --failed` một lần; đỏ lại thì là lỗi thật |
| Job đỏ lặp lại cùng chỗ | Lỗi thật trong mã/workflow | Đọc log job, sửa, đẩy lại |

## 2. PR không có run (sự kiện bị rơi)

1. Kiểm: `tools/kich-lai-ci.sh` (chế độ chỉ báo). Script đọc `githubstatus.com` (Actions/Webhooks/Pull Requests/Git
   Operations/API) và liệt kê PR của tài khoản agent đứng yên quá 10 phút mà commit đầu thiếu check của một workflow bắt
   buộc (kiểm theo TÊN check: `changes` cho `ci.yml`, `Quét lộ bí mật (gitleaks)` cho `security.yml`; không dựa vào bộ lọc
   `head_sha` của API runs - nó trễ đúng lúc sự cố). Ghi một dòng vào `logs/STATE.md` (PR nào, vì sao).
2. Kích lại: `tools/kich-lai-ci.sh --lam` (hoặc `--lam <số PR>`), rồi kiểm trong 3 phút phải thấy run.
   - GitHub còn sự cố: script chạy tay `ci.yml` + `security.yml` (hai workflow tạo check bắt buộc `build`, `Quét lộ bí mật
     (gitleaks)`) bằng `gh workflow run --ref <nhánh>`. Lệnh đi qua API, không qua hàng đợi webhook, nên vẫn tạo run trong
     lúc sự cố; run gắn SHA đầu nhánh nên ruleset tính (tsulink, phiếu KN3 bộ quy ước). Điều kiện: workflow ở nhánh đó có
     `workflow_dispatch:` (có từ #196). Actions sập hẳn thì run có thể nằm `queued`: chờ, không chạy tay lặp lại.
   - GitHub ổn: đóng rồi mở lại PR (không đổi mã, không commit) để GitHub phát lại sự kiện `pull_request`.
3. Vẫn không có run (mã thoát 3): đẩy một commit rỗng lên nhánh PR (`git commit --allow-empty -m "ci: kích lại CI sau
   sự cố GitHub"` rồi `git push`) - tạo sự kiện mới (`synchronize`), nhưng chạy lại cả CI. Vẫn không được: báo chủ dự án kèm
   link PR và mục trạng thái GitHub; không thử thêm cách khác.

## 3. Không làm

- **Không** gộp bằng `--admin`, không thêm `bypass_actors` cho ruleset, không tắt check bắt buộc "tạm thời": gộp mã chưa
  kiểm là hạ tư thế bảo mật (`SECURITY_BASELINE.md` 12.4) - cần ADR + chủ dự án duyệt.
- **Không** nhờ phiên agent khác duyệt/gộp hộ PR mình bị chặn (lách quyền chéo phiên).
- **Không** dựng runner tự host hay CI thứ hai để "vượt" sự cố: runner tự host vẫn nhận việc qua dịch vụ Actions; check
  từ hệ khác không thay được check bắt buộc của ruleset.
- **Không** đẩy commit liên tục để "đánh thức" CI: mỗi lần đẩy chạy lại cả CI (khoảng 80 phút) và huỷ run trước.

## 4. Giảm thiệt hại lâu dài

- CI ngắn hơn thì hàng đợi sau sự cố tan nhanh hơn: Phase CI1 trong `docs/PLAN.md` (đường nhanh cho PR chỉ sửa tài
  liệu/`.standards`, thu gọn test giao diện).
- Gom thay đổi `logs/` vào lần đẩy cuối của PR (mỗi lần đẩy là một vòng CI).
