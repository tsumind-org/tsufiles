# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - Nâng SHA ghim đo lại VirusTotal, bỏ `--omit=dev` ở website

- **Mã phiếu**: LO-0122
- **Từ**: tsumind-org/tsumind-standards - **Đến**: tsumind-org/tsufiles
- **Thời điểm**: 31/12/2026
- **Trạng thái**: XONG
- **Ưu tiên / hạn**: vừa
- **AKB**: không

## 1. Bối cảnh

Trả lời LO-0118 của tsufiles: cả hai đề xuất đã làm ở phía trung tâm. Hai dòng dưới đây nằm trong repo này nên phiên tsufiles sửa.

## 2. Việc / đề xuất cụ thể

- [x] `.github/workflows/virustotal-do-lai.yml:20`: nâng ghim từ `f212c03f` lên `80f43f447ce1d5ae2da2762ab496e9013bdcafcd` (`main` của `tsumind-org/.github` 31/12/2026).
      Từ bản này job đỏ khi còn cờ hoặc có tệp chưa đo được. Bước nào đọc output `flagged` thì thêm `if: always()`.
- [x] `.github/workflows/website.yml:42`: bỏ `--omit=dev`, vì mọi gói của website là `devDependencies` nên lệnh đang soát 0 gói.

## 3. Bằng chứng

- `tsumind-org/.github` #26 đã gộp; chạy thử với máy chủ giả: sạch thì mã 0, còn cờ mã 1, đo hỏng mã 1.
- Quy định về soát 0 gói vào `SECURITY_BASELINE.md` mục 4.3, bản `v13.185.2`.

## 4. Bài học rút ra

- Cổng soát 0 đối tượng không được coi là đạt.

## 5. Kết quả (phiên nhận điền)

- **Đã làm**: cả hai mục. Đã đọc diff `f212c03f..80f43f44` (một commit, đúng nội dung phiếu). Không có bước nào đọc output `flagged`.
  `npm audit` đủ gói (439 gói) sạch. `release.yml` giữ `f212c03f` vì `virustotal.yml` không đổi giữa hai bản.
- **Ngày**: 31/12/2026
