# PHIẾU BÀN GIAO - TG7: PDF sang Word trên mẫu mới, rồi bản phát hành kế

- **Mã phiếu**: BG-0034
- **Từ**: phiên agent tsufiles 26/12/2026 - **Đến**: phiên agent tsufiles kế tiếp
- **Thời điểm**: 26/12/2026
- **Trạng thái**: HOÀN THÀNH
- **Nhánh git**: không có nhánh làm dở; mở nhánh mới từ `main`

Chủ dự án yêu cầu 26/12: phiên kế làm liên tục các task/Phase tiếp theo cho đến khi hoàn thành (quy ước `AGENT_PROTOCOL.md` mục 4.5). Chỉ dừng khi
mọi việc còn lại đều chờ người khác, hoặc chạm ngưỡng ngữ cảnh (khi đó chốt PLAN/STATE và bàn giao tiếp).

## 1. Đã xong phiên này

- #419 trần chi phí cắt hình ở trang scan; #420 dựng lặp lại 336/336 (`build_repeatable`); #421 STATE. CI `main` xanh (run 51829724341).
- Phiếu HD-0259, KN-0074 đã đóng. AKB đã đồng bộ. Không còn PR, tiến trình nền, khoá tệp hay worktree của phiên này.

## 2. Việc kế tiếp, theo thứ tự

### 2.1. Phase TG7 (PLAN) - làm trước

Mẫu ở `/mnt/c/Users/tsumind/Downloads/test-tsufiles` (văn bản thật: KHÔNG commit, KHÔNG gửi ra ngoài máy). Đo 26/12 bằng PyMuPDF, 10 văn bản mới đều CÓ lớp chữ:

| Tệp (gọi tắt) | Trang | Đáng chú ý |
| --- | --- | --- |
| `27574-VP-KT` | 1 | |
| `1. (25-12-2026)Thư mời...` | 2 | Aspose.Words |
| `1079-TM-UBND` | 2 | Aspose.Words |
| `1098-GM-UBND` | 2 | |
| `1670-GM-VP` | 2 | |
| `1084-GM-UBND 22-12` | 3 | bảng ở trang 3 |
| `3. giay moi hoi thao...` | 3 | Word 2016, bảng ở trang 2 |
| `233GM-SCT` | 4 | bảng ở trang 2, 3 |
| `1097-TM-UBND` | 5 | ABBYY FineReader; mới dò bảng 3 trang đầu |
| `1541KH-SCT` | 6 | mới dò bảng 3 trang đầu |

- Ba văn bản (`1. (25-12-2026)...`, `1670-GM-VP`, `233GM-SCT`) có hai bản trùng từng byte: đo một bản, không xoá tệp của chủ dự án.
- `172-2026-qdubnd22-12` (2 trang) cũng có lớp chữ. Bốn bản scan cũ (30, 49/2026, 113, 64-l) dùng để kiểm không hỏng phần scan.
- `6450c101ff507c0e2541.jpg` (2405 x 1062): thử ảnh sang Word, chưa xem nội dung.

Các bước:
1. Dựng CLI từ `main` và đo mốc: PDF sang DOCX, Word xuất lại PDF, so số trang, chữ thu hồi và F1 nét mực (mục 5).
2. Sửa theo lỗi đo được, lỗi gặp ở nhiều tệp trước. Mỗi lỗi một test đỏ khi bỏ phần sửa, rồi đo lại cả bộ.
3. Đo thêm PDF sang XLSX trên các tệp có bảng.
4. Đạt tiêu chí nghiệm thu ở PLAN thì đóng Phase.

### 2.2. R11 - chuẩn bị bản phát hành kế

- Gom #415 (gỡ Đồng hành), #419, #420 và TG7. Theo `docs/vi/PHAT-HANH.md` và mẫu checklist R10 trong PLAN.
- Trước thẻ: bật menu Explorer Windows 11 một lần từ bản dựng mới, vì gói MSIX nay mang giờ cố định và chưa thử cài thật. Việc này cài gói vào máy chủ dự án, nên hỏi trước.
- Agent làm tới bản nháp đã kiểm. Ký hai tệp SHA256SUMS và Publish là của chủ dự án; agent không chạm khoá ký.

### 2.3. Vẫn chặn, không làm vòng

- Hai mục TG5 cần tệp **Word/Excel**: chênh lệch bảng tính với Excel; độ rộng chữ tiếng Việt cho rhwp. Đợt chép 26/12 chỉ có PDF và ảnh. Mục CV_Y chờ đúng tệp CV_Y cũ.
- Các việc khác của chủ dự án: STATE mục "Chờ chủ dự án".

## 3. File liên quan / đang khóa

| Đường dẫn | Lý do | Còn khóa? |
| --- | --- | --- |
| `src/TsuFiles.Engines/Pdf/PdfDocumentReader*.cs` | phần đọc PDF sang Word | không |
| `tests/TsuFiles.Engines.Tests/Pdf*Tests.cs` | test tương ứng | không |

## 5. Cảnh báo

- Máy đo: `C:\Users\tsumind\AppData\Local\Temp\tsft`. `w.ps1 <thư mục>` mở mọi DOCX bằng một phiên Word, in số trang và xuất PDF.
  `~/.cache/tsufiles-do/venv` có pymupdf, numpy; `do5.sh` ở đó là mẫu vòng đo nhanh. `tools/do-chat-luong/sosanh.py` cần `pdftoppm`, máy chưa có: vẽ trang bằng pymupdf.
- Thử DLL mới: chép `tsft\app2401` ra thư mục mới rồi thay `TsuFiles.Engines.dll`. `tsft\app` còn `TsuFiles.Core` cũ nên thoát mã 82.
- Máy có 3 nhân: chạy song song 2-3 tệp. Cả nhóm test PDF mất hơn 8 phút: lọc theo lớp test và chia nhóm; dựng test với `-p:RunAnalyzers=false`.
- Sau khi publish, trả các `packages.lock.json` về như trong git. Dựng tệp trong `build/tools` sinh thêm một `packages.lock.json` chưa theo dõi: xoá đi.
- Hook quyền hiểu nhầm bộ lọc `--jq` có ngoặc vuông chứa dấu chấm là glob: ghép trường bằng chuỗi nội suy thay cho mảng.
- CI đỏ với "did not return valid JSON" và 0 test chạy là trục trặc xUnit (AKB ISS-20261226-0132-cb98): chạy lại.
- Đừng thử lại nén dấu cách toàn cục hay loại bảng khỏi phép tính lề (PLAN TG5 đã đo, tệ hơn).

## 6. Trạng thái cổng kiểm

- [x] `check-standards.sh` đạt
- [x] CI `main` xanh
- [x] Không có tệp dở ngoài phiếu này

## 7. Kết quả xử lý (agent nhận điền sau khi thực hiện)

- **26/12/2026**: TG7 xong (#423): 11/11 mẫu đúng số trang. R11 (#424): rà độc lập hai lượt, lượt 1 tìm 2 lỗi chặn, đã sửa; thẻ `v26.12.2601`, bản nháp kiểm ĐẠT.
- **26/12/2026**: chủ dự án đã ký, bản `26.12.2601` đã phát hành, thử cập nhật thật ĐẠT.
- **Còn (theo dõi ở PLAN R11)**: 👤 cho phép cài thử gói menu Explorer Windows 11.
