# PHIẾU BQ1 - Trang "Bản quyền": tác giả, đồng tác giả, contributors, các phiên bản

- **Mã phiếu**: 20261125-BQ1 - **Từ**: phiên `tsudev-7d` (repo tsudev), 25/11/2026 - **Trạng thái**: HOÀN THÀNH
- **Phiếu gốc**: `~/projects/tsudev/logs/handover/20261125-ECO1_nhan-open-private-ho-so-ung-ho-go-pro.md` (mục 1.2, 5)
- **Yêu cầu chủ dự án (25/11/2026)**: minh bạch quyền tác giả - người dùng phân biệt được sản phẩm do cá nhân/cộng đồng
  xây; đáp ứng điều khoản giấy phép và pháp luật về quyền tác giả.

## Việc

1. **files.tsudev.com/ban-quyen** hiện ĐẦY ĐỦ:
   - Tác giả: TsuDEV (Nguyễn Trang Tình Sử) - repo `tsudev-org/tsufiles`.
   - Đồng tác giả: repo gốc mà TsuFiles fork (xem NOTICE/README của repo) - tác giả gốc là ĐỒNG TÁC GIẢ.
   - Contributors: danh sách tài khoản GitHub có đóng góp ở repo gốc VÀ repo `tsudev-org/tsufiles` (ảnh đại diện, tên, liên kết hồ
     sơ, số commit), lọc bot (`[bot]`, dependabot, github-actions).
   - Các phiên bản: danh sách Release (tag, ngày DD/MM/YYYY, liên kết ghi chú phát hành), đánh dấu bản mới nhất.
2. **Nguồn số liệu (0 đồng, không gọi GitHub lúc người dùng mở trang)**: script gọi GitHub REST
   `GET /repos/{owner}/{repo}/contributors` + `/releases` (trong CI dùng `GITHUB_TOKEN`), ghi JSON vào repo; Action
   hằng tuần mở PR khi đổi (ghim SHA action, quyền tối thiểu). Không có web thì nhúng vào màn hình "Giới thiệu/Bản
   quyền" của app.
3. Giữ nguyên NOTICE/LICENSE và ghi công tác giả gốc theo giấy phép; trang chỉ BỔ SUNG, không thay NOTICE.
4. Định dạng dòng ngắn dùng chung toàn hệ (tsudev.com hiện trên thẻ app): `Author: TsuDEV + N Contributors` - N là số
   contributor KHÁC chủ dự án (đếm cả repo gốc).
5. Giao diện theo `.standards` (Sáng · Tối · Hệ thống, tương phản AA), không ghi "do AI".

## Kết quả xử lý

- 25/11/2026 - tsudev-7d: mở phiếu.
- 10/12/2026 - tsufiles-c6: tiếp nhận lời nhắc (chủ dự án nhắc lại 10/12). Trang `/ban-quyen/` hiện chỉ có giấy phép + bên thứ ba ⇒
  lập **Phase BQ1** trong `docs/PLAN.md` (script dữ liệu + 4 khối + workflow tuần), làm trước REL1 R2c. Trạng thái: ĐANG XỬ LÝ.
- 10/12/2026 - tsufiles-c6: **HOÀN THÀNH**. #253 (script `website/scripts/tac-gia.mjs`, JSON + 85 ảnh đại diện tự lưu cùng nguồn,
  `/ban-quyen/` 4 khối Tác giả / Đồng tác giả / Người đóng góp / Các phiên bản + nguồn dữ liệu và cách yêu cầu gỡ, `/privacy/` thêm
  một mục) và #254 (`.github/workflows/tac-gia.yml` hằng tuần, đẩy nhánh `tu-dong/tac-gia` + kích check bắt buộc bằng
  workflow_dispatch; repo tắt "Actions tạo PR" ⇒ link compare). Production: "Tác giả: TsuMIND + 85 người đóng góp" (đếm cả
  KnifeLemon/Filee, lọc bot + tài khoản công cụ `claude`/`copilot`). LICENSE/THIRD-PARTY-NOTICES giữ nguyên. Phiếu WEB-0017 tới
  tsumind HOÀN THÀNH (`/apps` hiện 85).
