# Phiếu MH1 - Mã hoá dữ liệu bí mật lúc lưu trữ (tsufiles)

- **Trạng thái**: ĐÓNG (01/12/2026)

- **Từ**: phiên điều phối tsumind-standards, 01/12/2026 (chủ dự án ủy quyền phát phiếu)
- **Phiếu gốc**: `~/projects/tsudev-standards/tsudev-standards/logs/handover/20261201-MH1_ma-hoa-du-lieu-bi-mat-luc-luu-tru-toan-he.md` (nhóm A-D, quy trình 6 bước, điều cấm). Mẫu đã làm: tsufiles PR #165 / XK1.
- **Nhóm áp dụng**: D (nhỏ)

## 1. Tài sản phát hiện (khảo sát CHỈ siêu dữ liệu 01/12/2026)

- Đã làm MH1 (#165, XK1). Còn: `~/.config/TsuFiles/settings.json` quyền 644 - kiểm có dữ liệu cá nhân không, nếu có thì 600.

## 2. Việc cần làm

1. Kiểm kê lại bằng `python3 ~/.claude/hooks/noleak-inspect.py <tệp>` (bản đã sửa #135) - KHÔNG đọc nội dung tệp bí mật.
2. Khoá ký phát hành (nhóm A): mã hoá lại bằng `age` với CÙNG khoá - **KHÔNG BAO GIỜ xoay khoá ký/updater**. Ký thử một tệp mẫu
   và kiểm chữ ký bằng khoá công khai TRƯỚC khi `shred -u` bản rõ. Mật khẩu không nằm cùng thư mục với khoá.
3. Tệp `.env`/token (nhóm B): đúng `KEY=VALUE`, quyền 600, thư mục 700, chỉ trên ổ Linux.
4. Sao lưu (nhóm C): chỉ `.age`; bản rõ đã có `.age` tương ứng (kiểm giải mã được) thì `shred -u`.
5. Dữ liệu người dùng (nhóm D): quyền 600, không bản rõ ngoài máy.
6. Cần `age`/`minisign`: máy chưa cài - chủ dự án chạy `sudo apt install age minisign` (đã ghi STATE điều phối).

## 3. Tiêu chí xong

- Không còn khoá/bí mật bản rõ ngoài chuẩn 12.2; mọi tệp RAW_TOKEN đã KEY=VALUE; ký thử đạt; ghi kết quả + ngày giờ vào mục 4.
- Phát hiện nguy cơ lộ mới: phiếu XK theo `.standards/docs/templates/XOAY_KHOA.md`, báo chủ dự án.

## 4. Kết quả (agent repo điền)
- 01/12/2026 - nhóm A (khoá ký cập nhật): hai khoá (chính + dự phòng) là PKCS#8 MÃ HOÁ (AES-256-CBC, PBKDF2-SHA256 200000 vòng),
  CÙNG khoá - khoá công khai không đổi, không xoay (#165, XK1/XK2 #167). Chọn PKCS#8 thay `age` vì openssl và .NET
  `ImportFromEncryptedPem` đọc thẳng, không cần giải mã ra tệp bản rõ tạm; ký thử + tự xác minh đạt trước khi `shred -u` bản rõ.
  Passphrase ở `~/.config/tsumind/` (khác thư mục khoá), 600/700, ổ Linux; bản gốc trong trình quản lý mật khẩu chủ dự án;
  `.enc.pem` trên OneDrive (hai nơi khác nhau). `tools/sign-checksums-vn.sh` tự nạp passphrase, từ chối tệp sai chủ/quyền/`/mnt`.
- 01/12/2026 - nhóm D: `~/.config/TsuFiles/settings.json` không chứa bí mật (kiểm tên khoá + kiểu, không in giá trị) nhưng có
  đường dẫn riêng (`watchFolders`, `defaultOutput.customFolder`, `browserDrops.folder`); `history.json` cùng thư mục có đường
  dẫn tệp người dùng ⇒ đã `chmod 600` tệp trên máy; app (PR `fix/mh1-quyen-tep-cai-dat`) từ nay ghi settings/presets/
  profiles/history quyền 600 và tạo thư mục dữ liệu 700 trên Linux/macOS (tệp 644 của bản cũ về 600 ở lần lưu kế), có test.
- Nhóm B/C: repo không giữ token nền tảng (deploy qua phiên điều phối, TMD1); sao lưu tuần chỉ gói `~/projects` (GPG), không có
  bản rõ khoá ngoài máy. ĐÓNG.

