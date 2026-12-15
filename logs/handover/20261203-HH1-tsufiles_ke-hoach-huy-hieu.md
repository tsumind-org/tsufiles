# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - HH1: lập "Kế hoạch huy hiệu" cho repo `tsumind-org/tsufiles`

- **Mã phiếu**: 20261203-HH1-tsufiles (`HD` + yêu cầu chủ dự án; Phase HH1 ở bộ quy ước)
- **Từ**: `tsumind-org/tsumind-standards` (phiên `tsudev-standards`) - **Đến**: `tsumind-org/tsufiles` (`~/projects/tsufiles`)
- **Thời điểm**: 03/12/2026
- **Trạng thái**: HOÀN THÀNH 16/12/2026 - bộ quy ước đã vượt 13.2.0; tiến độ huy hiệu ở `docs/PLAN.md`
- **Ưu tiên / hạn**: trung bình - lập kế hoạch trong 7 ngày (10/12/2026); hồ sơ theo hạn trong kế hoạch
- **Chuẩn**: bộ quy ước `13.2.0` - ADR-0012, `docs/CERTIFICATION.md` (PR tsumind-standards #204; trước khi gộp đọc trên nhánh `hh1-chuong-trinh-huy-hieu`)

## 1. Bối cảnh

Chủ dự án (03/12/2026): mọi lập trình viên/agent khi xây dựng dự án/sản phẩm phải có KẾ HOẠCH và QUY TRÌNH đăng ký huy hiệu/nhãn/thương
hiệu/bản quyền (OpenSSF Best Practices, Microsoft, Google, nền tảng khác); agent được tự mở trình duyệt điền đầy đủ, chính xác để hồ sơ được chấp nhận.

## 2. Việc cần làm (chỉ repo này)

- [x] 1. Thêm `## Kế hoạch huy hiệu` vào `docs/PLAN.md` theo `CERTIFICATION.md` mục 3: chọn các mã C1-C11 áp cho loại sản phẩm (mục 2),
      mỗi dòng có trạng thái, đường dẫn hồ sơ, hạn, người làm. Nền tảng đang DỪNG (Linux/macOS/iOS, ADR-0009) ⇒ không lập hồ sơ mới.
- [x] 2. Repo đã có hồ sơ OpenSSF Best Practices **16719** (passing): ghi id vào kế hoạch, giữ `docs/best-practices.*`; rà lại câu trả lời còn đúng (`repo_url`/`homepage_url` theo tên mới, CI/test còn như đã khai) - lệch ⇒ sửa hồ sơ bằng `bp-wsl.cjs fill 16719 <json>` (chạy thử trước).
- [x] 3. Hồ sơ cửa hàng/nền tảng đang có (Microsoft Store, Google Play, winget...): chuyển câu trả lời vào `docs/certification/<kenh>.md`
      (hoặc trỏ tới `docs/store/<kenh>.md` đang có) để lần sau tái dùng.
- [ ] 4. Sync bộ quy ước `13.2.0` khi đã phát hành.


## 3. Rào chắn (ADR-0012 mục 2.3-2.5, `CERTIFICATION.md` mục 4)

- Trả lời ĐÚNG SỰ THẬT kèm bằng chứng trên nhánh mặc định; chưa đạt ⇒ làm cho đạt trước rồi mới khai; không câu chữ "do AI thực hiện".
- 👤 tự đăng nhập/2FA; agent KHÔNG nhập mật khẩu, mã 2FA, thanh toán, giấy tờ tuỳ thân; không dùng tài khoản `nguoi-duyet`/`cam` trong trình duyệt.
- Công cụ OpenSSF: `~/projects/logs/tools/bestpractices/bp-wsl.cjs` (hồ sơ trình duyệt `~/.config/tsumind/bp-profile`, một tiến trình một
  lúc - lỗi profile bận ⇒ chờ). Chủ mọi hồ sơ BP: bestpractices.dev user 61041 = GitHub `tsumind-tsudev`.

## 4. Bài học rút ra

- Hồ sơ BP tra theo `repo_url`, không theo chuyển hướng GitHub (AKB `tsudev-ui-flutter#LES-20261201-0818-c974`).
- Repo bộ quy ước phải làm cho đạt 4 tiêu chí trước khi khai: phần English README/CONTRIBUTING/SECURITY, mẫu Issue báo lỗi, chính sách test
  viết ra, 0 cảnh báo phân tích tĩnh (shellcheck) - repo khác nhiều khả năng thiếu cùng các mục này.

## 6. Tiêu chí xong

`docs/PLAN.md` có mục Kế hoạch huy hiệu; hồ sơ đã có được rà lại; mục 7 điền; nhắn phiên `tsudev-standards`.

## 7. Kết quả (phiên nhận điền)

- 03/12/2026 (phiên tsufiles, nhánh `docs/hh1-ke-hoach-huy-hieu`):
  - Mục 1: `docs/PLAN.md` có `## Kế hoạch huy hiệu` - C1-C7, C9 áp (website + Windows); C8 không áp dụng (không Android); C10/C11 có phí,
    chờ 👤 chọn. C4 Microsoft Store, C9 Search Console/Bing: chưa, chờ 👤.
  - Mục 2: hồ sơ 16719 LỆCH - `homepage_url` trên trang vẫn `https://files.tsudev.com` (tên miền cũ). Đã chạy thử rồi nộp
    `bp-wsl.cjs fill 16719 docs/best-practices.json --submit`: JSON công khai nay `homepage_url = https://files.tsumind.com`,
    `repo_url` đúng, passing 100% (silver 13%). Mọi tệp bằng chứng trong câu trả lời còn tồn tại; `docs/best-practices.*` giữ nguyên chỗ.
  - Mục 3: không có hồ sơ Microsoft Store/Google Play; winget CHƯA có trong `winget-pkgs` (chờ 👤 `WINGET_TOKEN`). Mục lục hồ sơ đang có:
    `docs/certification/README.md` (trỏ `docs/best-practices.*`, `docs/store/antivirus.md`, `CODE_SIGNING_POLICY.md`...).
  - Phát hiện thêm: README hướng dẫn `scoop bucket add tsumind ...; scoop install tsudev/tsudev-files` - tên bucket không khớp, lệnh cài
    hỏng với người mới ⇒ sửa thành `tsumind/tsudev-files` (README.md, README.en.md).
  - Mục 4: chờ bộ quy ước 13.2.0 phát hành (đã ghi việc trong Kế hoạch huy hiệu).
- Bài học: hồ sơ BP sau đổi tên chỉ sửa `repo_url` (bp-url.cjs) - `homepage_url` theo tên miền mới phải rà riêng; các hồ sơ khác trong
  sổ mục 6 CÙNG LỆCH (đo JSON công khai 03/12): 16731 `tsudev.com`, 16836 `contact.`, 16837 `swico.`, 16838 `cwico.`, 16860 `lotus.`,
  16946 `qulythuchi.`, 16949 `disk.`, 16974 `sound.tsudev.com` - đã báo phiên `tsudev-standards` để điều phối (không sửa hộ repo khác).
