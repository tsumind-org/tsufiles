# Bàn giao phiên 17/12/2026 (trưa-chiều) - sau C1 silver: ASan menu Explorer

- **Mã phiếu**: BG-0017

- **Từ**: phiên agent tsufiles 17/12 - **Đến**: phiên agent tsufiles kế tiếp
- **Trạng thái**: ĐÓNG 17/12 (mục 2.1 xử lý ở #368; mục 2.2-2.4 còn nguyên, ghi ở STATE)

## 1. Đã xong phiên này

- #366 đã gộp (làn C, rà độc lập opus ĐẠT, CI xanh): menu Explorer (C) chạy dưới AddressSanitizer trong job `build-core`
  (`build/test-explorer-menu-asan.ps1`, `tests/TsuFiles.ExplorerMenu.Asan/`); `dynamic_analysis_unsafe` = Met trong hồ sơ C1.
- Đo lại `build_repeatable`, chưa đạt (mục 2.1). Không còn PR, nhánh làm dở, monitor hay lock của phiên này.

## 2. Việc kế tiếp, theo thứ tự agent tự làm được

1. **C1 `build_repeatable`** (PLAN, mục "C1 silver, còn mở"). Đã biết:
   - `-p:ContinuousIntegrationBuild=true`, cùng thư mục: 294/294 tệp giống từng byte.
   - Khác thư mục: chỉ `TsuFiles.dll` (53 byte: đường dẫn PDB tuyệt đối + mã định danh) và `TsuFiles.pdb` lệch.
   - Đã thử `<PathMap>$(MSBuildThisFileDirectory)=/_/</PathMap>`: MSBuild nhận đúng giá trị nhưng DLL trong `obj/` vẫn mang đường dẫn thật,
     kể cả sau khi xoá `obj` của App. Đừng thử lại nguyên cách này.
   - Giả thuyết CHƯA kiểm: bước biên dịch XAML của Avalonia ghi lại DLL + PDB sau Roslyn. Kiểm trước (so DLL trước/sau target XAML),
     rồi chọn: chỉnh bước đó, hoặc dựng ở đường dẫn cố định trên CI và ghi rõ trong hồ sơ.
2. **TG5** (PLAN Phase TG5, các mục `[ ]`): độ rộng chữ tiếng Việt cho rhwp; PDF → DOCX/XLSX trên văn bản hành chính. Đừng thử lại nén dấu cách
   toàn cục. Cần Windows để đo bằng `rhwp.exe`.
3. **Ghi chú không chặn của rà #366** (gộp vào PR nào chạm tệp đó): `wsprintfW` vào `t_root[MAX_PATH]` không giới hạn độ dài; `CHECK` hỏng để
   lại thư mục tạm; script chưa báo rõ khi máy thiếu thành phần "C++ AddressSanitizer".
4. **Khi gắn thẻ bản phát hành kế**: dòng CHANGELOG `vi:` cho HD-0227 ("Đồng hành"), HD-0220 (báo lỗi/tải về mở files.tsumind.com), mật khẩu PDF mã hoá
   DPAPI (#339); #358 đi cùng bản đó.

## 3. Đang chờ bên ngoài hoặc chủ dự án (không chặn việc trên)

- Danh sách đầy đủ ở `logs/STATE.md` mục "Chờ chủ dự án". Gần hạn nhất: **18/12 token CI `tsufiles-ci-20261202`** (hết 01/01/2027).
- winget #507801 chờ moderator (DP-0006).

## 4. Bẫy môi trường gặp phiên này

- `/tmp` là tmpfs 4,4 GB dùng chung và đã đầy giữa phiên. Dựng/publish để ở `~/.cache/tsufiles/` kèm `TMPDIR` trên ổ đĩa, không trong scratchpad.
  Test Engines bị ngắt để lại hàng trăm MB ở `/tmp/tsufiles-engine-tests/`.
- Chạy `.exe` từ WSL lỗi `UtilAcceptVsock: accept4 failed 110` suốt buổi trưa. Dịch chéo C bằng `clang-cl` + SDK ở `~/.cache/cargo-xwin/xwin` được,
  nhưng MSVC `/W4 /WX` chặt hơn (C4389 với enum): kết luận cuối lấy ở CI.
