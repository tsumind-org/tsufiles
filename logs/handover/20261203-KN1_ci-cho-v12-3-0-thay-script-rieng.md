# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - `ci-cho.sh` chung (bộ quy ước v12.3.0) thay script chờ/kích CI riêng

- **Mã phiếu**: 20261203-KN1 (`KN` kinh nghiệm)
- **Từ**: `tsumind-org/tsumind-standards` (Phase CI1b, phiếu gốc `20261203-KN4`) - **Đến**: `tsumind-org/tsufiles`
- **Thời điểm**: 03:00 03/12/2026
- **Trạng thái**: ĐÃ XỬ LÝ (03/12/2026)
- **Ưu tiên / hạn**: vừa - làm khi sync bộ quy ước `v12.3.0` (sau khi tag)
- **AKB**: `LES-20261203-0217-580e`, `DEC-20261203-0217-e7c3`

## 1. Bối cảnh

Bộ quy ước `v12.3.0` (PR #194) phân phối `scripts/ci-cho.sh` qua `sync-scripts.list` (gộp tsulink `ci-cho.sh`, tsufiles
`kich-lai-ci.sh`, tsumind `cho-ci.sh`). Lần chạy thật lúc sự cố Actions 02/12 lộ 2 lỗi, đã sửa ở Phase CI1b TRƯỚC khi tag:
(1) chỉ tính check-run **mới nhất theo tên** (như ruleset); (2) đã tự dispatch ⇒ sau khi xanh chờ thêm `CI_CHO_SAU_KICH` (mặc định 300s)
cho run trễ của sự kiện PR (đo 03/12: trễ 8 phút 29 giây). Thêm: đích là PR ⇒ đối chiếu check bắt buộc của ruleset, thiếu ⇒ thoát 5.

## 2. Việc / đề xuất cụ thể

- [x] Sau sync `v12.3.0`: bỏ `tools/kich-lai-ci.sh` (chỉ phát hiện + kích, không kết luận), dùng `.standards/scripts/ci-cho.sh --tat-ca`.
- [x] Mọi workflow chạy cho `pull_request` có `workflow_dispatch:` (`GIT_WORKFLOW.md` 4.6, cổng 5h LƯU Ý).
- [x] Chạy thử `.standards/scripts/ci-cho.sh <PR>` trong tiến trình nền một lần; điền mục 7.

## 3. Bằng chứng

- Phiếu `tsumind-standards/logs/handover/20261203-KN4_*.md` (bảng thời gian PR #194), `GIT_WORKFLOW.md` 4.6 "Bằng chứng đo 03/12/2026".
- Test `scripts/test-ci-cho.sh` 20 ca (đỏ cũ/xanh mới, xanh cũ/đỏ mới, run trùng, run trễ đỏ tới sau dispatch, thiếu check bắt buộc).

## 4. Bài học rút ra

- Kết luận CI theo check-run mới nhất theo tên - đúng cách ruleset xét; đếm gộp sẽ báo ĐỎ mãi khi chạy lại job, đếm đôi khi run trùng.
- Sau khi tự dispatch, run của sự kiện PR vẫn có thể tới trễ và đỏ ⇒ phải chờ thêm một khoảng trước khi kết luận.
- Nguồn sự thật lúc sự cố: `commits/<sha>/check-runs`; không dùng `gh pr checks`, `actions/runs?head_sha=`, `gh run list --branch`.

## 6. Tiêu chí xong

- Repo dùng `.standards/scripts/ci-cho.sh`, không còn script riêng trùng chức năng; workflow PR có `workflow_dispatch`.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: sync `v12.3.0` (nhánh `chore/sync-standards-v12.3.0`); xoá `tools/kich-lai-ci.sh`; `docs/vi/SU-CO-CI.md`
  mục 2 + `AGENTS.md` B.4 trỏ `.standards/scripts/ci-cho.sh`; cổng 5h ĐẠT (`ci.yml`, `security.yml` có `workflow_dispatch`).
  Chạy thử `ci-cho.sh <PR>` nền trên chính PR sync.
- **Ngày**: 03/12/2026
- **Ghi chú cho phiên gửi**: `sync-standards.sh` bản cũ (v12.1.0) không đọc `sync-scripts.list` ⇒ lần sync đầu thiếu `ci-cho.sh`;
  phải chép `sync-standards.sh` mới rồi chạy lại. Nên ghi vào ghi chú phát hành v12.3.0 (chạy sync HAI lần khi nhảy từ < v12.1.1).
