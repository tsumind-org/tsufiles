# ADR-0012: Bộ đọc DOC/RTF dựng sẵn (không cần Office/LibreOffice)

- **Trạng thái**: Đề xuất - 13/12/2026 (Phase TG5). Chưa thêm thư viện nào; cần chạy nguyên mẫu trên bộ mẫu thật (mục 5) rồi
  mới chấp nhận.
- **Phạm vi**: đường DOC → DOCX/PDF và RTF → DOCX/PDF của `src/TsuFiles.Engines` khi máy không có Microsoft Office.

## 1. Bối cảnh

- Rà ngày 03/12 (PLAN TG5): DOC và RTF là định dạng cũ rất phổ biến ở công sở Việt Nam. Hiện chúng chỉ chuyển được qua Microsoft Office
  (`Office/MicrosoftOfficeConverter.cs`, COM) hoặc LibreOffice tải thêm khoảng 350 MB. Kiểm ngày 13/12 trên máy không có cả hai:
  `tsufiles convert a.rtf --to pdf` và `--to docx` đều báo `error.no_route`.
- DOCX → PDF đã có đường dựng sẵn (đọc trong tiến trình, ghi HWPX, rhwp dựng PDF). Vì vậy một bộ đọc DOC/RTF → DOCX an toàn đủ để
  nối DOC/RTF vào mọi đích hiện có của DOCX (PDF, ảnh, TXT, HTML...).
- Yêu cầu của bộ quy ước: ngôn ngữ an toàn bộ nhớ, giấy phép MIT/BSD/Apache, không gọi mạng (ADR-0008 bộ quy ước), có fuzz,
  `THREAT_MODEL` cập nhật khi thêm bộ đọc tệp không tin cậy.

## 2. Phương án đã xét

| Phương án | Giấy phép | Bảo trì | Ghi chú |
| --- | --- | --- | --- |
| **DocSharp.Binary.Doc** (fork của b2xtranslator) | MIT (gốc BSD-3, giữ thông báo) | v0.21.0 ngày 11/08/2026, đẩy mã 15/10/2026 | C# thuần; đọc OLE compound file + Word 97-2003 → OpenXML; tác giả fork sửa các lỗi nặng của bản gốc |
| **DocSharp.Docx** `RtfToDocxConverter` | MIT | cùng repo | C# thuần; phụ thuộc `DocumentFormat.OpenXml` 3.5.1 (TsuFiles đã dùng đúng bản này) |
| b2xtranslator gốc (EvolutionJobs) | BSD-3 | bỏ dở | DocSharp là bản sửa lỗi của chính nó |
| RtfPipe (erdomke) và các fork | MIT | NuGet cuối 01/2021 | chỉ RTF → HTML; tự ghi nhận là không giống Word với tài liệu phức tạp |
| Nedev.FileConverters.DocToDocx | MIT | 0.1.x, tự nhận "bản sớm" | quá non |
| DocSharp.Renderer | MIT nhưng phụ thuộc QuestPDF | - | QuestPDF có điều khoản thương mại riêng: KHÔNG dùng |

Kiểm mã nguồn DocSharp (bản clone ngày 13/12): lời gọi mạng duy nhất (`DocSharp.Common/IO/ResourceDownloader.cs`, `HttpClient`)
chỉ được `DocSharp.Markdown` gọi để tải ảnh theo liên kết Markdown. `DocSharp.Binary.Doc` và `DocSharp.Docx` không gọi tới. Với
net10.0, `DocSharp.Common` không kéo thêm gói nào. Repo upstream không có fuzz test.

## 3. Đề xuất

1. Dùng **DocSharp.Binary.Doc** cho DOC → DOCX và **DocSharp.Docx** (chỉ `RtfToDocxConverter`) cho RTF → DOCX, ghim phiên bản trong
   `Directory.Packages.props` + lock file. KHÔNG thêm `DocSharp.Markdown`, `DocSharp.Renderer`, `DocSharp.ImageSharp`, `DocSharp.MagickNET`.
2. Một converter mới `Office/BuiltInLegacyOfficeConverter` (DOC/RTF → DOCX), đắt hơn Microsoft Office (Office vẫn chạy trước khi có),
   rẻ hơn LibreOffice. DOC/RTF → PDF đi qua DOCX bằng đường dựng sẵn hiện có.
3. Rào chắn vì đây là bộ đọc tệp không tin cậy:
   - giới hạn kích thước tệp vào, giới hạn thời gian theo `CancellationToken`, giới hạn kích thước DOCX ra (chặn bom nén/vòng lặp);
   - fuzz theo mẫu `ForkFuzzTests` (CI job fuzz hiện có) cho cả hai đường;
   - tệp có mật khẩu/mã hoá báo lỗi ngay (không hỏi mật khẩu);
   - macro VBA trong DOC bị bỏ, không chép sang DOCX;
   - `docs/vi/KIEN-TRUC-BAO-MAT.md` + THREAT_MODEL thêm mục bộ đọc DOC/RTF;
   - `THIRD-PARTY-NOTICES.md` thêm DocSharp (MIT) và thông báo BSD-3 của b2xtranslator.

## 4. Hệ quả

- Người dùng không có Office mở được DOC/RTF ngay, không phải tải LibreOffice khoảng 350 MB.
- Chất lượng PDF bị chặn trên bởi đường DOCX → PDF dựng sẵn. Đo ngày 13/12 (PLAN TG5), đường này còn lỗi: chữ có dấu ngoài Latin-1 bị
  giãn và mất dấu cách trong lớp chữ. Cần sửa song song để kết quả DOC/RTF dùng được.
- Thêm khoảng 2-3 MB DLL vào bản cài (ước lượng, đo khi làm).

## 5. Việc trước khi chấp nhận

- [ ] Chạy nguyên mẫu (DOC/RTF → DOCX) trên bộ mẫu thật: 12 DOC + 12 RTF do Word lưu lại từ bộ DOCX hành chính, cùng tệp mẫu của
      DocSharp. Đo tỉ lệ thành công, thời gian, độ đúng chữ so với Word (`tools/do-chat-luong/sosanh.py` + so chữ). Ngày 13/12 lượt chạy
      nguyên mẫu bị bộ kiểm tra quyền tự động của phiên agent chặn: chờ chủ dự án cho phép.
- [ ] Đọc mã `StructuredStorageReader` và `WordDocument`: các vòng lặp theo chuỗi sector/FAT có chặn vòng lặp vô hạn không. Nếu không,
      bọc giới hạn ở phía TsuFiles hoặc gửi bản vá upstream.
- [ ] Chủ dự án duyệt: thêm phụ thuộc bên thứ ba vào bộ đọc tệp không tin cậy.
