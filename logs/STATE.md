# STATE.md - Trạng thái project TsuFiles (repo tsumind-org/tsufiles)

> Agent đọc file này ở đầu mỗi phiên và cập nhật ở cuối mỗi phiên. Quy trình: `.standards/docs/AGENT_PROTOCOL.md`.
> Tiến độ theo Phase: `docs/PLAN.md`. Lịch sử trước 25/11/2026 + quyết định đã bị thay: `logs/STATE-luu-tru.md`
> (dọn STATE 02/12/2026).

## Chờ chủ dự án

> ADR-0014 bộ quy ước mục 2.5-2.6 (phiếu KN9R, phân nhóm 03/12/2026). Nhóm A agent tự làm, không ghi ở đây. Mỗi dòng: việc - rủi ro - lệnh.

- [x] 23/12: **tài khoản GitHub** `tsumind-tsudev` thành `tsumind-dev` (HD-0251): sổ máy đã cập nhật, `kiem-tai-khoan-may.sh` OK; phần tsufiles (bước 4) xong ở #407, #409. Nhãn `gh` cũ còn dùng tới bước 3.
- [ ] **C - token**: `WINGET_TOKEN` hết hạn 16/01/2027 (đã ghi sổ hạn, nhắc từ 02/01); winget nộp microsoft/winget-pkgs#507801 chờ moderator (DP-0006).
- [x] 25/12: **token CI Cloudflare** của Environment `production` đã xoay (phiên điều phối), hạn mới 23/01/2027; Website deploy chạy xanh ngay sau đó (run 51632338456).
- [x] 26/12: **tầng 1 Cloudflare**: bó `cloudflare-tsumind-workers` đã có trong kho (HD-0286; dự phòng khi CI hỏng; tầng 0 Environment `production`
      ĐÃ CÓ - deploy CI chạy xanh 08/12 16:22, bản Worker `0a7f9034`).
- [x] 17/12: **`WINGET_TOKEN`** chuyển từ cấp repo sang Environment `packages` (chỉ tag `v*`), bản cấp repo đã xoá (LO-0054). Khi viết bước `komac update` phải khai
      `environment: packages`.
- [x] 16/12: **ký tuyên bố liên tục khoá** (DP-0005): 👤 ký khoá chính + dự phòng, agent kiểm 2/2 hợp lệ, `kiem-lien-tuc-khoa.py` thoát 0; phiếu WEB-0042.
- [x] 23/12: **mẫu đo** - chủ dự án đã chép bộ mới vào `Downloads\test-tsufiles` (4 bản scan: 113-ubnd-hp, 49/2026, 30 (76 trang), 64-l; 1 PDF có lớp chữ: 172/2026).
- [x] 23/12: Microsoft Word đã cài lại trên máy (16.0.20625), đo TG6 được.
- [ ] **DỪNG - ruleset**: ruleset duyệt (phiếu `20261116-01` mục 2) + RQ1 ruleset ADR-0011 (phiên điều phối áp).
- [ ] **C - pháp lý**: rà câu chữ `/privacy/` (kèm câu về thư mục dữ liệu, #225), `/terms/` (LEGAL_COMPLIANCE mục 7 O7, luật sư rà lần cuối).
- [ ] **C - quyết định**: ADR-0012 - cho phép thử bộ đọc DOC/RTF.
- [ ] **C - quyết định**: DP-0006 - đóng PR winget #477194 (mã cũ `tsudev.Files`) và nộp `tsumind.TsuFiles` (kho bên thứ ba, cần `WINGET_TOKEN`).
- [ ] **C - máy chủ dự án** (từ REL1 R4): chép `history.json` từ `%APPDATA%\TsuMIND\TsuFiles.r4-giu` về `%APPDATA%\TsuMIND\TsuFiles` nếu ở đó chưa có, rồi xoá thư mục `.r4-giu`.
- [ ] **C - thiết bị**: thử một lần hộp UAC khi cài/gỡ bản cho mọi người dùng trên máy thường (LO-0040; runner CI không có hộp UAC).
- [ ] **C - 📅 đầu 01/2027**: nộp SignPath nếu đo lại đạt >= 4/6 (phiếu `20261125-02` mục 5).

## Hàng đợi task (làm từ trên xuống)

- [x] 26/12: **Phase TG7** (#423): PDF có lớp chữ sang Word, 11/11 mẫu đúng số trang (trước 8/11), F1 tăng ở mọi tệp; bảng số ở PLAN TG7. Sửa thêm: giá `36.000` vào Excel
      thành 36, ghi đè XLSX/ODS báo lỗi. Đo nhanh: `~/.cache/tsufiles-do/vong7.sh <ra>` (~1,5 phút), bản scan `scan7.sh`, XLSX `oxlsx7.py`. Dọn build: ghi ở R11.
- [x] 26/12: **ĐÃ PHÁT HÀNH `26.12.2601`** (BuildNumber 10, `required`), PLAN R11. Chữ ký 2/2 hợp lệ theo khoá chính; bản kê `github` + `scoop` = 26.12.2601; `/download/` hiện đúng bản;
      thử thật từ 26.12.2401 qua modal bắt buộc ĐẠT (run 51919785449); phiếu WEB-0055. Dọn build: ~0,94 GB. Phát hành khi menu Explorer Windows 11 CHƯA cài thử thật (chờ 👤 cho phép, PLAN R11).
- [x] 26/12: **HD-0286**: `tools/deploy-website.sh` lấy token từ kho qua `tsu-kv`, `--kiem` đạt; khoá ký khai trong `.standards-tep-bi-mat-bo-qua`. Triển khai thật một lần đạt; sửa phần đo để host cũ được 301.
- [x] 26/12: **Phase PS1** (#429): mọi PDF mở qua `PdfSharpGuard`, tệp lồng quá sâu hoặc cây trang vòng báo lỗi thay vì tắt ứng dụng. Chưa phát hành, gom vào bản kế.
      Rà sâu 26/12: Pillow GHSA-rr9w-vmjp-9cg9 vẫn chưa có bản vá; máy này chưa cài `tsuguard`.
- [x] 26/12: **mục mức thấp của R11** (nhánh `fix/r11-muc-thap`), chi tiết ở PLAN R11. Đáng chú ý: PDF có trang `/Rotate 90`, `270` sang Word từng mất con dấu, chữ ký ảnh và liên kết.
      Đối chứng DLL mới với bộ đo cũ phải chép cả `TsuFiles.Core.dll` cùng số bản vào `tsft\app7`.
- [x] 27/12: **ĐÃ PHÁT HÀNH `26.12.2602`** (BuildNumber 11, `required`), PLAN R12. Chữ ký 2/2 hợp lệ theo khoá chính; bản kê `github` + `scoop` = 26.12.2602; `/download/` hiện đúng bản;
      thử thật từ 26.12.2601 qua modal bắt buộc ĐẠT (run 51981067003); phiếu WEB-0056. Dọn build: ~1,5 GB.
      Rà sâu 26/12 còn 1 vi phạm: Pillow GHSA-rr9w-vmjp-9cg9 chưa có bản vá (THREAT_MODEL 6.1). Scoop: đổi `bucket/` xong phải chạy `python3 tools/catalog.py`.
- [x] 30/12: **Phase TG8c XONG** (#451 đến #454, #459, #460, #462, #463): chỉ còn 12 định dạng của ADR-0014; số đo trước và sau ở PLAN TG8c. Bộ mẫu Windows giống 28/28 tệp.
      Đo CLI trên Windows PHẢI đặt `TSUFILES_DATA_DIR` riêng: 29/12 một lần đo quên đặt đã ghi lại `settings.json` thật của máy.
      Khoá chuỗi `error.*`, `notice.*` không còn ai gọi vẫn giữ vì lịch sử của bản cũ dùng. Dọn build: 29/12 ~6,12 GB, 30/12 ~6,6 GB (worktree, bản dựng đo).
- [ ] ⏸ 30/12 22 giờ, dừng để khởi động lại máy. **TG8d dở** trên nhánh `feat/tg8d-trang-trong` (worktree `tg8d`, chưa mở PR):
      - Đã viết: bỏ trang trống; dò nét kẻ mảnh 1 px (ảnh lịch họp 13 cột chỉ ra 6); bỏ vệt máy quét cắt ngang bảng; hàng `(1) (2) (3)` không thành số âm.
      - **Mã dò nét kẻ, vệt quét, hàng số cột và 2 test mới trong `ScanTableOcrTests` CHƯA có kết quả test** (hết giờ trước khi chạy xong): chạy trước tiên.
      - Còn: test cho hàng số cột trong `PdfTablesTests`; `dotnet format`; chạy đủ bộ Engines; dựng lại CLI Windows (lượt dựng cuối bị dừng, `tg8d-app` trong
        `%TEMP%\tsft` không dùng được) rồi đo lại bằng `tg8d.ps1` với `tg8-anh.jpg`, `30d`, `y1`, `y2`, tối đa 3 tệp cùng lúc, xem bằng `~/.cache/tsufiles-do/xem8d.py`;
        dòng rác do dấu chữ hoa bị đọc riêng trong ô (`À⏎À -`, `.Ẳ`); đo lại scan sang Word để chắc không lùi.
      - `y3` và `113-ubnd-hp` báo "không có bảng" là đúng (chỉ có sơ đồ hoặc chữ).
      - PR #465 (npm) và #466 (NuGet): đã đẩy, chờ check xanh rồi gộp; #465 cần rà lại phần lock vừa lùi `vfile`, `unist-util-is`. Engines của #466 đỏ 1 test đo
        thời gian khi máy quá tải, chạy riêng thì đạt. Gộp xong thì #455, #457, #461, #464 đã được thay.
      - Vi phạm RQ còn lại là độ trễ phát hành do #450 (không chạm sản phẩm): ghi lý do vào THREAT_MODEL, chạy lại rà, gửi phiếu cho bộ quy ước.
- [ ] ⚡ TIẾP THEO: **Phase TG8d** (PLAN): trang trống khi PDF sang Word, đo và chỉnh scan sang Excel. Trước đó xử lý 2 vi phạm RQ-dinh-ky (hook đầu phiên).
      Sau đó TG8e (tài liệu, website, phát hành). `MUST NOT` phát hành giữa chừng: chỉ ra bản khi TG8a đến TG8e xong (ADR-0014 mục 5).
- [x] 29/12: **Phase TG8b** (#444, #445, #447, #448, #449): xoá chia sẻ, tải theo liên kết, trang chiếu "Có gì mới", mặt sau và nhóm của vòng chọn, lớp công cụ ở Core; dòng lệnh chỉ còn docx, xlsx, pdf.
      `/privacy/`, `/docs/`, `/cli/` trên website giữ theo bản đang phát hành, sửa ở TG8e. Chưa thử trên Windows thật (thử ở TG8e trước khi phát hành).
- [x] 27/12: **Phase TG8a** (#439, #440, #442 và PR xoá mã mồ côi; tách 4 phần vì diff #438 vượt 20.000 dòng): chủ dự án yêu cầu tối giản, chỉ chuyển Word, Excel, PDF, scan, ảnh (ADR-0014). Còn 4 trang, 5 kiểu chuyển, bỏ mọi cửa sổ công cụ.
      Chủ dự án chốt: giữ vòng tròn rút gọn, gộp PDF, PDF tìm kiếm được, theo dõi thư mục. Chưa thử trên Windows thật và chưa đo ảnh sang Word/Excel bằng Tesseract (việc của TG8d).
- [ ] R11/R12: không còn việc agent tự làm được; các mục mở ở PLAN chờ 👤 hoặc chờ mẫu (Word/Excel). Menu Explorer Windows 11 đã cài thử đạt và gỡ sạch 27/12 (PLAN R11).
- [x] 26/12: **C1 `build_repeatable`** (#420): workflow "Dựng lặp lại" so hai lần dựng trên hai máy, 336/336 tệp giống từng byte. Silver chỉ còn 👤 người thứ hai giữ quyền (`access_continuity`).
      Trước bản phát hành kế: bật menu Explorer Windows 11 một lần từ bản dựng mới (gói MSIX nay mang giờ cố định, chưa thử cài thật). Mục còn của TG5 chờ mẫu: bộ DOCX/XLSX và CV_Y đã mất cùng ổ SSD 22/12, thư mục mẫu chỉ còn PDF.
      Mẫu chép 26/12 chỉ có PDF và ảnh nên hai mục Word/Excel vẫn chờ.
- [x] 26/12: **TG6 trần chi phí cắt hình ở trang scan** (nhánh `fix/tg6-tran-hinh-cat`), chi tiết ở PLAN R10. Chưa phát hành, gom vào bản kế. Đóng phiếu HD-0259 và KN-0074.
      Rà định kỳ: vi phạm còn lại vẫn là Pillow GHSA-rr9w-vmjp-9cg9, 26/12 chưa có bản vá (13.0.0 là bản mới nhất). Đo đối chứng: chép `tsft\app2401` rồi chỉ thay `TsuFiles.Engines.dll`
      (`tsft\app` còn `TsuFiles.Core` 26.12.2301, không chạy được với DLL mới).
- [x] 24/12: **ĐÃ PHÁT HÀNH `26.12.2401`** (BuildNumber 9, `required`), PLAN R10. Chữ ký 2/2 hợp lệ theo khoá chính; bản kê `github` + `scoop` = 26.12.2401; `/download/` hiện đúng bản; thử thật từ 26.12.2301 qua modal bắt buộc ĐẠT (run 51435970381); phiếu WEB-0047. Dọn build: ~5,16 GB. Thẻ + bản nháp `v26.12.2302` bỏ: KHÔNG ký, không Publish.
- [ ] 24/12: **Dời thư mục repo** (HD-0254): chờ 👤 đóng phiên tsufiles, phiên điều phối dời.
- [x] 23/12 (tối): **Phase URL1** (HD-0245): trang website dùng đường dẫn tiếng Anh, 20 dạng đường dẫn cũ 301 thẳng (nguồn `website/src/lib/duong-dan-cu.mjs`), `/bao-mat/` gộp vào `/security/`. App trỏ địa chỉ mới từ bản phát hành kế.
      GỘP #406, production ĐẠT. Trên Linux 13 test `SetupStartTests` đỏ sẵn vì dựng đường dẫn kiểu Windows (`app\...`): lấy `build-core` ở CI làm chuẩn.
      Nhãn app theo `ui-terms.vi.json` xong ở #409 (có cổng CI).
      TIẾP: phát hành bản kế (gom TG6 + URL1, chưa phát hành từ 26.12.2301) hoặc mục còn của TG5.
- [x] 23/12 (tối): **Phase DT3** (HD-0243, HD-0248): bộ quy ước `v13.126.0`, bản quyền chỉ ghi `TsuMIND`, vẫn MIT. Lệnh Scoop đổi ở #408, HD-0248 đóng.
- [x] 23/12 (tối): **TG6 dấu treo đen, khung đơn, hàng số cột, quốc huy** (nhánh `fix/tg6-dau-tron-khung-don`): số trang Word vẫn khớp giấy cả 4 mẫu, chi tiết ở PLAN TG6. TG6 chỉ còn mục ⏸ (giới hạn Tesseract).
      Đo nhanh: `~/.cache/tsufiles-do/do5.sh <ra> <thư mục ảnh>` (~40 giây). TIẾP: gom TG6 vào bản phát hành kế (chưa phát hành từ 26.12.2301).
- [x] 23/12 (tối): **TG6 hình đen trắng ở trang scan** (nhánh `fix/tg6-dau-den-so-do`): quốc huy, dấu, chữ ký đen, sơ đồ khung, dấu "ĐẾN" giữ thành ảnh; số trang Word vẫn khớp giấy cả 4 mẫu.
      Đo nhanh: `~/.cache/tsufiles-do/cat.py` cắt vài trang để OCR (~35 giây), `do3.sh <ra>` đọc lại + Word. OCR trọn văn bản 30 (76 trang) mất hơn 5 phút: chạy nền. Phần còn ở PLAN TG6.
- [x] 23/12 (tối): **TG6 chữ ký số + chữ nghiêng + bảng có khung trong ô** (nhánh `fix/tg6-bang-nghieng-chu-ky`): số trang Word khớp giấy cả 4 mẫu (4/4, 7/7, 1/1, 76/76). Phần còn ở PLAN TG6.
      Đo nhanh: OCR một lần ra `%TEMP%\tsft\ocr2` rồi chỉ chạy bước đọc + một phiên Word cho cả thư mục (`~/.cache/tsufiles-do/do2.sh`, ~40-60 giây); `Quit([ref]0)` để Word ẩn không sót lại.
- [x] 23/12 (chiều): **TG6 lề trên + chữ dưới con dấu** (#399): số trang Word 4/4, 7/7, 1/1, 77/76 (trước 5, 8, 2, 80); chữ dưới dấu đỏ không còn mất. Số đo và phần còn ở PLAN TG6.
      Chủ dự án sắp chuyển máy: script đo cất ở AKB (LES "bộ đo PDF scan sang Word"), văn bản mẫu ở `Downloads\test-tsufiles` phải chép tay, không lên GitHub.
      Rà sâu 13:10: còn 1 vi phạm = Scorecard #28, nay chỉ còn Pillow GHSA-rr9w-vmjp-9cg9 chưa có bản vá (lý do ở THREAT_MODEL 6.1).
- [x] 23/12 (chiều): **TG6 lề phải trang scan** (`BodyRight`, `KeepScanWidth`), số đo ở PLAN TG6. Máy đo dựng lại: `%TEMP%\tsft` (`app` = portable 26.12.2301 + `TsuFiles.Engines.dll`
      đang thử, `in`, `ra-cu`, `ra-moi`), script chấm ở `~/.cache/tsufiles-do`. Không dựng trong `/tmp` (tmpfs 4,4 GB, ăn vào RAM). TIẾP: lề trên (cần Word).
- [x] 23/12 (trưa): **rà định kỳ + SEC-UP mục cuối**: #396 ép `domutils` 4.1.2 (6 advisory ở công cụ dựng website, `npm audit` 4 → 0); #397 chuyển thư mục chính sách
      ImageMagick ngoài Windows vào `WorkFolders.Root` (Windows không đổi, không cần phát hành riêng). Còn GHSA-rr9w-vmjp-9cg9 của Pillow chưa có bản vá (THREAT_MODEL 6.1).
      Bẫy: npm 10 trên máy làm mất trường `libc` trong lockfile ⇒ sửa phụ thuộc website bằng `npx npm@11 install --package-lock-only`; `check:perf` cục bộ dao động khi máy tải nặng, lấy CI làm chuẩn.
- [x] 23/12: **ĐÃ PHÁT HÀNH `v26.12.2301`** (BuildNumber 8, `required`: YamlDotNet GHSA-r5w3-c3gf-w53h, TG5, TG6): 👤 khôi phục hai khoá ký (mất cùng ổ SSD,
      quyền đã siết 600/700) và ký bằng khoá chính; bản kê github + scoop, Scoop bucket #71, `/tai-ve/` đều = 26.12.2301; thử thật cập nhật bắt buộc từ 26.12.1602 ĐẠT. Phiếu WEB-0046. winget chưa nộp (#507801 chờ).
- [x] 22/12: **YamlDotNet 18.1.2** GỘP #390 (GHSA-r5w3-c3gf-w53h, mức cao: tệp YAML vài byte làm sập app; cổng NuGet đỏ ở mọi PR từ khi có advisory).
      Bản đang phát hành 26.12.1602 CÒN lỗi này ⇒ xem dòng phát hành ở "Chờ chủ dự án". **HD-0241** (#391): bộ quy ước v13.114.1, Node 26.15.0 ở CI.
      **Lề trang scan** (TG6): lề theo thân bài, chi tiết ở PLAN TG6. Rà định kỳ 22/12: cảnh báo mở còn lại là Scorecard #28 (YamlDotNet, tự đóng ở
      lượt quét kế; GHSA-rr9w-vmjp-9cg9 của Pillow chưa có bản vá) và #13 (ruleset, chờ chủ dự án).
      **Máy sau sự cố SSD**: `~/.dotnet` đã cài lại (SDK 10.0.405); MẤT `~/.cache/tsufiles-tg6`, `tsft\`, bộ mẫu scan và văn phòng, Chromium của Playwright.
      Các dòng "Máy đo"/"Còn giữ" cũ bên dưới không còn đúng. Dựng nhanh khi thử: `-p:RunAnalyzers=false` (~50 giây thay vì ~4 phút; CI vẫn chạy đủ).
- [x] 18/12 (sáng): **TG6 59-cp chữ đậm + số chương** XONG #384: ngưỡng đậm theo nét thân bài của trang (`ScanText.BoldFrom`),
      số chương theo thứ tự (`Ocr/ChapterNumbers`); "Chương I" dính dòng dưới hoá ra không phải lỗi (ngắt dòng `w:br`). Số đo ở PLAN TG6.
      Token CI website: kho `tsu-kv` CHƯA có token gốc Cloudflare (`cloudflare-tsumind-tao-token`) ⇒ agent không tự xoay được; 👤 tạo lại
      `tsufiles-ci-20261202` (hạn 01/01/2027) hoặc đặt token gốc vào kho. Cầu WSL-Windows hết lỗi từ ~10:00.
      Kiểm bằng Word: 29/29 trang, "Điều N." đậm 31/31. TIẾP: **lề trang scan quá hẹp** (PLAN TG6). Máy đo: `tsft\cli1218` + `tsft\t59\w3.ps1`;
      Linux `~/.cache/tsufiles-tg6` (PDF đã OCR ở `ocr/`, script cũ ở `script-cu/`). Dọn 18/12 (chủ dự án duyệt): scratchpad cũ trong `/tmp`,
      `tsft\cli*` cũ, `phat-hanh-1101`; chiều 18/12 dọn tiếp theo yêu cầu giải phóng ổ C: xoá
      `tsft\{src,gia,gia3,ra*,nuget,tai,ung-vien}` và kết quả đo cũ trong `tg5`/`tg6`, `~/tsf-do`, bản dựng WSL trừ Debug của Engines/Cli. R4 còn mục nào thì
      dựng lại bản giả lập từ `main` (bản vá riêng cất ở `~/.cache/tsufiles-tg6/gia-lap/`). Còn giữ: `tsft\truoc` (registry + dữ liệu app gốc),
      `cli1218`, `t59`, `tg5` (`chuan`, `rhwp`, máy đo), `tg6` (máy đo, `b\in*`).
- [x] 18/12: **HD-0017 XONG** #381 (v13.107.0, job quy ước đọc mô tả PR, 0 vi phạm; rà độc lập ĐẠT). **OCR sửa dấu tiếng Việt** #382
      (chủ dự án: 59-cp.signed.pdf → DOCX không lỗi chữ): `RecognizedAccents` sửa dấu theo cặp từ của chính tài liệu, trang 2 từ sai 8,5% → 1,9%,
      Word 29/29 trang, phông Times New Roman. CÒN (PLAN TG6): dòng tiêu đề IN HOA mất đậm, "Chương II" mất "II", "Chương I" dính dòng dưới.
      AKB LES-20261218-0010-0855. TIẾP: 18/12 thay token CI website; rồi mục còn của TG6.
- [x] 17/12 (đêm): **TG5 CV_Y + test `Absorb`** #379: tách "Kính gửi" khỏi đoạn dưới, đoạn căn đều giữ bề rộng của trang mình, 3 test mới; số đo ở PLAN TG5
      (CV_Y F1 giảm 0,021 dù cấu trúc đúng hơn). PDF→XLSX đo 3 PDF bảng thật: mọi ô khớp, bảng 2 trang ghép đúng.
      CÒN: CV_Y ±5 pt trang 1. TIẾP: phiếu HD-0017 (hạn 16/01/2027); 18/12 thay token CI website.
- [x] 17/12 (khuya): **TG5 "kèm TTr1604"** XONG #376: `StacksUnder` (khối tiêu đề hai cột không bị coi là dòng căn giữa), `ShiftRight` (thụt trang về đúng lề), `SpaceBefore` sau bảng; 5 PDF hành chính cùng số trang 5/5 trên Word. CÒN: CV_Y lệch dọc ~+12 pt trang 1, `Absorb` chưa có test, PDF→XLSX bảng nhiều trang chưa đo (PLAN TG5).
- [x] 17/12 (tối): **TG5 PDF→DOCX đo Word** XONG #374: khoảng dòng cố định (`FixedPitch`) + gộp khối Nơi nhận/chữ ký (`Absorb`); 5 PDF hành chính lệch +1 trang từ 3/5 xuống 1/5 (CV_Y F1 0,309→0,468). CÒN: "kèm TTr1604" 3→4 (quốc hiệu ngắt dòng ở bảng tiêu đề, lề bảng chữ ký), `Absorb` chưa có test tự động; PLAN TG5. Máy đo: `tsft\\m17` + `cham.py` ở scratchpad (không commit).
- [x] 17/12 (chiều): **TG5 PDF→DOCX căn đều đoạn** XONG #372 (`MarkJustifyEdge`: mép phải chung của dòng không-cuối; trước đó 0 đoạn căn đều vì `ContainerRight` bị dòng ngày/khối ký kéo rộng). CÒN (cần Windows + Word): đo lại số trang/F1 5 PDF hành chính, rồi hạ lệch dọc `before` (PLAN TG5). Sau đó AKB.
- [x] 17/12: **C1 silver, ASan menu Explorer** XONG #366. TIẾP: phiếu bàn giao `logs/handover/20261217_BG-0017_ban-giao-sau-c1-asan.md`
- [x] 17/12: **C1 `build_repeatable`** #368: bật `ContinuousIntegrationBuild` trên CI + ghi điều kiện "cùng thư mục" (PHAT-HANH.md); `PathMap`/`DebugType=embedded` không bỏ được đường dẫn PDB do bước XAML Avalonia. CÒN: so hai lần dựng CI cùng commit rồi trả lời Met. TIẾP: TG5 (cần Windows) hoặc ghi chú rà #366 (BG-0017 mục 2.3).
      (`build_repeatable`, rồi TG5).
- [x] 17/12: **Phase SEC-UP** XONG (còn 1 mục chỉ cho Linux, làm khi mở lại Linux - PLAN; phiếu HD-0228 đóng) - MÃ ĐÃ VÁ HẾT trên `main`: #350 (Setup), #351 (bộ đọc tệp), #352 (theo dõi advisory dự án
      gốc, workflow `advisory-goc.yml` chạy thật đạt), #353 (fuzz bấm giờ sai), #354 (xoá lúc khởi động lại); mỗi PR làn C rà opus độc lập. Commit
      gốc còn lại sau 2.5.0 đã đối chiếu: chỉ chạm mã ta không có (cue, GeoPackage, PST, XCF, Gerber, VTF, MSI, .sup, MIDI) ⇒ không chép.
      ĐÃ PHÁT HÀNH `v26.12.1602` (16/12 15:30 UTC, BuildNumber 7, `required`): 👤 ký 2 `.sig` (kiểm độc lập bằng khoá chính HỢP LỆ), chủ dự án ủy
      quyền agent Publish; SHA256SUMS + `gh attestation verify` đạt sau Publish; bản kê github = 26.12.1602 (tự nâng); Scoop bucket #69, bản kê scoop = 26.12.1602; `/tai-ve/`
      và `phien-ban.json` (#356) đã lên; phiếu WEB-0043 (repo tsumind, chưa có phiên nhận). Advisory gộp đã soạn NHÁP riêng tư GHSA-qpqg-8mqx-h6hr.
      16/12 (HD-0228): 2 mục mức thấp gộp #358 (rà opus ĐẠT, đi cùng bản kế); VirusTotal bản này 0/73 cả 5 tệp; thử thật cập nhật bắt buộc
      26.12.1601 sang 26.12.1602 ĐẠT (run 49849028030). Advisory GHSA-qpqg-8mqx-h6hr ĐÃ CÔNG BỐ 16/12 (chủ dự án ủy quyền), LO-0040 + HD-0221 đóng. CÒN: chưa đo chế độ máy
      bay/proxy trên Windows cho bản này; winget #507801 (1601) chờ moderator, nộp 1602 sau khi gói được nhận.
- [x] 17/12 (tối): **TG5 nén dấu cách rhwp - đo xong, KHÔNG nhận** (PLAN TG5, #364): nén toàn cục sửa "DU THAO" (3 → 2 trang) nhưng làm hai công văn
      "1. CV ... (1)/(2)" từ 8 còn 7 trang; đừng thử lại. Còn: đoạn nghiêng trang 1 "DU THAO" dài hơn Word một dòng. LO-0048 (tsuguard) ĐÓNG,
      luật miễn ở `.tsuguard.toml`. Phiếu XD gửi repo ubnd (XD-0072 cổng kiểm trước khi gộp; phiếu tách `frontend/`), chủ dự án ủy quyền
      agent ubnd tự làm; token Cloudflare UBND ở kho `cloudflare-ubnd-pages`, HẠN 16/01/2027 - nhắc gia hạn ~02/01/2027; thu hồi access token
      cũ `20261205` của `may-ubnd` sau khi kiểm đạt.
- [x] 17/12: TG5 dấu "…"/dấu câu qua rhwp (PLAN TG5). Còn: đoạn nghiêng "DU THAO" trang 1 + trang trống. Máy đo `DoTg5Tam` không gọi `PdfTextFlow` nên số XLSX của nó không phản ánh sản phẩm.
- [ ] Phiếu `HD-0227.tsufiles` (chữ "Đồng hành"): mã + website XONG ở PR chore/sync-standards-v13.102.0; CÒN dòng CHANGELOG `vi:` khi gắn thẻ bản kế.
- [x] 16/12: Phiếu `HD-0222b` ĐÓNG, không áp dụng: TsuFiles không nói giao thức Lotus v2, chỉ mở app Lotus Share kèm tệp.
- [x] 14/12: **ĐÃ PHÁT HÀNH `v26.12.1401`** (BuildNumber 5; bản vá OCR #311 + TG5 #304-#313, #298): #315 (rà độc lập opus ĐẠT, sửa 1 câu XLS),
      👤 ký 2 `.sig` + Publish 17:04; bản nháp đủ 9 tệp, VirusTotal 0/73, `gh attestation verify` (provenance + SBOM + bundle) ĐẠT trước và sau Publish;
      bản kê github + scoop = 26.12.1401 (`kenh-phat-hanh.yml` tự nâng github, chạy tay nâng scoop); `phien-ban.json` moiNhat 5 (#316); Scoop bucket #67
      (cài thử thật xanh); `/tai-ve/` đã lên; phiếu WEB-0037 gửi tsumind. CÒN: winget (`WINGET_TOKEN`); chưa đo chế độ máy bay/proxy trên Windows cho bản này.
- [x] 16/12: **ĐÃ PHÁT HÀNH `v26.12.1601`** (BuildNumber 6, `required` vì LO-0040): 👤 ký 2 `.sig` (chủ dự án ủy quyền agent Publish),
      chữ ký kiểm độc lập bằng khoá chính trong `Directory.Build.props` HỢP LỆ; Publish 01:25 UTC, `releases/latest` = v26.12.1601; `kenh-phat-hanh.yml`
      nâng bản kê github (kiểm sau đạt); `gh attestation verify` sau Publish đạt; `/tai-ve/` đã lên; `phien-ban.json` moiNhat 6 (PR này); Scoop bucket #68
      (SHA-256 đối chiếu với tệp tải từ Release). CÒN: soạn advisory LO-0040 + SEC-GO
      (👤 duyệt). Phiếu WEB-0041 đã xử lý; winget #507801 chờ duyệt.
- [x] 16/12: **HD-0220** mã + website GỘP #346 (bộ quy ước v13.99.1, cổng 31 ⇒ 0 dòng; rà độc lập opus 2 lượt: lượt 1 chặn lối tải SHA256SUMS/.sig
      - đã sửa, lượt 2 ĐẠT). Website đã deploy (run 49728172009): `/gop-y/` 200, `/tai/<thẻ>/<tệp>` 302 đúng tệp, `/tai/x/..%2F..` ⇒ 400 (không thoát
      khỏi repo), security.txt chỉ mailto, 6 trang chính 0 href GitHub của hệ. CÒN: app tới người dùng ở bản kế - khi gắn thẻ thêm CHANGELOG
      `vi: Báo lỗi, góp ý và tải về nay mở trang files.tsumind.com`; nộp winget bản kế bằng `tools/winget-manifest.py`
      (trường hiển thị đã trỏ website); 👤 xác nhận hộp thư `contact@`/`security@tsumind.com` nhận thư. Chủ dự án ủy quyền gỡ lịch sử không cần
      thiết (16/12): CHANGELOG + CODE_SIGNING_POLICY hết địa chỉ repo, `check-dist` chỉ còn miễn lệnh cài.
- [x] 16/12: **C1 silver** gộp #338 (hồ sơ + độ phủ 83,1%), #339 (mật khẩu PDF mã hoá DPAPI, rà độc lập 2 lượt ĐẠT), #341 (CFLAGS/LDFLAGS),
      #342 (THREAT_MODEL mục 7 assurance case). Còn: ASan cho menu C, `build_repeatable` (PLAN), 👤 người thứ hai.
- [x] 16/12: rà toàn bộ phiếu cũ: 29 phiếu đã xong hoặc bị thay được đóng kèm lý do. Còn mở thật: LO-0040, HD-0211 (chờ bản phát hành), DP-0005, DP-0006, NB1R (chờ 👤).
- [x] 15/12: **HD-0214** XONG (#327 + thử thật #329: cập nhật thật từ 26.12.1401 bằng lệnh của updater bản đó ⇒ app tự mở lại đúng trang,
      dữ liệu còn; `device_check` đã ghi).
- [x] 16/12: **HD-0211** XONG: thử thật trên runner Windows dùng một lần 26.12.1401 ⇒ modal "Cần cập nhật ứng dụng" ⇒ "Cập nhật ngay" ⇒
      26.12.1601, bản mới không còn modal (PR #347, workflow `thu-cap-nhat-bat-buoc.yml` chạy tay sau mỗi lần phát hành).
- [x] 15/12: **Phase TG6 XONG** (nghiệm thu đạt; mục khung trang trí ⏸ chờ mẫu). Sync bộ quy ước v13.95.2 (PR chore/sync-standards-v13.95.2;
      INSTALL_LOCATIONS 1B.5 lấy mẫu từ `AdminOnlyFolder.cs` - đã đối chiếu đủ 6 bước). Lịch sử TG6: (chủ dự án 14/12, ảnh Word chữ trắng + ô shape): mục 1-2 XONG (PR TG6: PDF scan đã OCR → Word liền mạch, bảng từ
      đường kẻ scan, con dấu thành ảnh; sửa lỗi bỏ chữ OCR nghiêng 0,34°). Mục 3 XONG 15/12: **mặc định PDF → Word = liền mạch** (schema 90;
      số trang khớp Word 13/14 PDF mẫu, còn tờ rơi) - PR TG6 mặc định. 15/12: OCR từng ô bảng + sửa viền dưới giả ở trang scan
      (PR TG6 ô bảng). Còn mục "khung trang trí" (chờ mẫu văn bản hành chính cần) - PLAN TG6.
      Máy đo OCR: `tsft\tg6\c\may\` (`DoTg6Tam-c.cs.txt` + `do.sh`; Tesseract Windows qua WSL hay lỗi `accept4` khi máy bận ⇒ do.sh gọi lại).
      Máy đo cũ: `tsft\tg6\DoTg6Tam-b.cs.txt` (bản mới 15/12; bộ đo `tsft\tg6\b\` + `vong.sh` trong scratchpad cũ đã mất) (chép vào `tests/TsuFiles.Engines.Tests/DoTg6Tam.cs` khi đo, KHÔNG commit; `TG6_FONTDIR=/mnt/c/Windows/Fonts`
      để đo phông Times trên Linux); bản OCR mẫu ở `tsft\tg6\ra`, `tsft\tg6\ra2`. Ghi CHANGELOG ở lần phát hành kế.
- [x] 16/12: **SEC-GO** hai mục còn lại GỘP #336 (thư mục cài theo máy ngoài Program Files; nhật ký + `/LAUNCHFILE`
      của Setup nâng quyền ghi dưới quyền người dùng). CHANGELOG đã viết (26.12.1601); còn 👤 thử hộp UAC.
- [x] 16/12: **HD-0217** XONG (#334, #335, v13.98.1): gói `tsufiles` + `formerNames`, `linux.command` `tsufiles-app`, `check-ma-goi.py` ĐẠT.
- [x] 15/12: **TG5 văn bản hành chính DOCX qua rhwp** - ĐÃ GỘP #332 (6 sửa bố cục, F1 12 DOCX 0,510 → 0,588,
      cùng số trang 7/12 → 9/12; chi tiết PLAN TG5 mục 15/12). Kế: chữ nghiêng ngắt dòng sớm, vùng đầu trang ẩn ở trang 1. Máy đo: `tsft\tg5\DoTg5Tam.cs.txt`
      + `ChamTg5Tam.cs.txt` (F1 nét mực bằng pdfium, không cần pdftoppm); rhwp Windows nay ở `tsft\tg5\rhwp\` (thư mục `tsft\ung-vien\engines` bị xoá
      19:06 15/12, không do phiên này). WSL gọi rhwp.exe hay lỗi `accept4 failed 110` khi máy bận ⇒ máy đo thử lại 8 lần, nghỉ 10 giây.
- [ ] ⚡ TIẾP: **TG5 lớp chữ PDF** - (1) bề rộng đậm/nghiêng XONG (#304); (2) phông ô bảng tính XONG (#305); (3) rich text ô XLSX + phông XLS XONG (#306); (4) khoảng dòng ô + rich text ODS + màu phông XLS XONG (#308). (5) chấm lại lớp chữ 14/12: DOCX 11/11 >= 0,99 sau khi sửa hộp `wrap="none"` (#310); (6) dấu phân cách số tiếng Việt trên trang in bảng tính (ADR-0013, #313); (7) 14/12 pdfium đoán nhầm hướng chữ trang bảng thưa XONG (`PdfTextFlow`, ký tự ẩn kéo ngang chân trang; "ĐỀ NGHỊ" 0,817 → 0,989, BaoCao 0,087 → 0,644). (8) 14/12 đầu/chân trang Excel + vùng in (bỏ nền trắng, không nới theo ô gộp) + khổ ngang/tỉ lệ của Page Setup XONG (`SheetHeaderFooter`, `PrintRange`). (9) 14/12 lưới in + lề theo tệp (XLSX/XLS/ODS; CSV giữ lưới nhạt + 8 mm; chủ dự án ủy quyền agent chọn) - #319. (10) 14/12 đầu/chân trang ODS XONG. Kế: PLAN TG5 (chữ tràn ô cần tệp thử; độ rộng chữ tiếng Việt cho rhwp). Máy đo: `tsft\tg5\DoTg5Tam.cs.txt` (chép vào `tests/TsuFiles.Engines.Tests/DoTg5Tam.cs` khi đo, KHÔNG commit).
      Kế: chấm lại lớp chữ bộ mẫu thật bằng **`rhwp.exe` Windows** (`tsft\ung-vien\engines\rhwp`, chạy từ WSL) - đo trên Linux sai phông
      (AKB LES-20261213-2137-f3fd). Bản thay `pdftoppm` bằng pdfium cho `sosanh.py`: scratchpad phiên này (mất khi khởi động lại). Cách đo đúng: AKB
      LES "do-rhwp-tren-linux" (nạp sẵn cache `RhwpFonts` từ tệp phông, chấm chữ bằng pdfium, KHÔNG pymupdf). Bản chuẩn Word/Excel 20 tệp
      đã dựng lại ở `C:\Users\tsumind\AppData\Local\Temp\tsft\tg5\chuan` (không commit, không tải lên đâu).
- [x] 13/12: **sync bộ quy ước v13.89.0** (nhãn đã có - XD-0057 hết chờ); token chỉ đổi Swico, website build/check:theme 0 lỗi, `check-standards` đạt. Rà quét định kỳ 12/12 sạch (RQ1).
- [x] 13/12: TG5 đo đường dựng sẵn DOCX/XLSX → PDF trên bộ mẫu thật (F1 0,321; mất dấu cách sau chữ ngoài Latin-1 trong lớp chữ PDF;
      2 mục sửa mới ở PLAN). ADR-0012 đề xuất bộ đọc DOC/RTF (DocSharp); 👤 chạy nguyên mẫu bị bộ kiểm tra quyền chặn - chờ chủ dự án.
      `label-pr.yml` sửa (#299: GitHub chặn `pull_request_target` trên repo công khai; phiếu KN-0056 ở bộ quy ước). `fetch-engines-linux.sh` sửa (#300).
- [x] 13/12: **Phase CI1 XONG** (đo: PR tài liệu ~10 giây, CI đầy đủ ~11 phút < 40). TG5: thư viện mới xếp nhóm Văn phòng lên đầu.
- [x] 13/12: **Phase DT2 XONG** (#296): hết tên cũ Filee ngoài định danh tương thích; `naming-old.txt` ⇒ cổng CI check-naming (STRICT) quét luôn Filee;
      rà độc lập opus 2 lượt (lượt 1 chặn: test gỡ cài đặt mất ca tên cũ - đã sửa). `.gitleaksignore` thêm 2 vân tay chuỗi giả của commit gộp (quét lịch sử về 0).
      **WEB2 XONG** (đối chiếu + 4 cổng website xanh). TG5: sửa `docs/ENGINES.md` theo `MicrosoftOfficeConverter`.
- [x] 12/12: **ĐÃ PHÁT HÀNH `v26.12.1201`** (HD-0202 tới người dùng; #293 kèm 3 lỗi rà độc lập opus tìm được - modal thu nhỏ mở lại được, thư mục theo dõi
      không bật lại khi khoá, cập nhật lỗi đưa modal lên; thử Windows thật bản giả lập ĐẠT). 👤 ký + Publish 20:02; `.sig` đủ 2, `gh attestation verify` ĐẠT,
      VirusTotal 0/73; bản kê github + scoop = 26.12.1201; `phien-ban.json` moiNhat 4 (#294); Scoop bucket #65; `/tai-ve/` đã lên; phiếu WEB-0034 gửi tsumind.
      CÒN: winget (`WINGET_TOKEN`); excavator Scoop đỏ do ruleset (LO-0029/LO-0035 ở scoop-bucket).
- [x] 12/12: **HD-0202** XONG phía TsuFiles (#287, #288, #289): modal yêu cầu cập nhật hết toàn màn/luôn-trên-cùng (cửa sổ 640x420, thu nhỏ được, X ẩn vào khay); bỏ `Topmost` ở thẻ báo cập nhật, thẻ engine, toast, thẻ quyền quản trị. Quy ước đã sửa: tsumind-standards #412 (v13.88.0, `APP_INTEGRITY.md` 2.8.0); phiếu HD-0203..0207 đặt ở lotus-share, sound-db, tsuguard, tsuscan, tsutmylink (chưa commit, chờ phiên repo đó). Thử Windows thật (bản giả lập) ĐẠT 12/12; đã phát hành trong 26.12.1201.
- [x] 11/12: **PDF scan → DOCX/DOC ra chữ sửa được** XONG (#271): `JobQueue` tự bật OCR khi PDF có trang scan và đích docx/doc/rtf/odt/txt/md
      (`IScanDetector` ở Tesseract, tắt bằng `Pdf.AutoOcr=false`); Word COM ghi thêm doc/rtf/odt. Đã đo tay Windows: 13nd (85k ký tự), 59-cp, 2324_UBND-VP (.doc).
      Đã đo thêm 154-cp (36k ký tự) và BC rà soát (3 trang, chữ OCR sạch). Còn: bản kế phải đóng gói/tải Tesseract (lần đầu người dùng được
      mời cài engine); lỗi OCR nhỏ (con dấu "ĐẾN", mất chữ đậm ở dòng tiêu đề) chưa xử lý.
- [x] 11/12: sync bộ quy ước 13.84.1 XONG (#273, XD-0052): `UpdateBadge` nay nằm trong cổng `check-logo-nen`. Việc tiếp: **REL1 R2g**.
- [x] 11/12: **REL1 R2g** XONG một phần: nút chính gradient + viền + bóng, bo góc `app.radius`, ẩn thanh độ mềm ở Cú đêm (HD-0146, test
      `NightOwlThemeTests`). Còn kính mờ → **R2h**. KN-0054 XONG (#276, đã chạy thử, mở issue #277 chờ cập nhật dữ liệu `/ban-quyen/` trên máy; `.github/workflows/tac-gia.yml` sang khuôn chỉ-kiểm-mở-issue;
      mẫu `.standards/templates/workflow-chi-kiem/chi-kiem-mo-issue.yml`).
- [x] 11/12: **REL1 R2h** XONG: `GlassBrush`/`GlassBorderBrush` (token `app.glass`) cho menu thả + menu ngữ cảnh Cú đêm, đặc khi tương phản cao/tắt trong suốt
      (`IPlatformServices.PrefersReducedTransparency`); không blur (giới hạn Avalonia). Còn: ảnh chụp Sáng/Tối + xem thật ở R4b.
- [x] 11/12: **REL1 R5 ĐÃ PHÁT HÀNH `v26.12.1101`** (chủ dự án ủy quyền agent ký + Publish, chấp nhận cờ Tamiza): bản kê github + scoop = 26.12.1101,
      website + `phien-ban.json` (#283) đã lên, Scoop bucket #64, phiếu WEB-0027. CÒN: winget (thiếu `WINGET_TOKEN`); thử thật updater 2.4.1 + `scoop update` trên Windows;
      quét lại cờ Tamiza sau 14/12 (`docs/store/antivirus.md` 1b), còn cờ thì nộp báo nhầm.
- [ ] ⚡⚡⚡ TIẾP THEO: mục còn của REL1 R5 (trên) và R4b (chủ dự án ngồi máy).
- [ ] (11/12) **REL1 R4b** còn các mục cần chủ dự án ngồi máy (UAC, thao tác tay) - danh sách ở `docs/PLAN.md` mục R4 (11/12);
      phần agent tự kiểm đã xong, lỗi đè nút gộp #266. Không chờ được thì làm R2f trước. Giữ bộ thử `tsft`.
- [ ] Ghi chú cũ (10/12): **REL1 R4b** - chia phiên R4a (xong) → R4b → R2f → R5 ở bảng trong `docs/PLAN.md` (mục R4).
      R4a: thử lại trên Windows từ `main`, thẻ cập nhật cạnh modal khoá ĐẠT; sửa lỗi mới (vòng chọn nổi trên modal khoá), nhánh
      `fix/rel1-r4-khoa-vong-chon`. Cây thử `tsft\{src,gia}` đã làm mới từ d3ad5a51 + vá PowerShell 5.1 trong `build-explorer-menu.ps1`
      (`utf8NoBOM`, `ArgumentList`) - chỉ trong cây thử; bản giả lập 1001/1002 ở `tsft\ra-gia`. Máy chủ giả:
      `/tmp/claude-1000/s/747384899271/scratchpad/gia/may_chu.py` (mất khi khởi động lại WSL). Phiếu mới MỞ: HD-0160, HD-0182 (làm ở R2f).
- [ ] Nền R4 (10/12): **REL1 R4** - phần đạt/còn ghi từng dòng ở `docs/PLAN.md` R4; 4 lỗi sửa ở nhánh
      `fix/rel1-r4-kiem-windows` ĐÃ GỘP #263 (chưa thử lại trên Windows). Bàn giao: `logs/handover/20261210_REL1-R4_tien-do.md`. Bộ thử: `C:\Users\tsumind\AppData\Local\Temp\tsft` (xoá khi xong R4, gồm ảnh chụp registry `truoc\`).
      Máy chủ dự án: `C:\Program Files\TsuFiles` nay là bản ứng viên 26.12.1001 (chủ dự án đồng ý 10/12); PHẢI trả `history.json` từ
      `%APPDATA%\TsuMIND\TsuFiles.r4-giu` vào `%APPDATA%\TsuMIND\TsuFiles` (thoát app trước). R3 còn chờ XD-0045.
- [x] 10/12: **REL1 R2e** XONG: HD-0135 (#259), HD-0124 logo SVG + sync bộ quy ước 13.76.0 (#260, production đã đổi, phiếu WEB-0022
      gửi tsumind); vá cảnh báo Dependabot #5 `css-what` bằng `overrides` (#261, gỡ khi `svgo` tự nâng).
- [x] 10/12: **REL1 R2d** XONG (PR R2d): HD-0103 HOÀN THÀNH - gỡ cửa sổ Tài trợ + danh sách nhà tài trợ, nút Ủng hộ + modal nguyên văn,
      `LinkPolicy`/`ExternalLinks`/`OpenExternalWindow` cho mọi lối ra, repo ADR-0011 (trang phông chữ cố định), THREAT_MODEL 2.8, website
      `/ung-ho/` bỏ VietQR (PRODUCT_POLICY 3.7.5) ⇒ phiếu WEB gửi tsumind.
- [x] 10/12: **REL1 R2c** XONG (#256): sync bộ quy ước 13.73.0, `check-install-update.sh` thoát 0, ca (f) `UpdateService.SignedLatest`,
      `release.yml` job `install-gate`; HD-0074 HOÀN THÀNH. AKB LES-20261210-1202-18fc. Còn `version_raise` (LƯU Ý, hạn 01/01/2027) ⇒ R5.
- [x] 10/12: **Phase BQ1** XONG (#253, #254; production `/ban-quyen/` 85 người đóng góp; WEB-0017 HOÀN THÀNH; phiếu BQ1 HOÀN THÀNH).

- [ ] ⚠ Quyết định chủ dự án 02/12 (phiếu NB1, tsumind-standards#184; quy ước chi tiết + cổng `check-network-egress` ra ở
      v12.0.0 kèm phiếu con): (1) dữ liệu TUYỆT ĐỐI ở thiết bị - sản phẩm chỉ GET bản kê phiên bản + tải gói cập nhật đã ký;
      KHÔNG thêm mới tài khoản/đăng nhập, báo lỗi qua mạng, gửi chứng thực (TsuFiles: tải engine, kéo thả URL, chia sẻ LAN
      sẽ cần rà theo phiếu con); (2) cập nhật một chạm, Windows cài theo người dùng `%LOCALAPPDATA%\Programs\TsuMIND\<Sp>`;
      (3) Phase TM-L đổi thư mục `~/projects/tsudev-*` → `tsumind-*` (symlink tên cũ). Mục (1) đã làm ở Phase NB1R (#198);
      mục (2) chờ phiếu con.
- [ ] 09/12: website không tự build lại khi Publish bản phát hành (`/tai-ve/` đọc GitHub Releases lúc build, `website.yml` chỉ chạy
      khi sửa `website/**`) ⇒ thêm `website-sau-phat-hanh.yml` (release published ⇒ kích `website.yml` trên `main`), PHAT-HANH mục 7.
- [ ] ⚡⚡ TIẾP THEO (09/12, chủ dự án yêu cầu): **Phase REL1** phát hành bản kế (`docs/PLAN.md`). R0 XONG phần repo 09/12 (PR R0: test
      `LegacyUpdaterCompatTests` chứng minh updater 2.4.0/2.4.1 nhận `v26.M.DDNN` + bộ tên cũ, không cần bản cầu nối; phiếu HD-0063 gửi
      `scoop-bucket`, áp sau Publish). R2a XONG 09/12 - gộp #246 (cổng phiên bản theo bản kê chung có chữ ký, modal khoá + Xuất dữ liệu, `app-integrity.json`; rà độc lập
      opus lần 1 KHÔNG ĐẠT 5 mục ⇒ sửa ⇒ ĐẠT; phiếu WEB-0015 gửi tsumind, XD-0040 chốt bản kê chỉ cấp kênh + URL có số bản + nâng qua API;
      AKB LES-20261209-1722-0225/-69bb). Secret `TSU_VERSIONS_TOKEN` (Environment `versions`, `main` + `v*`) chủ dự án đặt 09/12 - dùng ở R5. Phiếu gửi 09/12 (chủ dự án ủy quyền chọn phương án toàn hệ): KN-0050 tới bộ quy ước (bắt buộc tự nâng bản kê trong CI, Environment `versions`, cổng 5e, script thiết lập) + HD-0065 tới tsumind (bí mật nâng bản kê riêng từng sản phẩm, OIDC dài hạn). Phiếu HD-0074 (13.70.0, 5e TRƯỢT từ 23/12) tiếp nhận ⇒ R2c trong PLAN. R2b XONG phần repo 09/12 (#250: huy hiệu khay/thanh tác vụ/trong app, `update_gate.badge`, cổng 5e ĐẠT; kiểm mắt ở R4).
      R3 soạn XONG 10/12 (`docs/key-continuity/tsufiles.json`, 2 khoá ECDSA P-256) - chờ phiếu XD-0045 (bộ quy ước thêm `ecdsa-p256` vào
      `kiem-lien-tuc-khoa.py`) rồi chốt SHA-256 + 👤 ký (DP-0005 mục 5). **Kế: R2c** (hạn 23/12) - kèm phiếu HD-0086 (bộ quy ước 13.71.0, KN-0050 đóng: khai `version_raise` + mẫu `templates/versions-raise`,
      `.standards/scripts/nang-ban-ke.py`) ⇒ sync thẳng 13.71.0 ở R2c, phần nâng bản kê dùng ở R5. R1 XONG 09/12 - gộp #244 (chỉ tiếng Việt, phiếu HD-0018 điền Kết quả; làn C vì SponsorTests, rà độc lập opus ĐẠT; kèm rút gọn
      nhãn donut vi "Nửa cỡ", "Lấy video" cho vừa lát 50 px). Dọn ở PR sau (mức thấp, rà độc lập): mã chết chọn ngôn ngữ trong Setup
      (`SetupViewModel.Languages/SelectedLanguage/_languagePicked`, `Installer.cs` nối `--language=`, test đi kèm); SponsorTests nên quét
      `README*.md` để bắt README dịch thêm lại; khi làm lại Linux (ADR-0008) đồng bộ `TSUFILES_LANG` của script + `/tai-ve/`. Kế: R2 (cổng phiên
      bản + huy hiệu + `app-integrity.json`). Ghi chú: `doi-ten-tsufiles.py --kiem` thoát 1 vì `LegacyUpdaterCompatTests.cs` (R0) cố ý giữ
      tên tệp cũ `tsudev-files-*` cho updater 2.4.x - CI không chạy `--kiem`; thêm miễn trừ khi sửa công cụ. Test Setup `PayloadTests`/`InstallerTests` đỏ trên WSL do thư
      mục tạm fixture (không liên quan R0) - CI Windows quyết định. #241 gộp: website tự build lại khi Publish.
      Bộ quy ước v13.66.0 đóng KN-0041 (miễn BranchProtectionID chặt hơn, cảnh báo NAMING_OLD rỗng) ⇒ đồng bộ v13.66.0 ở lượt sync kế.
- [ ] Cũ (09/12): CN2 còn CN2e (cùng INT1 đợt 2) + kiểm tay Windows thật ⇒ chọn Phase kế: DT2 (tên Filee, `docs/PLAN.md`),
      TG5 hoặc INT1 đợt 2. Cũ: (1) TG4 XONG 04/12 (G4a-G4f #214-#219, schema 84-89; số đo trong `docs/PLAN.md`). Kế: TG5 (tăng cường
      văn phòng - chủ dự án nhắc lại 03/12: ưu tiên PNG, JPG, WEBP, DOC, DOCX, XLS, XLSX, PDF cho nhân viên văn phòng VN). (2) Phase WEB2 chuẩn hoá website. Rồi INT1 đợt 2. NB1R còn: đo chế độ máy bay + proxy trên Windows trước phát hành.
- [ ] 08/12 (phiên tiếp CN2): rà sâu HD-0061 lần đầu (`logs/RA_QUET.md`, bộ quy ước sync v13.62.0): 2 vi phạm - (1) job "Deploy production"
      của `website.yml` đỏ từ 07/12 vì `files.tsudev.com` nay trả 301 (chuyển hướng tầng zone, D-18): bước kiểm đổi sang "mới 200, cũ 301
      về đúng tên mới"; (2) Scorecard Branch-Protection điểm 5 là trần ADR-0011 - lý do ở `docs/THREAT_MODEL.md` 6.1, phiếu XD-0034 gửi bộ
      quy ước (đề xuất `--cong` bỏ qua khi ruleset đạt RQ1). Còn chỉ báo: 10 phiếu MỞ > 7 ngày, 51 nhánh xa đã gộp chưa xoá. Gộp #235. KN-0035 xong phần đo: cổng `NAMING_OLD` đỏ 1169
      dòng thật (mẫu `filee(?!x|ntr|rr|dit)`, phiếu KN-0039 gửi bộ quy ước về dương tính giả) ⇒ lập Phase DT2 (`docs/PLAN.md`). Bộ quy ước v13.64.0 (XD-0034, KN-0039 đóng): rà sâu 23:17 08/12 = 0 vi phạm. Gộp #238 (sync 13.64.0), #237 (CN2d), #239 (CI: job metadata
      tải FFmpeg ghim từ `engines.json` thay `apt-get` - kho Ubuntu runner chậm làm treo 30 phút; nay 2m33s, 89 test, 0 bỏ qua). Phiếu KN-0041
      (thấp) gửi bộ quy ước.
- [ ] 08/12 (phiên tsufiles-8f): bộ quy ước v13.54.0 gộp (#226, làn C, rà độc lập ĐẠT); `duyet-pr.py` làn C ADR-0024 chạy được trên
      máy (không còn thoát 3). Bản quyền (HD-0009 + HD-0046 mục 4): PR #227 - `LICENSE` chỉ TsuMIND, bản quyền Filee nguyên văn sang
      `THIRD-PARTY-NOTICES.md`, hai tệp rời trong bản Windows. Phiếu: HD-0007 xong phần cổng (CI `security.yml` đã chạy
      `NAMING_LEGACY=full NAMING_STRICT=1`, đạt); HD-0009 còn đổi chữ Filee ở mã/tài liệu ngoài định danh tương thích (740 dòng, phần lớn
      test + định danh giữ theo ADR-0003 - Phase riêng, `NAMING_OLD` chưa có trong `check-naming.sh` v13.54.0); HD-0018 (chỉ tiếng Việt)
      làm ở bản phát hành kế. Phiếu mới: `python3 -I .standards/scripts/tsu-phieu.py moi <LOAI> <chu-de>`.
- [ ] Phase CN2 (`docs/PLAN.md`, phiếu DP-0003, hạn: trước bản phát hành kế): cài theo người dùng `TsuMIND\TsuFiles`, chép dữ liệu,
      cập nhật một chạm (mục 2.7), `app-integrity.json` `install_scope`/`silent_update`. 👤 chốt 04/12: theo người dùng + giữ
      `/ALLUSERS`. CN2a gộp 04/12 (#224, chủ dự án duyệt). CN2b: PR #225 (dữ liệu, nhật ký, engine sang
      `TsuMIND\TsuFiles`, test nâng cấp `UpgradeFrom241Tests`), duyệt qua `duyet-pr.py`. CN2c (cập nhật một chạm) chia CN2c-1..4 trong `docs/PLAN.md`: CN2c-1 gộp #229 (Huỷ + lỗi một câu + Thử lại/Tải thủ công, test (b)-(e); rà độc lập opus ĐẠT, 2 phát hiện đã sửa). CN2c-2 (`/VERYSILENT`, mở lại đúng trang, hỏi lưu trước khi cài) gộp #230. CN2c-3 gộp #231 (cài ngầm thất bại ⇒ mở lại bản cũ + dấu `.update-failed` do Setup không nâng quyền ghi, hộp tiến trình trạng thái lỗi thay hộp mở trình duyệt; rà độc lập opus ĐẠT lượt 2). CN2c-4 gộp #233 (bản Scoop/winget portable cập nhật qua trình quản lý gói, PowerShell ẩn tách rời + dấu `pending`/nhật ký, Scoop `--global` ⇒ chỉ nói lệnh, CLI `tsufiles update [--json]`; rà độc lập opus ĐẠT 2 lượt, test chạy thật script trên runner Windows). CN2c XONG; CN2d XONG phần repo (`tools/winget-manifest.py`, `winget validate` đạt; nộp kho chờ DP-0006 G8); còn CN2e (cùng INT1 đợt 2), kiểm tay Windows thật (thêm: cập nhật một bản Scoop thật). Giới hạn ghi PLAN: chưa Huỷ được lúc hỏi winget. Phiếu KN-0035 (bộ quy ước v13.56.0): sau CN2c chạy lại tiêu chí HD-0009 (`NAMING_OLD` có từ 13.33.0) + thử một dòng sai để chắc cổng đỏ. Kiểm tay Windows thật trước phát hành: nâng cấp từ 2.4.1 giữ cài đặt,
      menu Explorer (`TITLE_FILE` mới) vẫn hiện tiêu đề.
- [ ] Phiếu DP-0006 (`logs/handover/20261204_DP-0006.tsufiles_goi-winget-scoop-tsumind.md`, soạn trước 18/12): manifest winget
      `tsumind.TsuFiles`; đổi mã trên PR winget #477194 chờ chủ dự án.
- [ ] Phiếu DP-0005 (`logs/handover/20261204_DP-0005.tsufiles_lien-tuc-khoa-ky.md`, hạn 18/12): tuyên bố liên tục khoá ký
      updater - cần sync bộ quy ước >= 13.25.0 trước; bước ký là PR nhóm DỪNG (chủ dự án).
- [ ] HH1 (03/12): `## Kế hoạch huy hiệu` ở `docs/PLAN.md` + mục lục `docs/certification/README.md`; hồ sơ BP 16719 sửa
      `homepage_url` → `files.tsumind.com` (đã nộp). 👤 chốt 03/12 (chi phí 0) - HD4R đã áp (#208). Còn: C1 silver; soạn C4.
- [ ] RQ1: Code-Review/Branch-Protection chờ điều phối áp ruleset ADR-0011 (phần repo xong: #201, #207).
- [ ] Phase TM7b (`docs/PLAN.md`): phần chờ mở khoá bên ngoài - email `security@tsumind.com` (TM10), B10 updater + gói
      trên tên mới, TM11 bỏ đọc tên cũ. B9 đã xong (#160).
- [ ] Đo PowerPoint qua Microsoft Office bằng `pptx-1.pptx` (phiếu `20261127-01` mục 5; OCR mặc định `vie` đã có). Cần máy
      Windows thử (bộ nhớ agent "Windows test files").
- [ ] Phase CI1 (`docs/PLAN.md`) còn: đường nhanh PR tài liệu (đã có job `changes` bỏ build), đo CI (PR ~12 phút) - phần còn lại ở TG2.
      Chờ CI: `.standards/scripts/ci-cho.sh <PR>` chạy nền (thay `tools/kich-lai-ci.sh`, phiếu KN1). Repo là fork ⇒ đã đặt
      `gh repo set-default tsumind-org/tsufiles` (không thì `ci-cho.sh` chọn nhầm `KnifeLemon/Filee`).
      Phiếu LO1 đã sửa ở bộ quy ước 13.2.1 (tsumind-standards#206, 👤 duyệt): `ci-cho.sh` lấy REPO theo origin - sync xong bỏ được bước này.
- [ ] Tồn kỹ thuật:
  - ARM64: chủ dự án chốt chỉ một target win-x64 (ADR-0010, #200); ARM64 chạy tay `docs/vi/PHAT-TRIEN.md`. Phiếu KN5 gửi bộ quy ước.
  - `PACKAGING.md` 4.1 muốn một `SHA256SUMS` gộp mọi tệp: chỉ THÊM tệp gộp mới ở bản phát hành kế, không đổi tên/định
    dạng tệp hiện có (trình cập nhật đọc chúng); ghi vào `docs/vi/PHAT-HANH.md`.
  - `tools/thuong-hieu/tao-tai-san.py` có thể ghi `tsufiles.ico` không tất định (phiếu `20261125-02` mục 2.4) - kiểm.
- [ ] Chờ phiếu toàn hệ / repo khác:
  - HD9R (phiếu `logs/handover/20261203-HD9R_*.md`, bộ quy ước 13.14.0 `APP_INTEGRITY.md` 2.6): huy hiệu chấm than vàng/đỏ khi
    chậm bản - làm CÙNG INT1 đợt 2 (repo chưa có cổng phiên bản), trước bản phát hành kế.
  - INT1 đợt 2: cổng phiên bản theo bản kê chung + modal khoá - HẾT CHỜ (02/12/2026): CN1 xử lý ở bộ quy ước v11.6.0,
    `APP_INTEGRITY.md` v1.2.0 mục 2.1.1 (`platforms` + `paused`, macOS tạm dừng không bị khoá oan), 2.5 chuyển tiếp
    `phien-ban.json`, 8.1 cổng phát hành + `app-integrity.json`. Cần sync bộ quy ước v11.6.0 trước.
  - V1 (thống nhất phiên bản, `20261117-V1`): tsufiles là bước 5, chờ bước 2-4 (tsucwico, tsuswico, tsutramon). Giữ bộ tệp
    tên cũ `tsudev-files-*` cho updater 2.4.0-vn.1.
  - P2 phân phối tin cậy: `~/projects/logs/handover/20261117-P2_*.md` hàng 4 + `.standards/docs/DISTRIBUTION_TRUST.md`,
    `VERSIONING.md` mục 2 - khuôn thẻ/tên tệp mới chỉ áp cho bản phát hành KẾ TIẾP (đọc mục 2.4 updater đã cài trước).
  - UI2 phần B: khi bộ quy ước có bảng màu Sáng dịu. PRO1/PRO2 + QR4: chờ thư viện `TsuSync`. TC1/T7 (Pro/Ủng hộ), T8
    (ảnh/video website), M4 theo phiếu toàn hệ `20261119-01`.
- [ ] Trước bản phát hành kế: `homebrew-tap` đóng băng cask (phiếu `20261127-MAC0` ở repo đó). Linux, macOS DỪNG, chưa ấn
      định ngày (chủ dự án chốt 02/12, ADR-0009 bộ quy ước mục 4; repo ADR-0008, ADR-0005)
      (ADR-0005).
- [ ] 📅 **Đầu 01/2027**: đo lại ngưỡng SignPath (phiếu `20261125-02` mục 5, repo `tsumind-org/tsufiles`). Đo 01/12/2026:
      1/6 - KHÔNG nộp. Đạt >= 4/6 ⇒ 👤 nộp, rồi điền `FileeExpectedPublisher`/`FileeExpectedIssuer` (Authenticode).
- [x] 📅 18/12/2026: sổ hạn nhắc token CI `tsufiles-ci-20261202` (hết 01/01/2027) - đã xoay 25/12/2026, hạn mới 23/01/2027.

### Quy tắc thường trực

- PR Dependabot NuGet: chạy `tools/cap-nhat-lock-nuget.sh` (lock file, `--locked-mode`); ở bản phát hành kiểm
  `*.intoto.jsonl` (phiếu `20261116-01`).
- Lỗi môi trường đã biết (không do mã): `AnnotationTests.A_pen_line_text...`, `CadTests.Dxf_to_svg_has_paths_and_text` đỏ cục bộ (thiếu phông Hàn trên WSL);
  `ArchiveTests.Combine...` đỏ khi `/tmp` (tmpfs) còn < 100 MB.
  WSL dùng FFmpeg hệ thống 8.0.1 (Ubuntu, khác bản ghim): 5 `MediaTests` codec không giải mã được + `SizeLimitTests.A_video_too_long...`
  đỏ cục bộ; `MetadataTests.ExifTool_filling_the_memory...` đỏ cục bộ (03/12, phiếu TG4 G4b) - CI là chuẩn.
- Tệp mẫu của chủ dự án `So_Do.pdf`, `pdf-1.pdf`, `pptx-1.pptx` ở thư mục gốc: KHÔNG commit.
- .NET SDK ở `~/.dotnet` nếu chưa vào PATH: `export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH`.

## Đang thực hiện

| Task | Agent | Bắt đầu |
| --- | --- | --- |

## Đã hoàn thành (mới nhất trên cùng)

- 24/12/2026 - **Gỡ hẳn lối Đồng hành** (ADR-0047 bộ quy ước, HD-0251, PR #415): bỏ `SupportWindow`, nút ở Cài đặt và Giới thiệu, chuỗi vi/en, FUNDING.yml, mục README, liên kết trên website; `/ung-ho/` nay 301 về trang chủ. Đồng bộ bộ quy ước v13.144.0. Người dùng thấy ở bản phát hành kế: ghi một dòng vào CHANGELOG khi chọn số bản.
- 03/12/2026 - Phase TG3 G6: website khớp `tsufiles formats` (259) + engine hiện có (bỏ 3D, ICNS, Pandoc, calibre, HWPX, Hancom,
  "21 ngôn ngữ"; "hơn 250"), CHANGELOG thêm gói nhẹ G5, phiếu TG1 mục 5. `docs/ENGINES.md` còn Pandoc/calibre ⇒ mục mới ở TG4.
  Website: build + check-dist + a11y 0 lỗi. Phase TG3 xong.

- 03/12/2026 - Phase TG3 G5: gói nhẹ - ReadyToRun chỉ assembly khởi động (`Directory.Build.targets`), bỏ XML tài liệu + DiaSymReader:
  thư mục win-x64 219 → 191 MB, zip 97 → 85 MB, payload Setup ước 71,7 → 62,5 MB, thời gian mở cửa sổ ngang bản cũ; trimming không áp
  (124 cảnh báo trim). Số đo ở `docs/PLAN.md` Phase TG3.

- 03/12/2026 - Phase TG3 G3c (#211): bỏ mô hình 3D, ảnh → phù điêu 3D, ICNS; schema 83 (`SettingsMigrations.Remove3dIcns`), gỡ
  SharpGLTF + lock file, tab "CAD". Bước di trú v15/v22 không còn thêm 3D (chạy lại vẫn bất biến). `CadTests.Dxf_to_svg...` đỏ cục bộ
  cùng nguyên nhân thiếu phông Hàn như `AnnotationTests`. Website `/dinh-dang/` còn 3D/ICNS, "hơn 260" - sửa ở G6.
- 03/12/2026 - Sync bộ quy ước v13.0.0 → v13.8.0 (cổng đạt, 10 lưu ý cũ). Phiếu KN9R: mục `## Chờ chủ dự án` đầu STATE (nhóm C/DỪNG),
  `AGENTS.md` B.4 trỏ quy trình gộp 6.3.1 + ADR-0014; repo không có tệp cấu hình quyền riêng. Đóng HD3 (mục 4), HD4R (mục 5), FM1 (website đã có Chivo Mono từ STD50, kiểm production).
  Máy: `actionlint` 1.7.12 vào `~/.local/bin` (sha256 `8aca8db9...` khớp checksums bản phát hành, sạch mọi workflow), `zizmor` 1.33.1 qua `uv tool`.

- 03/12/2026 - Gộp #198 (NB1R), #200 + #206 (gộp sau cùng; TG2 xong: một target win-x64, format song song, release chia UI test), #207 (RQ1
  `.gitleaksignore`, thay #202) - 👤 Approve. HD3: định danh git repo = `tsumind-tsudev` (noreply 291851597), viết lại tác giả
  commit, phiếu NM1 đóng. Phiếu gửi bộ quy ước: KN7 ⇒ ADR-0013 (làn A/B), KN9 ⇒ ADR-0014 (ủy quyền toàn phần).
- 03/12/2026 - HD4R mục 1-3: #208 (C4 chỉ đường miễn phí, C6 chỉ SignPath; website đạt CERTIFICATION 2.2 điểm 2 trên production) - tự duyệt bằng
  `nguyentrangtinhsu` theo HD3 (PR của máy, CI xanh, không tệp nhạy cảm) và gộp. #198/#200/#206/#207 CI xanh, CLEAN, chờ 👤 (tệp nhạy cảm).
- 03/12/2026 - Sync bộ quy ước v12.3.0 (#197 gộp) + phiếu KN1 (`ci-cho.sh` thay `kich-lai-ci.sh`). Phase NB1R: PR #198 (kiểm kê đường
  mạng ở phiếu NB1R, `network-egress.json` cổng ĐẠT, kéo liên kết = E5 tắt mặc định ADR-0009, URL trình duyệt không kèm dữ liệu
  người dùng, `/privacy/`). Phiếu CT0 (G0 chuyển bố cục `~/projects`) xong, đã nhắn phiên bộ quy ước.

- 02/12/2026 Phase NN1-W (#188 gộp + deploy tầng 0): `/privacy/`, `/terms/` riêng TsuFiles, FAQ + khối nền tảng ở trang
  chủ, JSON-LD, hreflang vi, `check:perf` (15 trang LCP <= 1,7 s, JS 2,5 KB); `check-dist` kiểm sitemap/JSON-LD/hreflang.
  Lệch `og.png` ↔ `og-image.png` và header tài khoản 4.3 đã nhắn phiên `tsudev-standards`.

- 02/12/2026 - Phase NN1-B XONG + DT1 XONG (gộp #182, #184, #185, #186; chủ dự án tự Approve bằng `nguyentrangtinhsu` theo
  uỷ quyền trong phiên - agent bị bộ phân loại chặn khi Approve thay): đo 0 cảnh báo .NET ⇒ #185 bật `TreatWarningsAsErrors` (NU1901/NU1902 giữ
  cảnh báo); #184 website strictest + `astro check` (sửa lỗi thật `laNgoai` ném ReferenceError ⇒ liên kết cùng trang mở tab
  mới); `docs/THREAT_MODEL.md` STRIDE 7 bề mặt + miễn C + crypto-agility; fuzz thêm 13 mục tiêu (3D, FBX, FIT, ALZ, EGG,
  DICOM, FITS, APNG, hộp MP4) - lượt 5.000 vòng tìm + sửa APNG treo (trần 64 MP, cạnh 16.384) và EGG cấp phát 1,8 GiB.

- 02/12/2026 - Phase DT1 (uỷ quyền chủ dự án: bỏ tên cũ không cần thiết): #181 ĐÃ GỘP (PRODID iCalendar TsuMIND, tệp
  tạm, khoá phông, mutex, định danh, chú thích, dữ liệu test); #182 mở chờ 👤 (vùng code owner). Tên bản đã cài còn
  đọc giữ - bảng ở ADR-0003 mục 9. `dl.filee.sh` đã hết từ UQ2. AKB `LES-20261202-1614-feef`.

- 02/12/2026 - Dọn STATE: hàng đợi chỉ còn việc mở; lịch sử <= 19/11 + quyết định đã thay sang `logs/STATE-luu-tru.md`.

- 02/12/2026 - Phase NN1 XONG (bộ quy ước v11.1.x-v11.3.0; phiếu NN1, DL1, TK1-ADR3 đóng): gộp #174, #176 (#175 tạo
  nhầm bằng tài khoản người duyệt - đã đóng). Tầng 1 `cloudflare-tsumind-workers.env` `--kiem` đạt, deploy Worker
  `d021ce64`; tầng 0: Environment `production` (chỉ `main`) + token CI `tsufiles-ci-20261202`, lần chạy Website
  46836193779 deploy Worker `3da71c75`, `files.tsumind.com` + `files.tsudev.com` 200. #176 Approve bằng `nguyentrangtinhsu`
  theo uỷ quyền trực tiếp TRƯỚC rào ADR-0005 - ngoại lệ ghi ở phiếu AM3; từ nay PR chạm workflow deploy chờ chủ dự án.
  TMP1: dọn scratchpad + `/tmp/filee-engine-tests` (~580 MB).

- 02/12/2026 - Phase VP1 ĐÓNG: bộ lọc COM bận cho Microsoft Office (Excel 8/10 tệp thật), sự kiện JSON báo đúng lỗi
  engine khi hết đường. 01/12: đường kẻ PDF→Word, PDF phông không nhúng sang Excel, chữ hai bên đường kẻ dọc; chủ dự án
  xoá 77 nhánh xa đã gộp + bật tự xoá nhánh khi gộp.

- 01/12/2026 - Khoá cập nhật: XK1 + XK2 ĐÓNG (khoá chính + dự phòng mã hoá bằng passphrase mới, `.enc.pem` trên
  OneDrive, passphrase trong trình quản lý mật khẩu; `sign-checksums-vn.sh` tự nạp + kiểm quyền). MH1 ĐÓNG (#169:
  tệp dữ liệu 600, thư mục 700). TM7XR ĐÓNG (bộ quy ước v10.10.0). Gộp #163, #164, #165, #167, #168, #169.

- 01/12/2026 - Uỷ quyền làm tới hết: gộp #157 (PLAN), #158 (UQ1 bỏ HWP/HWPX, schema 82), #159 (UQ2 repo
  `tsumind-org/tsufiles-assets`, bỏ `dl.filee.sh` + gương R2 upstream - thay P1 #42), #160 (B9 tsumind.com), #161 (UQ3
  vòng khoá + khoá dự phòng - thay P3 #44). Đóng #42, #44.

- 01/12/2026 (tiếp) - Gộp #152, #155 (ADR-0007), #145, #156 (TMD1), #138; chủ dự án uỷ quyền agent tự gộp PR của
  phiên. TMD1 chốt (a): phiên điều phối gắn domain + deploy hộ.

- 01/12/2026 - Đo tên miền `*.tsumind.com` (000, bỏ qua B9); SignPath 1/6 (ghi SEC2); #145 rebase lên `main` + CI
  xanh, chờ duyệt; phiếu ACC1R nhận (CODEOWNERS = #152). Bàn giao `20261201-01`.

- 26/11/2026 - #135 gộp (`f9793724`, TG1 G2; GIỮ WIC vì là bộ đọc JPEG XR duy nhất). SEC3 tsufiles: 0 cảnh báo
  CodeQL/Dependabot/secret, 4 cảnh báo tư thế để mở, zizmor/actionlint sạch, 0 cảnh báo trình dịch. Bàn giao
  `20261126-03`.

- 26/11/2026 - #131 gộp (`64896b08`, G1 chỉ vi + en), #133 gộp (`2d239b01`, engine Microsoft Office; sửa test thứ tự
  tuyến Office/LibreOffice), #134 gộp (`a28477c8`). #135 mở: G2 bỏ Pandoc, Calibre, WIC, Apple Vision, Unhwp (schema 77,
  -4 672 dòng). Phiếu SEC3 nhận từ điều phối. Bàn giao `20261126-02`.

- 26/11/2026 - #130 gộp (`8040fdc0`, PDF -> Word giữ bố cục); #132 gộp (`0aed94aa`): PDF scan -> Word chữ sửa được
  đúng chỗ (Word đo 92 trang scan thật: F1 0,932-0,995), OCR tiếng Việt tessdata_best, CLI `--ocr`. Mở #131 (G1 chỉ
  vi + en), #133 (engine Microsoft Office: 9 DOCX + 8 XLSX trùng 100% bản Word/Excel). Kế hoạch tinh gọn TG1. Bàn giao
  `20261126-01`.

- 25/11/2026 - #126 gộp (`391c97e9`): STD50 PR 2 (trang chủ `cong-cu`, hoạ tiết `quy-dao`, og-image) - phiếu STD50
  ĐÓNG; UI2 phần A (tràn ngang /ban-quyen/ 360, trình chép theme.js, font dự phòng đo thật). #127 gộp (`305347a2`):
  trang `/code-signing-policy/` + đơn SignPath nháp (CHƯA nộp, 1/6). Website deploy version `22a79ee0`, rà production
  12 trang x 3 khổ x 2 chế độ sạch, LCP 0,9-1,5 s, CLS <= 0,0003. Bàn giao `20261125-02`.

- 25/11/2026 - #124 gộp (`783437d3`): chuẩn v5.4.0, bản sắc `files` (token chuẩn trên website + app desktop đọc JSON
  chuẩn lúc build, Lexend, bo góc mem, mặc định Hệ thống), trang `/security/` (SEC2), AV1 + SEC1 ĐÓNG, UI1 test viên
  chỉ báo, preload font (UI2 mục 0). Website deploy version `91a753e3`, đã kiểm nội dung production. Bàn giao
  `20261125-01`.

## Quyết định quan trọng

- 02/12/2026 - Website `files.tsumind.com` (`website/`, Astro tĩnh, Cloudflare Workers Static Assets): deploy tầng 0
  (job "Deploy production" khi gộp `main`) hoặc tầng 1 `tools/deploy-website.sh` (ADR-0003 bộ quy ước). CSP `script-src 'self'`.
- 01/12/2026 - Khoá ký cập nhật ECDSA P-256 riêng, vòng khoá chính + dự phòng (UQ3), cả hai mã hoá lúc lưu trữ
  (XK1/XK2); quy trình `docs/vi/PHAT-HANH.md`. Bản phát hành upstream KHÔNG được chấp nhận. Agent không tự xoay khoá ký.
- 01/12/2026 - Agent tự gộp PR của phiên khi mọi check xanh, không `--admin` (ADR-0007); duyệt code owner bằng
  `nguyentrangtinhsu` chỉ theo rào ADR-0005 bộ quy ước (tệp nhạy cảm ⇒ chờ chủ dự án).
- 13/11/2026 - Tiền tố tệp phát hành GIỮ `tsudev-files-` và gói Linux giữ tệp chạy tên `Filee` (launcher): trình
  cập nhật của 2.4.0-vn.1 chỉ nhận như vậy (ADR-0003 mục 5). Cài mới Windows vào thư mục `TsuFiles`, cập nhật giữ thư
  mục cũ. Biến `FILEE_*` và lệnh `filee` bỏ hẳn (gãy tương thích, ghi CHANGELOG). Dữ liệu di trú một lần, không ghi đè.
- 13/11/2026 - Tên còn phụ thuộc bởi bản 2.4.0-vn.1 đã cài (lối tắt `tsudev-files.lnk`, script Nautilus, tiền tố tệp
  phát hành) gom vào `ForkDefaults.InstalledName`; chỉ đổi ở T3b cùng di trú. Trình cập nhật đã nhận cả tiền tố
  `Filee-`, `tsudev-files-`, `tsufiles-`.
- 13/11/2026 - Kiểu Cú đêm: tím logo đo được `#8840F0` không đạt 4.5:1 làm chữ trên nền tối, nên dùng `#A06BF5` (tối),
  `#6A2BD0` (sáng); màu nhấn cố định, ẩn bộ chọn màu nhấn. Bản cài mới (chưa có settings.json) = Cú đêm + Tối; test App
  dựng theo Soft (`TestApp.cs` đặt lại `Theme`).
- 13/11/2026 - Bắt buộc cập nhật so `ForkDefaults.BuildNumber` (1 = 2.4.0-vn.1, 2 = 2.4.1, +1 mỗi bản). Bản cũ còn
  dùng được không thêm hộp thoại (thẻ cập nhật sẵn có đã nhắc). Quy trình: `docs/vi/CAP-NHAT-BAT-BUOC.md`.
- 12/11/2026 - Tên sản phẩm **TsuFiles**, logo con cú, lệnh `tsufiles` (bỏ `filee` không bí danh), namespace
  `TsuFiles.*`, kiểu giao diện Cú đêm mặc định, repo đổi thành `tsudev-org/tsufiles` ở phase cuối:
  `docs/adr/0003-ten-san-pham-tsufiles.md`. Thay thế các quyết định "giữ tên lệnh `filee`" và tên đích `Tsudev.Files.*`.
- 12/11/2026 - **Ủng hộ theo nền tảng** (chủ dự án ủy quyền; đối chiếu chính sách Google Play/App Store 12/11/2026):
  web hiện đầy đủ; desktop/Android chỉ nút mở trang web ("tự nguyện, 100% tới nhà phát triển, không mở khóa gì");
  iOS App Store ẩn hoàn toàn. tsudev-files chỉ phát hành desktop -> nút mở `files.tsudev.com/ung-ho/`. Chi tiết và
  việc của các repo khác: `~/projects/logs/handover/20261112-02_quyet-dinh-ung-ho-theo-nen-tang.md`.
- 11/11/2026 - **Logo riêng của tsudev-files** (chủ dự án): mọi icon/favicon/logo sinh từ
  `assets/brand/source/logo-tsudev-files.png` (SHA-256 `4fa125994ee807234988b31f5d5493d4fcd361202e2fcc19e456e90b212eab3d`)
  bằng `tools/thuong-hieu/tao-tai-san.py`; không sửa tay tệp sinh ra (`assets/brand/README.md`). Cú tsudev chỉ còn ở
  chân trang website (liên kết hệ sinh thái). Lệch `BRAND_ASSETS.md` mục 12.3 - đã đề xuất ngoại lệ: phiếu `20261111-05`.
- 11/11/2026 - **Ủng hộ chỉ trỏ về tsudev** (chủ dự án; thay quyết định 09/11/2026 "giữ nút tài trợ KnifeLemon"): kênh
  ủng hộ khai DUY NHẤT ở `website/src/data/ung-ho.json`, hiện ở `files.tsudev.com/ung-ho/`; build website từ chối URL
  không https hoặc trỏ về dự án gốc; test `SponsorTests` chặn URL ngoài `files.tsudev.com`/`github.com/tsudev-org`.
  Ghi công tác giả gốc và giấy phép MIT giữ nguyên (nghĩa vụ giấy phép, không phải kênh ủng hộ).
- 11/11/2026 - Thẻ phát hành của fork dạng `v<x.y.z>-vn.<n>`; trình cập nhật bỏ hậu tố, nên bản sửa riêng tiếp theo
  phải tăng số vá (2.4.1...), không chỉ tăng `-vn.<n>`.
- 16/11/2026 - JavaScript Detections zone tsudev.com ĐÃ TẮT (`enable_js=false`, chủ dự án giao phiên tsudev-swico-34;
  lý do: tsuswico `logs/STATE.md`, PR tsuswico#25). Console files.tsudev.com sạch, CSP giữ nguyên. Bật lại Bot Fight
  Mode thì phải bật lại `enable_js`. THAY quyết định 10/11/2026 (ở `logs/STATE-luu-tru.md`).
- 10/11/2026 - Dependabot NuGet bỏ qua bản major (PR #27): bản major chờ upstream KnifeLemon/Filee nâng rồi gộp về.
  Từ 11/11/2026 (PR #36) bỏ qua thêm: PDFsharp >= 6.3 (AGPL, kiểm license lúc chạy), PDFtoImage >= 5.3, Svg.Skia
  >= 5.2, SkiaSharp >= 4 (xung đột Avalonia 12.1), Unhwp (ghim cùng `build/build-native.py`).
- 09/11/2026 - Spending limit GitHub Actions giữ 0 USD; Dependabot chạy hằng tháng và gom nhóm (PR #16) để tiết kiệm phút.
- 09/11/2026 - Không sửa em-dash trong mã kế thừa từ upstream (48 file, gồm dữ liệu test cố ý chứa ký tự ngoài Latin-1): sửa sẽ gây xung đột khi gộp và làm yếu test. Mã MỚI của fork tuân thủ mục 7.1. Từ 10/11/2026 các dòng đó được miễn theo dòng qua `.standards-upstream` (quy ước v3.3.0); khi gộp upstream mới thì cập nhật `ref` trong file đó.
- 09/11/2026 - Repo chuyển sang `tsudev-org` và thành Public (Actions miễn phí, CodeQL, Secret Scanning, runner Windows ARM).
  Hạng sản phẩm: C - Ngoại tuyến.

## Sự cố bảo mật

- (chưa có)
