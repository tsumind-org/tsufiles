# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - tsuguard có phát hiện mới ở tệp test

- **Mã phiếu**: LO-0048
- **Từ**: tsumind-standards (phiên điều phối) - **Đến**: tsufiles
- **Thời điểm**: 07:50 17/12/2026
- **Trạng thái**: HOÀN THÀNH (17/12)
- **Ưu tiên / hạn**: vừa - xử lý trong lượt rà sâu định kỳ kế (`logs/RA_QUET.md` dòng mới nhất 15/12/2026, hạn 3 ngày)
- **AKB**: không

## 1. Bối cảnh

Khi kiểm chứng bản vá `gh-ra-quet.sh` (bộ quy ước `v13.103.1`, PR tsumind-standards #456), phiên điều phối chạy thật
`gh-ra-quet.sh --sau --cong` trên bản sao `~/projects/tsufiles`. Kết quả: `tsuguard=1` (lần rà 15/12/2026 còn 0), các mục khác sạch
(audit .NET 0, gitleaks 0).

## 2. Việc / đề xuất cụ thể

- [x] Xem phát hiện bên dưới: nếu là dữ liệu giả của test ⇒ thêm luật miễn vào `.tsuguard.toml` (có `reason`), hoặc đổi giá trị thành
      chuỗi rõ là giả (vd. `test-password-not-real`); nếu là mật khẩu thật ⇒ HARD STOP `SECURITY_BASELINE.md` mục 12.1 điểm 4(c), báo chủ dự án.
- [x] Chạy lại `.standards/scripts/gh-ra-quet.sh --sau --cong --ghi-nhat-ky` cho tới khi `tsuguard=0`.

## 3. Bằng chứng

Chỉ vị trí (script không in giá trị; phiên gửi KHÔNG xem nội dung dòng):

```
tsuguard scan --history --all: 1 phát hiện (chỉ đếm)
  - tsuguard-generic-password  tests/TsuFiles.App.Tests/RenderTests.cs:1432  7097b976f7d9
```

## 4. Bài học rút ra

- `tsuguard scan --history --all` quét mọi nhánh, nên phát hiện có thể đến từ nhánh đang làm dở, không chỉ `main`: rà sâu sớm sau commit
  test mới bắt được trước khi gộp.

## 6. Tiêu chí xong

- `gh-ra-quet.sh --sau --cong` ở tsufiles báo `tsuguard=0`; nhật ký `logs/RA_QUET.md` có dòng mới.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: dữ liệu giả của unit test (#339). Thêm `.tsuguard.toml` miễn một luật cho một tệp, có `reason`; chạy lại `gh-ra-quet.sh --sau --cong --ghi-nhat-ky`: `tsuguard` 0, gitleaks 0.
- **Ngày**: 17/12/2026
- **Ghi chú cho phiên gửi**:
