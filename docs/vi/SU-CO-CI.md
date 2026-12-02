# Sự cố CI: PR không có run, run kẹt hoặc bị huỷ

Quy trình cho chủ dự án và agent khi CI của PR không chạy hoặc không xong. Script: `.standards/scripts/ci-cho.sh` (bộ quy ước v12.3.0,
thay `tools/kich-lai-ci.sh` từ 03/12/2026 - phiếu KN1). Bài học gốc:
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

## 2. Chờ CI và PR không có run (sự kiện bị rơi)

1. Chờ/kiểm: `.standards/scripts/ci-cho.sh <số PR>` (hoặc `--tat-ca` cho mọi PR mở của tài khoản agent), chạy MỘT lần trong
   tiến trình nền - tiến trình tự báo khi thoát; không vòng `echo`/`sleep`. Script đọc check-run gắn SHA
   (`commits/<sha>/check-runs`, không dựa vào `gh pr checks` hay bộ lọc `head_sha` của API runs - chúng trễ đúng lúc sự cố),
   kết luận theo check-run MỚI NHẤT theo tên (như ruleset) và đối chiếu check bắt buộc của ruleset (`build`,
   `Quét lộ bí mật (gitleaks)`). Ghi một dòng vào `logs/STATE.md` nếu PR kẹt (PR nào, vì sao).
2. Không có check nào sau 10 phút: script tự tra `githubstatus.com` rồi chạy tay MỘT lần mọi workflow có cả
   `workflow_dispatch:` và `pull_request` (`ci.yml`, `security.yml`) bằng `gh workflow run --ref <nhánh>`. Lệnh đi qua API,
   không qua hàng đợi webhook, nên vẫn tạo run trong lúc sự cố; run gắn SHA đầu nhánh nên ruleset tính. Đã tự chạy tay ⇒
   sau khi xanh chờ thêm 5 phút cho run trễ của sự kiện PR (đo 03/12: trễ 8 phút 29 giây).
3. Mã thoát: 0 xanh · 1 đỏ (in job + dòng lỗi) · 2 hết trần chờ · 3 không có run VÀ GitHub đang sự cố (chạy lại sau khi
   hết sự cố) · 5 xanh nhưng thiếu check bắt buộc. Mã 3 kéo dài: GitHub ổn lại thì đóng rồi mở lại PR (không đổi mã) để
   GitHub phát lại sự kiện `pull_request`; vẫn không có run thì đẩy một commit rỗng (`git commit --allow-empty -m "ci: kích
   lại CI sau sự cố GitHub"`). Vẫn không được: báo chủ dự án kèm link PR và mục trạng thái GitHub; không thử thêm cách khác.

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
