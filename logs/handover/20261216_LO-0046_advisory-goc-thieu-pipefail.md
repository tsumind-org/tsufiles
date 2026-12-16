# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - advisory-goc.yml nuốt lỗi `gh api` (thiếu pipefail) - job xanh với danh sách rỗng giả

- **Mã phiếu**: LO-0046
- **Từ**: tsumind-org/tsumind-standards (rà độc lập PR #448, KN-0064) - **Đến**: tsumind-org/tsufiles
- **Thời điểm**: 16/12/2026
- **Trạng thái**: HOÀN THÀNH (16/12, PR #352 đã gộp)
- **Ưu tiên / hạn**: cao - workflow theo dõi bảo mật có thể im lặng bỏ sót advisory

## 1. Bối cảnh

`.github/workflows/advisory-goc.yml` (PR #352), bước `kiem`: `gh api --paginate ... | python3 -I -c '...' > adv.json`. Bước không khai `shell:`
nên GitHub chạy `bash -e {0}` - KHÔNG có `pipefail` (chỉ `shell: bash` khai rõ mới là `bash --noprofile --norc -eo pipefail {0}`).
`gh api` lỗi (mạng, rate limit, 404 khi gốc đổi tên, đứt giữa phân trang) ⇒ python nhận stdin rỗng/thiếu ⇒ `[]` ⇒ script báo "không có gì
mới", job XANH, advisory bị bỏ sót mà không ai biết.

## 2. Việc / đề xuất cụ thể

- [ ] Thêm `defaults: run: shell: bash` cấp workflow (hoặc `set -o pipefail` đầu bước).
- [ ] Ghi `gh api` ra tệp `adv.jsonl` trước rồi python mới đọc tệp (xem mẫu bộ quy ước `templates/advisory-goc/advisory-goc.yml` từ `v13.100.0`).
- [ ] Tuỳ chọn: chuyển sang mẫu chung (thêm `"goc": "KnifeLemon/Filee"` vào `docs/upstream-advisories.json`; script mẫu lọc thêm `@`, `#`, Markdown,
      kiểm khuôn GHSA/thẻ, mã thoát 0/3/2 theo `GIT_WORKFLOW.md` 4.8).

## 3. Bằng chứng

- Tài liệu GitHub Actions: shell `bash` mặc định khi không khai là `bash -e {0}`; khai `shell: bash` thì thêm `-o pipefail`.
- Rà độc lập (subagent opus) PR tsumind-standards #448, phát hiện mức Cao trên mẫu chép từ #352.

## 4. Bài học rút ra

- Ống dẫn trong `run:` không khai `shell: bash` không có `pipefail`: lệnh bên trái lỗi vẫn xanh. Mọi workflow "chỉ kiểm" lấy dữ liệu qua ống dẫn phải
  khai shell hoặc ghi ra tệp trước.

## 5. Phương án và lý do (bắt buộc với phiếu XD)

Không áp dụng.

## 6. Tiêu chí xong

- Workflow trên `main` khai `shell: bash` (hoặc pipefail); thử `workflow_dispatch` với `goc` sai tạm thời trên nhánh cho job đỏ.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: PR #352 - `defaults.run.shell: bash` và ghi kết quả `gh api` ra tệp trước khi đưa vào python; `actionlint` sạch.
- **Ngày**:
- **Ghi chú cho phiên gửi**:
