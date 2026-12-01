# PHIẾU XOAY KHOÁ - khoá CHÍNH ký cập nhật TsuFiles (cùng passphrase trên OneDrive)

> Mẫu theo `SECURITY_BASELINE.md` mục 12.3. **KHÔNG ghi giá trị bí mật, kể cả một phần, vào phiếu này.**

- **Mã phiếu**: 20261201-XK2
- **Trạng thái**: ĐÓNG (01/12/2026)
- **Người phát hiện**: phiên tsufiles (Claude Code, agent) - **Thời điểm**: 01/12/2026, sau khi gộp #165
- **Mức độ**: Cao (mọi bản TsuFiles đã cài tin khoá này; chưa có dấu hiệu bị truy cập)

## 1. Bí mật

| Tên biến / loại | Dịch vụ + phạm vi quyền | Nơi lưu hiện tại | Nơi đang dùng (phải cập nhật khi xoay) |
| --- | --- | --- | --- |
| Khoá CHÍNH ECDSA P-256 ký `SHA256SUMS` (PKCS#8 mã hoá) | Updater TsuFiles: MỌI bản đã cài (2.4.x) cài bản cập nhật ký bằng nó | `~/.config/tsudev-files/keys/update-key.enc.pem` (600) + **OneDrive** | `Directory.Build.props` `TsuFilesUpdatePublicKey` (vị trí 1) |
| Passphrase khoá chính (`TSUFILES_KHOA_CHINH_MATKHAU`) | Mở khoá ở dòng trên | `~/.config/tsumind/tsufiles-khoa-chinh.env` (600) + **OneDrive (bản rõ)** | `tools/sign-checksums-vn.sh` qua `TSUFILES_KHOA_MATKHAU` |

## 2. Lộ ở đâu, khi nào

- 01/12/2026: chủ dự án chép tệp khoá chính đã mã hoá **cùng tệp passphrase bản rõ** lên một OneDrive (như XK1 với khoá dự
  phòng). Ai đọc được OneDrive là ký được bản cập nhật mà mọi bản TsuFiles đã cài sẽ cài. Khoá dự phòng (XK1) cũng nằm trên
  cùng OneDrive ⇒ vòng khoá không còn đường thu hồi độc lập nếu OneDrive bị chiếm.
- Chưa lộ thật; phát hiện qua lời chủ dự án trong phiên. Lớp bảo vệ còn lại: tài khoản Microsoft (mật khẩu + 2FA).

## 3. Việc của chủ dự án (làm NGAY)

- [ ] Xoá `tsufiles-khoa-chinh.env` VÀ `tsufiles-khoa-du-phong.env` khỏi OneDrive, rồi xoá khỏi Thùng rác và kiểm Lịch sử
      phiên bản (Version history). Có thể giữ hai tệp `.enc.pem` trên OneDrive.
- [ ] Cất hai passphrase ở NƠI KHÁC OneDrive: trình quản lý mật khẩu (Bitwarden/1Password/KeePassXC) hoặc giấy cất két.
- [ ] Kiểm tài khoản Microsoft: 2FA bật, không có phiên đăng nhập/thiết bị lạ, thư mục không chia sẻ cho ai.
- [ ] Báo agent "đã xoá passphrase khỏi OneDrive". Agent sẽ **mã hoá lại cùng khoá bằng passphrase MỚI** (không phải xoay
      khoá - khoá công khai giữ nguyên), để bản passphrase cũ nếu còn sót ở đâu không mở được tệp mới; chủ dự án chép lại tệp
      `.enc.pem` mới lên OneDrive và cất passphrase mới vào trình quản lý mật khẩu. Tệp `.enc.pem` cũ trên OneDrive xoá đi.
- [ ] Nếu thấy dấu hiệu OneDrive bị truy cập lạ: báo ngay - phải xoay khoá chính qua vòng khoá (PHAT-HANH.md mục 1) với
      khoá dự phòng MỚI chưa từng lên đám mây; agent không tự xoay khoá ký phát hành.

## 4. Kết quả

- 01/12/2026 - chủ dự án: đã xoá tệp passphrase khỏi OneDrive.
- 01/12/2026 - agent: mã hoá lại khoá chính (CÙNG khoá, khoá công khai không đổi) bằng passphrase MỚI; passphrase cũ không
  mở được tệp mới; ký thử qua `sign-checksums-vn.sh` và .NET `ImportFromEncryptedPem` đạt; tệp cũ + passphrase cũ đã `shred -u`.
- Còn 👤: chép tệp `.enc.pem` MỚI lên OneDrive (xoá bản `.enc.pem` cũ trên đó, cả Thùng rác), cất passphrase MỚI vào trình
  quản lý mật khẩu (KHÔNG lên OneDrive), kiểm 2FA/thiết bị lạ của tài khoản Microsoft. Xong ⇒ đổi Trạng thái -> ĐÓNG.
- 01/12/2026 - chủ dự án: đã chép tệp `.enc.pem` MỚI lên OneDrive (xoá bản cũ), cất passphrase MỚI vào trình quản lý mật
  khẩu, tài khoản Microsoft bật 2FA, không có thiết bị/phiên lạ.
- 01/12/2026 - quyết định: GIỮ tệp passphrase trên máy (600/700, ổ Linux, ngoài bản sao lưu tuần) để ký thuận tiện;
  `tools/sign-checksums-vn.sh` tự nạp và từ chối tệp sai chủ/quyền/nằm trên /mnt. ĐÓNG phiếu.
