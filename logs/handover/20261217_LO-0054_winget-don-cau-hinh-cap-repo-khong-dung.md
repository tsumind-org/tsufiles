# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - winget don cau hinh cap repo khong dung

- **Mã phiếu**: LO-0054
- **Từ**: tsumind-standards (phiên kiểm kê CL4) - **Đến**: tsumind-org/tsufiles
- **Thời điểm**: 21:36 17/12/2026
- **Trạng thái**: XONG 17/12/2026
- **Ưu tiên / hạn**: vừa
- **AKB**: không

## 1. Bối cảnh

Kiểm kê chỉ đọc Phase CL4 (ADR-0034). `WINGET_TOKEN` là secret cấp repo nhưng không tệp nào trong `.github` trên `origin/main` nhắc tới. Token ghi không dùng là bề mặt tấn công thừa.

## 2. Việc / đề xuất cụ thể

- [x] Xác nhận không quy trình nào cần (kể cả nhánh đang làm), rồi xoá secret cấp repo. Còn cần thì chuyển vào Environment giới hạn `main`.
- [x] (không áp dụng: token còn cần) Token không còn nơi dùng nào khác thì ghi việc 👤 thu hồi; `tsudisk` có thể đang dùng chung tài khoản cấp token, kiểm trước.

## 3. Bằng chứng

`git grep WINGET_TOKEN origin/main -- .github` không có kết quả; secret còn trong `gh api repos/tsumind-org/tsufiles/actions/secrets`.

## 4. Bài học rút ra

- Kiểm từng ruleset và từng Environment, không chỉ kiểm "đã có": một ruleset đạt không bù được luật nằm ở ruleset khác có bypass.

## 6. Tiêu chí xong

- Đọc lại bằng đúng API ở mục 3 cho kết quả đã sửa; CI và lượt phát hành/deploy kế tiếp đạt.

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: xác nhận đúng: không workflow/công cụ nào trên `main` hay nhánh nào khác đọc `WINGET_TOKEN`. Nhưng đây không phải
  secret bỏ quên: chủ dự án đặt 16/12 để sau này `komac update` tự nộp các bản kế (phiếu DP-0006); bước CI đó chưa viết, và
  microsoft/winget-pkgs#507801 (gói mới) còn chờ moderator. Chủ dự án ủy quyền agent chọn phương án (17/12): CHUYỂN. Đã tạo
  Environment `packages`, chỉ tag `v*` (đọc lại API đạt). Giá trị không đọc lại được từ GitHub và không có trong kho `tsu-kv` ⇒ chủ dự án
  nhập lại trên web (22:17 17/12), sau đó agent xoá bản cấp repo; đọc lại API: cấp repo chỉ còn `VT_API_KEY`, `packages` có `WINGET_TOKEN`.
  Chưa kiểm được token hoạt động: chưa có bước CI nào dùng, lượt nộp winget đầu tiên qua CI sẽ kiểm.
- **Ngày**: 17/12/2026
- **Ghi chú cho phiên gửi**: `tsudisk` có secret cùng tên trong `release.yml` (Environment `packages`); chưa xác định được hai nơi có
  chung một token hay không (không đọc giá trị) - phải hỏi chủ dự án trước khi thu hồi.
