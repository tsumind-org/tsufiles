# PHIẾU XOAY KHOÁ - khoá dự phòng ký cập nhật TsuFiles

> Mẫu theo `SECURITY_BASELINE.md` mục 12.3. **KHÔNG ghi giá trị bí mật, kể cả một phần, vào phiếu này.**

- **Mã phiếu**: 20261201-XK1
- **Trạng thái**: ĐÓNG (01/12/2026)
- **Người phát hiện**: phiên tsufiles (Claude Code, agent) - **Thời điểm**: 01/12/2026, sau khi gộp #161
- **Mức độ**: Trung bình (chưa có bản phát hành nào tin khoá này; nếu không xử lý trước bản phát hành kế tiếp thì thành Cao)

## 1. Bí mật

| Tên biến / loại | Dịch vụ + phạm vi quyền | Nơi lưu hiện tại | Nơi đang dùng (phải cập nhật khi xoay) |
| --- | --- | --- | --- |
| Khoá dự phòng ECDSA P-256 ký `SHA256SUMS` (PKCS#8 mã hoá) | Updater TsuFiles: bản nào mang vòng khoá có khoá này sẽ cài bản cập nhật ký bằng nó | `~/.config/tsufiles/keys/update-key-du-phong.enc.pem` (600) + **OneDrive** | `Directory.Build.props` `TsuFilesUpdatePublicKey` (vị trí 2, từ #161) |
| Passphrase của khoá trên (`TSUFILES_KHOA_DU_PHONG_MATKHAU`) | Mở khoá ở dòng trên | `~/.config/tsumind/tsufiles-khoa-du-phong.env` (600) + **OneDrive (bản rõ)** | `tools/sign-checksums-vn.sh` qua `TSUFILES_KHOA_MATKHAU` |

## 2. Lộ ở đâu, khi nào

- 01/12/2026: chủ dự án chép **cả tệp khoá lẫn tệp passphrase** lên **cùng một** OneDrive. Passphrase không mã hoá
  (`SECURITY_BASELINE.md` 12.2: sao lưu ra đám mây PHẢI mã hoá). Ai đọc được OneDrive (tài khoản Microsoft bị chiếm,
  chia sẻ nhầm, thiết bị đồng bộ khác) là ký được bản cập nhật mà **mọi bản TsuFiles từ bản phát hành kế tiếp** sẽ tin.
- Chưa lộ thật (không có dấu hiệu truy cập lạ). Phát hiện qua lời chủ dự án trong phiên.
- Tình trạng phát hành: bản mới nhất `v2.4.1-vn.1` (14/11/2026) **chưa** mang khoá dự phòng ⇒ chưa người dùng nào bị ảnh hưởng.

## 3. Việc của chủ dự án

Chọn MỘT trong hai cách, **trước bản phát hành kế tiếp**:

**A. Khuyến nghị - xoay khoá dự phòng (rẻ, vì chưa phát hành):**
- [ ] Xoá tệp khoá + passphrase khỏi OneDrive, kể cả Thùng rác và Lịch sử phiên bản (Version history)
- [ ] Uỷ quyền rõ cho agent: "tạo khoá dự phòng mới thay khoá XK1" (agent KHÔNG tự xoay khoá ký phát hành - CLAUDE.md
      mục 7). Agent tạo khoá mới, sửa vị trí 2 của `TsuFilesUpdatePublicKey`, mở PR, huỷ khoá cũ bằng `shred -u`
- [ ] Cất khoá mới đúng cách: tệp `.enc.pem` một nơi (USB mã hoá / OneDrive Personal Vault), passphrase **nơi khác**
      (trình quản lý mật khẩu / giấy cất két); hoặc gói cả hai bằng `age -p` trước khi lên đám mây
- [ ] Xoá tệp passphrase trên máy (`shred -u ~/.config/tsumind/tsufiles-khoa-du-phong.env`) sau khi đã cất

**B. Giữ khoá hiện tại:**
- [ ] Xoá tệp passphrase khỏi OneDrive (kể cả Thùng rác + Lịch sử phiên bản), chỉ giữ tệp `.enc.pem` trên đó
- [ ] Cất passphrase ở trình quản lý mật khẩu (nơi khác OneDrive), rồi `shred -u` tệp passphrase trên máy
- [ ] Chấp nhận rủi ro: bản sao passphrase có thể còn trong bộ nhớ đệm/đồng bộ của OneDrive

- [ ] Ghi ngày xử lý vào mục 4, đổi Trạng thái -> ĐÓNG

## 4. Kết quả

- 01/12/2026 - chủ dự án: đã xoá tệp passphrase khỏi OneDrive.
- 01/12/2026 - agent: mã hoá lại khoá dự phòng (CÙNG khoá, khoá công khai không đổi) bằng passphrase MỚI; passphrase cũ không
  mở được tệp mới; ký thử qua `sign-checksums-vn.sh` và .NET `ImportFromEncryptedPem` đạt; tệp cũ + passphrase cũ đã `shred -u`.
- Còn 👤: chép tệp `.enc.pem` MỚI lên OneDrive (xoá bản `.enc.pem` cũ trên đó, cả Thùng rác), cất passphrase MỚI vào trình
  quản lý mật khẩu (KHÔNG lên OneDrive), kiểm 2FA/thiết bị lạ của tài khoản Microsoft. Xong ⇒ đổi Trạng thái -> ĐÓNG.
- 01/12/2026 - chủ dự án: đã chép tệp `.enc.pem` MỚI lên OneDrive (xoá bản cũ), cất passphrase MỚI vào trình quản lý mật
  khẩu, tài khoản Microsoft bật 2FA, không có thiết bị/phiên lạ.
- 01/12/2026 - quyết định: GIỮ tệp passphrase trên máy (600/700, ổ Linux, ngoài bản sao lưu tuần) để ký thuận tiện;
  `tools/sign-checksums-vn.sh` tự nạp và từ chối tệp sai chủ/quyền/nằm trên /mnt. ĐÓNG phiếu.
