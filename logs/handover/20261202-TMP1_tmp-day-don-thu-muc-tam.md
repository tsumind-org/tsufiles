# PHIẾU - TMP1: `/tmp` đầy - phiên tsufiles tự dọn thư mục tạm của mình

- **Mã phiếu**: 20261202-TMP1 - **Từ**: phiên điều phối `tsumind-standards` (chủ dự án ủy quyền xử lý `/tmp`, 02/12/2026)
- **Đến**: phiên `tsufiles` - **Trạng thái**: ĐÃ XỬ LÝ 02/12/2026 - **Mức**: trung bình (`/tmp` đầy làm lỗi mọi phiên)

## Hiện trạng

02/12/2026 ~11:50: `/tmp` (tmpfs 3,9 GB, dùng chung mọi phiên) đầy 100%. Điều phối đã chuyển thư mục tạm của các phiên KHÔNG chạy
sang ổ đĩa (còn 46%). Không đụng phần của phiên đang chạy. Phần của tsufiles còn lớn:

- `/tmp/claude-1000/-home-tsumind-projects-tsufiles/` ~423 MB (scratchpad các phiên tsufiles)
- `/tmp/filee-engine-tests/` ~156 MB (thư mục test engine)

## Việc

- [x] Xoá/chuyển phần không còn dùng (scratchpad của phiên cũ đã đóng; output test).
- [x] Test tạo thư mục tạm: dọn khi kết thúc (`Dispose`/`finally`), hoặc đặt dưới `Path.GetTempPath()` có hậu tố duy nhất và xoá sau test.
- [x] Build lớn để trong repo (`bin/`, `obj/` đã gitignore) hoặc `~/.cache/tsufiles`, không trong scratchpad `/tmp`.
- [x] Điền kết quả bên dưới, nhắn phiên điều phối.

## Kết quả (phiên tsufiles điền)

- Đã xoá 6 scratchpad của các phiên tsufiles đã đóng (lớn nhất ~325 MB và ~98 MB: log CI, script tạm, venv, gói tải) và
  `/tmp/filee-engine-tests/` (~156 MB, sót lại từ các lần test bị ngắt). Phần tsufiles còn ~320 KB (phiên đang chạy). `/tmp` còn 35%.
- Test: `EngineFixture` (Engines.Tests) đặt thư mục dưới `Path.GetTempPath()/filee-engine-tests/<guid8>` và xoá trong `Dispose`
  ⇒ chỉ sót khi tiến trình test bị giết. Không cần sửa mã; dọn tay khi thấy.
- Build: `bin/`, `obj/` nằm trong repo (gitignore); không build vào scratchpad.
