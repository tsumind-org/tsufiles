# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - Nâng quyền (`runas`) một tệp ở thư mục người dùng ghi được = leo thang quyền

- **Mã phiếu**: LO-0040
- **Từ**: `tsumind-org/tsumind-standards` (phiên điều phối, rà toàn hệ theo XD-0066 điểm 4) - **Đến**: `tsumind-org/tsufiles`
- **Thời điểm**: 15/12/2026
- **Trạng thái**: ĐANG XỬ LÝ (mã #324, #325, #336 + thử thật #329, #336 xong; chờ phát hành 26.12.1601 mức `required`, còn 👤 thử hộp UAC)
- **Ưu tiên / hạn**: cao - lỗ hổng bảo mật (leo thang quyền cục bộ); sửa ở bản phát hành kế, trước mọi bản mới
- **Liên quan**: XD-0066, XD-0066-BS1 (tsucwico), bộ quy ước `v13.95.0`, `INSTALL_LOCATIONS.md` v1.4.0 mục 1A.5 + 1B, `SECURITY_BASELINE.md` 12.4

## 1. Lỗi

`src/TsuFiles.Setup/Program.cs:246-255`: gỡ bản cài THEO MÁY (`record.Scope == InstallScope.Machine`) chép `uninstall.exe` ra `%TEMP%\TsuFiles-Uninstall-<guid>\` rồi `RunAndWait(copy, ..., elevated: needsAdmin)` ⇒ `runas` một tệp ở thư mục người dùng ghi được ⇒ mã độc quyền thường thay bản sao trong khe trước UAC ⇒ **leo thang quyền** (`INSTALL_LOCATIONS.md` mục 1B điểm 2). `RunElevated` (dòng ~352) nâng quyền chính bộ cài người dùng vừa tự mở - thuộc ngoại lệ 1B điểm 3 (bộ cài lần đầu), không phải lỗi.

## 2. Việc của repo

- [ ] Gỡ bản cài theo máy: tiến trình nâng quyền TRƯỚC (runas chính `uninstall.exe` trong Program Files), rồi tiến trình đã nâng quyền tự
      chép bản sao vào thư mục chỉ quản trị ghi (vd. `%ProgramData%\TsuMIND\TsuFiles\gỡ\` ACL hạn chế hoặc `%WINDIR%\Temp` qua
      `GetTempPath2W` khi chạy SYSTEM/admin) và chạy tiếp từ đó - không bao giờ `runas` một tệp trong `%TEMP%` của người dùng.
- [ ] Rà `ExplorerMenuRegistration.cs` (powershell `runas` với script dựng trong tiến trình): script không được nạp tệp/`-File` từ thư mục
      người dùng ghi được (1B điểm 4) - hiện `Add-AppxPackage -ExternalLocation <installFolder>` theo người dùng là đăng ký cho Explorer
      chạy quyền người dùng, chấp nhận; ghi nhận xét trong THREAT_MODEL.
- [ ] Test: đường dẫn tệp được `runas` không nằm dưới `%TEMP%`/`%LOCALAPPDATA%` khi gỡ bản theo máy.
- [ ] Thêm mối đe doạ vào `docs/THREAT_MODEL.md`; nếu đã phát hành bản có lỗi: ghi chú phát hành nói rõ đã sửa (không nêu chi tiết khai thác).

## 3. Bằng chứng

Rà 15/12/2026: `grep -rIlE '"runas"|-Verb +RunAs|Verb *= *"runas"' ~/projects` (bỏ node_modules/target/.standards) rồi đọc từng chỗ gọi;
chỉ các chỗ nâng quyền tệp nằm ở thư mục người dùng ghi được mới thành phiếu này.

## 4. Bài học rút ra

- "Đòi quyền quản trị" có hai dạng (manifest và `runas`); cả hai cùng lỗ hổng khi tệp được nâng quyền nằm ở chỗ người dùng thường ghi được.
  Kiểm chữ ký rồi mới chạy là CHƯA đủ nếu tệp nằm ở chỗ ghi được: phải chạy đúng cái đã kiểm (handle chặn ghi, thư mục chỉ quản trị ghi).

## 5. Kết quả (phiên nhận điền)

- **Đã làm**: nhánh `fix/lo-0040-go-cai-theo-may`. Gỡ bản theo máy: tiến trình chưa có quyền chỉ `runas` chính `uninstall.exe` trong thư mục
  cài (kể cả khi đang chạy từ một bản sao); tiến trình đã nâng quyền chép bản sao vào `%ProgramData%\TsuFiles-Uninstall-<GUID>` tạo bằng
  ACL riêng không kế thừa (SYSTEM + Administrators ghi, Users đọc/chạy, chủ sở hữu Administrators, OWNER RIGHTS chỉ đọc) và chạy bản sao
  không qua `runas` (kế thừa quyền). Thư mục đặt thẳng dưới `%ProgramData%` thay vì `%ProgramData%\TsuMIND\...` như phiếu gợi ý: người dùng
  thường tạo trước được `%ProgramData%\TsuMIND` và làm chủ nó (đổi tên/thay thư mục con). `/FIRSTPHASE=` nhận danh sách tiến trình để bản sao
  chờ cả hai tiến trình giữ `uninstall.exe` trong thư mục cài. Test `UninstallPlanTests` (đường dẫn `runas` không dưới `%TEMP%`/`%LOCALAPPDATA%`;
  ACL chỉ quản trị ghi). `ExplorerMenuRegistration`: chấp nhận, ghi `docs/THREAT_MODEL.md` 2.4. Hai rủi ro cùng loại tìm thêm (thư mục cài
  theo máy tự chọn ngoài Program Files; nhật ký `/LOG=` của tiến trình nâng quyền ở `%TEMP%`) ghi THREAT_MODEL mục 6 + `docs/PLAN.md` Phase SEC-GO.
  Ghi chú phát hành bản kế: mức `required`, không nêu cách khai thác.
- **Ngày**: 15/12/2026
- **Bổ sung 15/12** (bộ quy ước v13.95.1, 1B điểm 5): tạo thư mục xong kiểm không phải reparse point + chủ sở hữu là Administrators/SYSTEM + rỗng, sai ⇒ dừng (#sau #324).
- **Thử thật 15/12/2026** (#329, runner Windows Server 2025): gỡ theo người dùng đạt; gỡ theo máy chạy từ bản sao trong `%ProgramData%` chỉ SYSTEM +
  Administrators ghi được, không có bản sao trong `%TEMP%`, thư mục cài + mục HKLM + bản sao tự dọn. Chưa phủ: nhánh xin nâng quyền (`Elevate`, hộp UAC) vì runner đã có quyền quản trị - mới có test đơn vị.
- **Ghi chú cho phiên gửi**: đóng phiếu khi bản kế phát hành ở mức `required`.
- **16/12/2026** (#336): hai rủi ro cùng loại đã sửa - thư mục cài theo máy ngoài Program Files chỉ quản trị sửa được (bản cài mới từ chối thư mục cha ai cũng
  thay được); Setup nâng quyền ghi nhật ký + `/LAUNCHFILE` dưới quyền người đăng nhập. Thử thật trên runner Windows ĐẠT.
