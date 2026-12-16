# PHIẾU BÀN GIAO - Phase SEC-UP: chép bản vá bảo mật của dự án gốc (Filee 2.5.0) vào TsuFiles

- **Mã phiếu**: HD-0221
- **Từ**: phiên agent tsufiles 16/12/2026 (Opus) - **Đến**: phiên agent tsufiles kế tiếp
- **Thời điểm**: 16/12/2026
- **Trạng thái**: ĐÃ XONG (advisory GHSA-qpqg-8mqx-h6hr công bố 16/12/2026 theo ủy quyền của chủ dự án)
- **Ưu tiên / hạn**: **CAO NHẤT** - lỗ hổng leo thang quyền mức cao đã CÔNG KHAI từ 16/11/2026, mọi bản TsuFiles tới 26.12.1601 còn lỗi.
  Làm trước mọi việc khác trong STATE (kể cả TG5, C1, winget).
- **Liên quan**: `docs/PLAN.md` Phase SEC-UP; PR #350, #351 (nháp); LO-0040, Phase SEC-GO; ADR-0002 (hard fork, mục 4 "theo dõi thủ công");
  `.standards/docs/INSTALL_LOCATIONS.md` 1B; `SECURITY.md` bước 3

## 1. Bối cảnh (vì sao có phiếu)

Khi bắt đầu soạn advisory LO-0040 + SEC-GO (mục cuối PLAN C1), phiên phát hiện dự án gốc `KnifeLemon/Filee` (nền của ta: 2.4.0 `64890f1e`)
đã công bố 3 advisory, vá ở **2.5.0 (16/11/2026)**, repo ta CHƯA chép:

| Advisory | Mức | Nội dung | Ở TsuFiles |
| --- | --- | --- | --- |
| GHSA-x2fp-2ch7-5fvx | **cao** | Setup nâng quyền xoá `%LOCALAPPDATA%\Filee` (Velopack 1.1), `~setup-*`, cài đặt `%APPDATA%` bằng `FileSwap.DeleteTree` đi xuyên junction ⇒ xoá tệp bất kỳ bằng quyền quản trị | **CÒN LỖI** tới 26.12.1601 ⇒ PR #350 |
| GHSA-vq2m-qq38-mxx3 | trung bình | Trình gỡ `runas` bản sao trong `%TEMP%` (TOCTOU) | = LO-0040, ĐÃ VÁ ở 26.12.1601 (#324, #325) |
| GHSA-vcp3-99h4-v3wx | trung bình | Tệp dựng cố ý làm cạn bộ nhớ/đĩa/CPU (ODS, bảng HWPX, archive lồng, MOBI, gói nén lại, ImageMagick, PDFsharp đệ quy) | **CÒN LỖI** ⇒ PR #351 |

Thêm (ngoài advisory, cùng loại): `23dac2c0` (.NET single-file giải nén Skia/HarfBuzz ra `%TEMP%\.net` rồi dùng lại ⇒ DLL planting khi
Setup nâng quyền) - đã đưa vào #350; `079eba94`/`f939438d`/`60a8b318` (chèn chỉ thị vào danh sách concat FFmpeg qua tên tệp có xuống dòng) -
đã đưa vào #351.

Nguyên nhân gốc (quy trình): ADR-0002 nói "bản vá bảo mật của upstream được theo dõi và chép thủ công" nhưng KHÔNG có bước/lịch nào nhắc.

## 2. Việc đã làm (16/12)

- `docs/PLAN.md`: Phase SEC-UP (checklist + nghiệm thu) đặt trước Phase SEC-GO; mục advisory LO-0040 chuyển vào SEC-UP.
- **PR #350** `fix/sec-up-va-bao-mat-goc` (Setup):
  - `src/TsuFiles.Setup/Installation/LinkSafeDelete.cs` (mới, nguyên văn gốc), `FileSwap.DeleteTree(..., userFolder)` duyệt từng cấp, xoá
    qua handle; `FileSwap.DeleteUserFile` (của ta, thay `DeleteFile` riêng trong `PreviousInstall`); `Uninstaller` xoá dữ liệu người dùng
    với `userFolder: true` và thư mục cha trống qua `DeleteUserFile`.
  - `src/TsuFiles.Setup/Platform/NativeLibraries.cs` (mới): KHÁC bản gốc - thư mục nâng quyền dùng `AdminOnlyFolder.Create(paths.ProgramData,
    "TsuFiles-Native-")` (gốc dùng `%SystemRoot%\Temp` + `NativeMethods.CreateNewFolder`, ta không có); kiểm chủ sở hữu bằng
    `AdminOnlyFolder.IsAdministrators`. `Program.cs`: `NativeLibraries.Guard()` đầu `Main`, `Unpack` trong `RunWindow`, `RemoveAfterExit`,
    Avalonia vẽ phần mềm. `TsuFiles.Setup.csproj`: `IncludeNativeLibrariesForSelfExtract=false`, target `EmbedSetupNatives` + `CheckSetupIsOneFile`.
  - Test chép từ gốc: `tests/TsuFiles.Setup.Tests/LinkSafeDeleteTests.cs`, `NativeLibrariesTests.cs`.
  - `tools/thu-that-cai-dat.ps1` mục 6 (junction đặt sẵn trong `%LOCALAPPDATA%\Filee\current`, DLL ở `%ProgramData%\TsuFiles-Native-*` chỉ quản trị
    ghi, `%TEMP%\.net` không xuất hiện). `docs/THREAT_MODEL.md` 2.2 thêm 2 dòng; `docs/ARCHITECTURE.md` mục Build Setup; `logs/STATE.md` dòng ⚡⚡⚡.
  - `dotnet format` (Setup) sạch; `./scripts/check-standards.sh` tại máy ĐẠT (14 lưu ý cũ). Build Setup.Tests trên Linux xanh; test Setup trên
    Linux 88 trượt do đường dẫn Windows (bình thường - chỉ CI Windows có giá trị).
- **PR #351 (NHÁP)** `fix/sec-up-doc-tep` - CHƯA build, CHƯA test. Đã áp sạch: `70ed9afa` (archive > 512 cấp), `18ee0115` (MOBI HUFF/CDIC),
  `83098cd4` (`Magick/MagickSecurity.cs` - chính sách ImageMagick), `c8e4b30a` (`Pdf/PdfContentNesting.cs`), `7a6a1d6e` (`ConversionBudgetTests.cs`),
  `60a8b318` (test concat); áp tay: `64ff12b9` (OdsReader: `MaxSpaces`, `Spend`, `_cellsLeft`), `079eba94`+`f939438d` (`MediaJoining.CanUseConcatList`,
  `FfmpegConverter` chỉ dùng concat khi an toàn); một phần `92959d82` (HwpxWriter.PlaceCells + MarkdownWriter), `9894e09b` (UnpackLimit.Copy/Read,
  OoxmlConverter, SpreadsheetPrintPlan).

## 3. Việc của phiên nhận (theo thứ tự)

1. [ ] Đầu phiên: `akb start`, ghi AKB issue "chưa theo dõi advisory dự án gốc" (+ lesson cách chép bản vá: `doi-ten-tsufiles.py --tep` không
       đổi đường dẫn `a/src/Filee.` trong patch ⇒ phải `sed -E 's#(a|b)/(src|tests)/Filee\.#\1/\2/TsuFiles.#g'`). Phiên 16/12
       (`SES-20261216-1439-3db1`) CHƯA đóng - đóng hộ kèm tóm tắt phiếu này.
2. [ ] **PR #350**: đọc log job "Quy ước tsumind" (run 49749122270, đỏ trên CI dù tại máy đạt - có thể do `STANDARDS_VERIFY_UPSTREAM=1`
       hoặc cổng check-naming với chuỗi "Filee" trong test/comment mới: `LinkSafeDeleteTests.Filee_1_1_...`, `LinkSafeDelete.cs` dòng 1 - kiểm
       `python3 -I tools/doi-ten-tsufiles.py --kiem`). Sửa tới khi CI + `cai-dat` (Thử cài đặt thật, mục 6 mới) xanh. Nếu mục 6 trượt: xem
       nhật ký artifact; nhớ `/SILENT` có cửa sổ mới gọi `NativeLibraries.Unpack`.
3. [ ] **PR #351**:
       - Bỏ khỏi `ConversionBudgetTests.cs` các ca cho mã ta không có: `A_run_of_a_hundred_thousand_spaces_reads_in_one_piece` (HwpxReader đã gỡ ở
         `575b36c2`), ca Kepub nếu có; kiểm từng ca còn biên dịch được (`TableSheets` không có ở ta).
       - Rà chỗ cùng loại mà gốc vá trong tệp ta không có: `SheetDocument.Table` + `OdsWriter` dựng `HashSet` ô gộp theo `sheet.Merges` không giới
         hạn (XLSX/XLS `mergeCell` A1:XFD1048576 ⇒ hàng tỉ phần tử) ⇒ giới hạn số ô gộp (vd. 10 triệu như `MaxCells`) hoặc cắt theo vùng in;
         `HtmlReader` dòng ~977 rowspan; `EpubWriter.cs:130`, `HwpxWriter.cs:108/120`, `DocxWriter.cs:201` chép entry không qua `UnpackLimit` -
         đối chiếu với `9894e09b` (gốc sửa `Kepub.cs`) xem có cần.
       - `dotnet build TsuFiles.slnx`; `dotnet test tests/TsuFiles.Engines.Tests --filter "FullyQualifiedName~ConversionBudget|FullyQualifiedName~MediaJoining|FullyQualifiedName~PdfBlankPages|FullyQualifiedName~Ods|FullyQualifiedName~Sheet"`
         (máy chậm: chạy nền); `dotnet format TsuFiles.slnx --verify-no-changes --no-restore --severity warn` (cổng CI). ImageMagick: chạy cả
         test chuyển ảnh/HEIC/RAW/PSD/XCF hiện có - chính sách module có thể chặn định dạng ta thêm sau 2.4.0 (đối chiếu `ImageEncoder`).
       - THREAT_MODEL mục bộ đọc tệp (D): thêm dòng giới hạn; bỏ nháp.
4. [ ] Rà thêm các commit gốc sau 2.5.0 có tính bảo mật (danh sách lọc 16/12): `35fe207d` (cue chỉ đọc BIN trong thư mục của cue - ta không có
       `CueSheet.cs`, xác nhận), `f76f96ad` (GeoPackage), `c8c073b8`/`c685f2a7` (PST - kiểm ta có không), `1a63686f` (XCF), `5a6f03d5` (Gerber),
       `66c7dfc4` (VTF), `79bdfa73` (MSI), `a033d1cd` (.sup), `b1c63909` (MIDI). Chỉ chép phần chạm mã ta còn giữ; ghi nguồn SHA trong commit.
5. [ ] Hai PR là làn C (Setup/cài đặt, chính sách bảo mật) ⇒ subagent opus rà độc lập toàn diff, rồi `python3 ~/.claude/hooks/duyet-pr.py
       --repo tsumind-org/tsufiles --pr <n> --da-ra "..." --ra-doc-lap "..." --gop` (ĐỨNG RIÊNG).
6. [ ] Quy trình: thêm workflow hằng tuần kiểu `tac-gia.yml` (chỉ đọc + mở issue) gọi `GET /repos/KnifeLemon/Filee/security-advisories`, so với danh
       sách đã xử lý (vd. `docs/upstream-advisories.json`), mới ⇒ mở issue nhãn `bao-mat-goc`; sửa ADR-0002 mục 4 trỏ tới; phiếu `KN` tới bộ quy ước
       (mọi repo fork). Workflow = làn C.
7. [ ] Phát hành bản mức `required` (BuildNumber 7, CHANGELOG: một dòng "sửa lỗi bảo mật ở trình cài đặt và khi mở tệp được dựng cố ý" - không
       nêu cách khai thác); 👤 ký 2 `.sig` + Publish theo `docs/vi/PHAT-HANH.md`; sau Publish: `phien-ban.json`, Scoop, `/tai-ve/`, phiếu WEB.
8. [ ] Sau phát hành: MỘT advisory riêng tư (bản nháp) gộp LO-0040 + SEC-GO + SEC-UP, ghi công dự án gốc + người báo gốc (@1ceS1amese cho
       GHSA-x2fp/vq2m), bản bị ảnh hưởng `<= 26.12.1601`, bản vá = bản mới; 👤 duyệt trước khi công bố. Đóng LO-0040.

## 4. Bẫy đã gặp

- Hook quyền chặn lệnh Bash chứa `[..` / `[.ghsa_id` (tưởng glob) ⇒ sửa mã C# bằng Edit, jq bằng python.
- Bản vá gốc lưu ở `/tmp/claude-1000/s/444764672719/scratchpad/va/` (mất khi khởi động lại). Tạo lại: `git clone --filter=blob:none
  https://github.com/KnifeLemon/Filee` rồi `git format-patch -1 --stdout <sha>`, đổi tên bằng `tools/doi-ten-tsufiles.py --tep` + sed đường dẫn.
- `dotnet build` trên máy ~7 phút: chạy nền.

## 5. Bài học rút ra

- Hard fork vẫn phải có nguồn cấp advisory của dự án gốc theo lịch; "theo dõi thủ công" không có bước cụ thể = không theo dõi.
- Trước khi công bố advisory cho lỗi của mình, đối chiếu advisory của dự án gốc: lỗi cùng lớp (nâng quyền + thư mục người dùng) thường đi thành chùm.

## 6. Kết quả (phiên nhận điền)

- **Đã làm**: mục 1-6 xong - #350, #351, #352 (+ #353 sửa fuzz, #354 xử lý ghi chú rà #350); AKB ISS-20261216-1506-c3e4,
  LES-20261216-1525-0dad; phiếu KN-0064 (bộ quy ước đã đóng, v13.100.0). Mục 7 xong: `v26.12.1602` đã Publish, Scoop #69, `phien-ban.json` #356, WEB-0043. Mục 8: nháp GHSA-qpqg-8mqx-h6hr (dữ liệu gốc chỉ ghi
  1ceS1amese là người báo của GHSA-vq2m, không của GHSA-x2fp).
- **Ngày**: 16/12/2026
