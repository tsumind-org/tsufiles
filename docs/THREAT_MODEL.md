# Mô hình mối đe dọa TsuFiles (STRIDE)

> Theo `LANGUAGE_SELECTION.md` mục 5.2 quy tắc 5 (bộ quy ước v11.x). Lập 02/12/2026 (Phase NN1-B), gom từ
> [`docs/vi/KIEN-TRUC-BAO-MAT.md`](vi/KIEN-TRUC-BAO-MAT.md) mục 2 và sắp lại theo từng bề mặt tấn công.
> **Cập nhật tệp này TRƯỚC khi viết mã** của tính năng mới chạm dữ liệu, mạng hay quyền; rà lại khi thêm nền tảng
> (GĐ2 Linux, GĐ3 macOS - `docs/ARCHITECTURE.md`).

## 1. Phạm vi và giả định

- Ứng dụng máy tính chuyển đổi tệp **ngoại tuyến** (Windows, Linux; macOS tạm dừng ở 2.4.1), dòng lệnh `tsufiles`,
  trình cài đặt, trình cập nhật. Không máy chủ, không tài khoản người dùng, không telemetry.
- Dữ liệu cao nhất **D3**: tệp người dùng (có thể chứa CCCD, hợp đồng, tài chính) và khoá bí mật ký cập nhật (ngoài
  repo, `docs/vi/PHAT-HANH.md`). Phân loại đầy đủ: `docs/vi/KIEN-TRUC-BAO-MAT.md` mục 1.
- Ranh giới tin cậy: (1) nội dung tệp đầu vào, (2) mạng (GitHub Releases, nguồn tải engine, URL trong thao tác kéo
  thả, mạng nội bộ khi chia sẻ), (3) tiến trình khác trên cùng máy (Explorer, trình duyệt, Lotus Share, engine ngoài),
  (4) chuỗi cung ứng dựng/phát hành.
- Ngoài phạm vi: kẻ tấn công đã có quyền quản trị/root trên máy người dùng; lỗi bên trong engine bên thứ ba (FFmpeg,
  LibreOffice, ImageMagick, Tesseract...) ngoài việc cô lập và ghim băm chúng.

Ký hiệu STRIDE: **S** giả mạo, **T** sửa đổi, **R** chối bỏ, **I** lộ thông tin, **D** từ chối dịch vụ, **E** nâng quyền.

## 2. Bề mặt và bảng STRIDE

### 2.1. Tệp đầu vào + engine ngoài

Bề mặt chính: mọi định dạng người dùng mở. Bộ đọc thuần .NET (managed, an toàn bộ nhớ) cho phần lớn định dạng; engine
ngoài chạy tiến trình riêng.

| STRIDE | Mối đe dọa | Lớp phòng thủ (vị trí) |
| --- | --- | --- |
| T, E | Tệp dựng sẵn khai thác lỗi bộ đọc để chạy mã | Bộ đọc C# managed; fuzz đột biến (mục 4); engine ngoài là tiến trình riêng, không chạy trong tiến trình app |
| T | Ghi tệp ra ngoài thư mục đích (zip slip, symlink) | `Engines/Archives/ArchiveSafety.cs` (chặn `..`, đường dẫn tuyệt đối, symlink, mục mã hoá, kiểm thuộc tính bằng fuzz) |
| I | Tài liệu nhúng liên kết tới URL/tệp ngoài (SSRF, đọc tệp cục bộ) | `Office/LinkedContent.cs`, `Web/LocalNetwork.cs`; XML tắt DTD/resolver, giới hạn thực thể; MsgReader không theo tham chiếu đính kèm |
| D | Bom giải nén, ảnh/mesh khổng lồ, vòng lặp vô hạn | Giới hạn số mục, dung lượng, số bản ghi (`LimitedStream`), kiểm dung lượng trống; mọi tác vụ hủy được; fuzz đo thời gian + cấp phát |
| D | Tệp vài KB khai kích thước khổng lồ: ô ODS/ô gộp lặp cả trang tính, ô bảng trải hàng tỉ vị trí, thư mục lồng > 512 cấp, MOBI HUFF/CDIC tự tham chiếu, gói nén lại chép không đếm, ảnh khai triệu điểm ảnh mỗi cạnh, PDF lồng đệ quy | `OdsReader` (10 triệu ô, khoảng trắng 1.024), `OdsWriter` (ô gộp 10 triệu, 200 triệu vị trí), `HwpxWriter.PlaceCells`/`MarkdownWriter` (16.384 cột, 10 triệu vị trí), `ArchiveSafety` (512 cấp), `HuffCdic` (trần văn bản), `UnpackLimit.Copy/Read`, `MagickSecurity` (chỉ module định dạng app chuyển, tắt MSVG/PS/đọc PDF, trần điểm ảnh/bộ nhớ/đĩa), `PdfContentNesting` (nội dung trang), `PdfSharpGuard` (cấu trúc tệp: đối tượng lồng nhau, luồng nén, chuỗi `/Length`, cây trang; 256 cấp, Phase PS1). Chép từ bản vá dự án gốc 2.5.0 (GHSA-vcp3-99h4-v3wx, Phase SEC-UP); bản tới 26.12.1601 còn lỗi |
| T | Tên tệp có xuống dòng chèn chỉ thị vào danh sách concat của FFmpeg (đọc tệp ngoài danh sách) | `MediaJoining.CanUseConcatList`: tên không an toàn ⇒ ghép bằng bộ lọc, không dùng danh sách (SEC-UP) |
| T, E | Engine tải về bị tráo (chiếm nguồn tải) | SHA-256 ghim trong mã (`EngineDownloads`/`EngineInstaller`); tệp build ở repo `tsumind-org/tsufiles-assets` |
| I | Lộ nội dung tệp | Không lệnh gọi mạng nào trong luồng chuyển đổi (`KIEN-TRUC-BAO-MAT.md` mục 4.2); tệp tạm trong thư mục tạm riêng, dọn khi xong |
| R | - | Không áp dụng (ứng dụng một người dùng, cục bộ); lịch sử chuyển đổi chỉ để người dùng xem |

### 2.2. Trình cập nhật + trình cài đặt

| STRIDE | Mối đe dọa | Lớp phòng thủ |
| --- | --- | --- |
| S, T | Bản cập nhật giả (chiếm repo/CDN, MITM) | HTTPS + SHA-256 + chữ ký ECDSA P-256 riêng của TsuFiles trên `SHA256SUMS` (`.sig` rời), vòng khoá chính + dự phòng (`Directory.Build.props` `TsuFilesUpdatePublicKey`); Authenticode ghim nhà phát hành khi có chứng thư |
| T | Hạ cấp về bản có lỗ hổng | Chỉ nhận số phiên bản lớn hơn bản đang chạy |
| I, T | Lộ/mất khoá ký | Khoá ngoài repo, mã hoá bằng passphrase (`.enc.pem`), dự phòng ngoại tuyến; quy trình xoay khoá `docs/vi/PHAT-HANH.md` |
| E | Trình cài đặt bị chiếm tệp tạm (planting) | Tệp tạm mang tên ngẫu nhiên (GUID); chỉ xin quyền quản trị khi người dùng chọn cài cho cả máy |
| E | Gỡ bản cài theo máy: thay bản sao trình gỡ trong khe trước UAC (LO-0040, `INSTALL_LOCATIONS.md` 1B) | Chỉ xin quyền cho chính `uninstall.exe` trong thư mục cài; tiến trình đã nâng quyền tự chép bản sao vào `%ProgramData%\TsuFiles-Uninstall-<GUID>` (ACL riêng không kế thừa: SYSTEM + Administrators ghi, người dùng chỉ đọc/chạy, chủ sở hữu Administrators, OWNER RIGHTS bỏ quyền ngầm của người tạo) và chạy tiếp từ đó - không `runas` tệp nào ở `%TEMP%`/`%LOCALAPPDATA%` (`UninstallPlan`, test `UninstallPlanTests`). Bản tới 26.12.1401 chép ra `%TEMP%` rồi nâng quyền - sửa ở bản kế |
| E, T | Setup/trình gỡ nâng quyền xoá thư mục của người dùng (`%LOCALAPPDATA%\Filee` đời cũ, cài đặt ở `%APPDATA%`) bị junction hoặc liên kết dẫn sang thư mục khác | `LinkSafeDelete`: duyệt từng cấp, gặp liên kết thì chỉ xoá chính liên kết; mở từng mục bằng handle không đi theo liên kết, xoá qua handle khi đường dẫn thật còn nằm trong cây; thư mục người dùng không hẹn xoá lúc khởi động lại (xoá theo đường dẫn). Test `LinkSafeDeleteTests`, `tools/thu-that-cai-dat.ps1` mục 6. Bản tới 26.12.1601 còn lỗi (Phase SEC-UP) |
| E | Setup nâng quyền nạp DLL từ nơi người dùng ghi được (`%TEMP%\.net` do .NET tự giải nén và dùng lại, thư mục tải về, `PATH`) | `NativeLibraries`: Skia/HarfBuzz là tài nguyên trong Setup, ghi ra thư mục mới của mỗi lần chạy (nâng quyền: `AdminOnlyFolder` ở `%ProgramData%`) và nạp bằng đường dẫn đầy đủ; DLL khác chỉ lấy từ System32; không kèm ANGLE; `CheckSetupIsOneFile` chặn bản dựng có DLL rời. Còn lại: mã khởi động .NET trước `Main` vẫn tìm vài DLL Windows ở thư mục chứa Setup.exe. Bản tới 26.12.1601 còn lỗi (Phase SEC-UP) |
| E | Xoá lúc khởi động lại đi theo đường dẫn bằng quyền SYSTEM: người dùng thường thay tệp/thư mục chờ xoá bằng junction trước khi khởi động lại | `SetupSystem.DeleteAtRestart` chỉ lên lịch khi `MachineInstallFolder.SafeToDeleteByPath`: mục và thư mục chứa chỉ quản trị sửa được, thư mục phía trên chỉ quản trị thay được; còn lại để nguyên và báo |
| D | Máy chủ phát hành không phản hồi | Hết thời gian chờ, không chặn app; lỗi chỉ báo, không thử lại vô hạn |

### 2.3. Kéo thả từ trình duyệt (tải theo URL)

`Core/Web/BrowserDragFormats.cs` (phân tích định dạng kéo thả), `WebDrop.cs`, `WebDownloader.cs`.

| STRIDE | Mối đe dọa | Lớp phòng thủ |
| --- | --- | --- |
| I | SSRF: URL trỏ tới máy này hoặc mạng nội bộ | Chỉ http/https; tự xử lý chuyển hướng (tối đa 5), kiểm từng địa chỉ IP với `LocalNetwork.IsLocal` (luôn cấm, không còn tuỳ chọn mở - ADR-0009 E5); cả đường tải tắt mặc định |
| T, E | Tải về tệp chạy được/trang web giả dạng tài liệu | Đặt tên theo loại thật, không ghi đè, từ chối chương trình và trang web |
| D | Tệp khổng lồ, máy chủ chậm | Giới hạn 2 GiB, hết thời gian chờ, hủy được |
| I | Lộ phiên đăng nhập | GET thuần, không cookie/đăng nhập của trình duyệt |
| T | Dữ liệu kéo thả dị dạng (FileGroupDescriptorW, `text/x-moz-url`...) | Bộ phân tích thuần, có test + fuzz (mục 4) |

### 2.4. Tích hợp Explorer / Finder / Nautilus

| STRIDE | Mối đe dọa | Lớp phòng thủ |
| --- | --- | --- |
| E, T | DLL menu Explorer (C, chạy trong `explorer.exe`) bị khai thác | Mô-đun nhỏ, không C runtime, không đọc nội dung tệp người dùng, không mạng; chỉ đọc một tệp tiêu đề của app và khởi chạy TsuFiles bên cạnh DLL. Miễn quy tắc 2: mục 3 |
| E | PowerShell nâng quyền (`runas`) đăng ký/gỡ gói menu Explorer (`ExplorerMenuRegistration`) | Script truyền nguyên văn qua `-Command` (không `-File`, không nạp script từ thư mục người dùng - `INSTALL_LOCATIONS.md` 1B điểm 4); `Add-AppxPackage -ExternalLocation <thư mục cài>` chỉ đăng ký gói cho Explorer chạy DLL với quyền người dùng, tiến trình nâng quyền không chạy mã trong gói - chấp nhận |
| E | Bản cài theo máy ở thư mục tự chọn mà tài khoản thường sửa được (thay `uninstall.exe`, DLL) | `MachineInstallFolder`: bản cài mới từ chối khi thư mục cha cho tài khoản thường xoá/đổi tên/đổi quyền, tự tạo thư mục với quyền chỉ quản trị ghi (không kế thừa quyền ổ đĩa); bản cập nhật siết lại quyền thư mục chỉ có tệp của TsuFiles |
| E, T | Setup đã nâng quyền ghi tệp trong `%TEMP%` của người dùng (nhật ký, `/LAUNCHFILE`, tệp lỗi PowerShell): liên kết đặt sẵn biến thành ghi đè tệp bất kỳ | Ghi dưới quyền người đang đăng nhập (`NativeMethods.TryAsShellUser`, cờ nội bộ `/USERLOG`); tệp của riêng tiến trình nâng quyền nằm trong thư mục `AdminOnlyFolder` ở `%ProgramData%`. `/LOG=` do quản trị viên tự chỉ định khi chạy nâng quyền thì ghi đúng chỗ họ chọn |
| S | Tiến trình khác giả gói MSIX/CLSID | Gói ký, CLSID cố định khớp manifest; đường dẫn tệp chạy lấy từ vị trí DLL, không từ registry ghi được |
| T | Danh sách tệp dài truyền qua tệp tạm (`--convert-list`) bị sửa | Tệp trong thư mục tạm của người dùng, app xoá sau khi đọc (`CommandLine.DeleteListFile`); mỗi đường dẫn xử lý như đầu vào thường |
| E | Mục menu Nautilus/Nemo/Dolphin (Linux), Finder Services (macOS) bị lợi dụng chạy lệnh | Tệp tích hợp do app ghi vào thư mục của người dùng (`LinuxDesktopIntegration`), dòng `Exec` của tệp `.desktop` truyền đường dẫn làm đối số |

### 2.5. Chia sẻ sang điện thoại (Lotus Share) + chia sẻ trong mạng nội bộ

| STRIDE | Mối đe dọa | Lớp phòng thủ |
| --- | --- | --- |
| S | Máy lạ trong cùng Wi-Fi giả thiết bị nhận/gửi | `Core/Share/`: tắt mặc định, chỉ địa chỉ nội bộ, mã phiên 128 bit so sánh thời gian hằng, mỗi thiết bị mới phải được duyệt, tự tắt sau 15 phút |
| T | Tệp độc gửi vào máy | Làm sạch tên, không ghi đè, chặn đuôi chạy được, gắn Mark-of-the-Web |
| T, D | HTTP smuggling, yêu cầu khổng lồ | HTTP tối giản: 8 KB đầu yêu cầu, bắt buộc Content-Length, chặn tiêu đề trùng, chặn `..`; CSP `script-src 'self'` |
| I | Đọc trộm đường truyền | **Giới hạn chấp nhận**: HTTP trong LAN chưa mã hoá; trang ghi rõ chỉ dùng mạng tin cậy |
| E | "Gửi bằng Lotus Share" chạy chương trình giả | TsuFiles không nói giao thức của Lotus Share: chỉ mở app đã cài (tìm theo AppId bộ cài/mã gói) kèm đường dẫn tệp làm đối số |

### 2.6. Dòng lệnh, thư mục theo dõi, một phiên bản

| STRIDE | Mối đe dọa | Lớp phòng thủ |
| --- | --- | --- |
| T | Biến môi trường/đối số lạ (`TSUFILES_DATA_DIR`...; `TSUFILES_LANG` không còn đọc, ADR-0021) | Danh sách trắng, giá trị lạ về mặc định; khoá JSON đầu ra ổn định (script ngoài phụ thuộc) |
| D | Vòng lặp chuyển đổi trong thư mục theo dõi | `Watching/FolderWatcher.cs`: chỉ nhận tệp đã ổn định, bỏ thư mục kết quả/bản gốc và tệp tạm |
| T | Tệp được ghi dở/tráo giữa chừng | Chờ kích thước + thời gian ổn định và mở không chia sẻ (Windows) trước khi đọc |
| S | Tiến trình khác giả phiên bản đang chạy (mutex + named pipe) | `App/Services/SingleInstance.cs`: tên theo người dùng (Windows `Local\`, theo phiên); tin nhắn chỉ là danh sách đường dẫn, xử lý như đầu vào thường |

### 2.7. Chuỗi cung ứng dựng + website

| STRIDE | Mối đe dọa | Lớp phòng thủ |
| --- | --- | --- |
| T | Action/gói bị sửa | Action ghim SHA, lock file NuGet (`--locked-mode`) + npm, Dependabot, Scorecard |
| T, E | Workflow bị lạm dụng | `permissions` tối thiểu, `persist-credentials: false`, `pull_request_target` không checkout mã PR; CODEOWNERS cho vùng nhạy cảm |
| I | Lộ bí mật | gitleaks trong CI, Environment `production` chỉ nhánh `main`, token theo ADR-0003 bộ quy ước (tầng 0/1) |
| R | Không chứng minh được nguồn gốc bản phát hành | SBOM CycloneDX + GitHub artifact attestation mỗi bản phát hành |
| T | Website bị chèn script | Site tĩnh (Cloudflare Worker), CSP không `unsafe-inline`, `check-dist.mjs`; TypeScript strictest + `astro check` khi dựng |

### 2.8. Lối ra ngoài ứng dụng: URL ngoài danh sách trắng (REL1 R2d, bộ quy ước `PRODUCT_POLICY.md` 3.9, repo [ADR-0011](adr/0011-danh-sach-trang-ngoai-app.md))

| STRIDE | Mối đe dọa | Lớp phòng thủ |
| --- | --- | --- |
| S, T | URL ngoài danh sách trắng (từ ghi chú phát hành, Thông báo bên thứ ba, bản kê, tệp nhập) đưa người dùng tới trang giả mạo; ứng dụng bị dùng làm đường chuyển hướng | Một chỗ mở trình duyệt (`ExternalLinks`); danh sách trắng ghim trong mã (`LinkPolicy`): chỉ `https`, cổng 443, không userinfo, máy chủ so theo nhãn (`tsumind.com`, `*.tsumind.com`, `github.com/tsumind-org/`, bốn trang phông cố định); chặn trên chuỗi gốc ký tự điều khiển/khoảng trắng/`\`/ngoài ASCII, `%` trong authority, `..`/`%2e`/`%2f`/`%5c`; chặn nhãn `xn--` và dấu chấm cuối; mở chuỗi tuần tự hoá lại. Bảng ca test `LinkPolicyTests`, kiểm tĩnh `ExternalLinksTests` |
| S | Bấm nhầm rời ứng dụng | Modal xác nhận ghi rõ đích + địa chỉ đầy đủ (tên miền in đậm), focus Huỷ, Esc/đóng = Huỷ, không "Đừng hỏi lại" |
| I | Log lộ dữ liệu người dùng trong URL bị từ chối | Log chỉ scheme + máy chủ, cắt 100 ký tự, bỏ phần userinfo (`LinkPolicy.LogLabel`) |
| S | Trang phông ngoài hệ (Microsoft, Google, Apple, GitHub `pravins/lohit`) chuyển hướng tiếp | Chấp nhận: đường dẫn cố định trong mã, không tham số do người dùng/tài liệu quyết định; tên phông không vào URL (ADR-0008 bộ quy ước 2.2) |

## 3. Miễn trừ quy tắc 2 (C/C++)

- **Mô-đun C menu Explorer** (`src/*.ExplorerMenu/`, dựng bằng `build/build-explorer-menu.ps1`): kế thừa từ upstream,
  một tệp nguồn nhỏ, không phân tích dữ liệu không tin cậy (chỉ đọc tệp tiêu đề do chính app ghi và thuộc tính shell),
  không mạng. Giữ bằng C vì DLL nạp trong `explorer.exe` phải nhỏ, không phụ thuộc runtime. **Không thêm mã C/C++
  mới**; thay đổi lớn ở mô-đun này phải viết lại bằng Rust (`windows-rs`) hoặc C# AOT trước.
- Engine bên thứ ba bằng C/C++ (FFmpeg, ImageMagick, LibreOffice, Tesseract...): không phải mã của dự án; cô lập
  bằng tiến trình riêng/ghim băm (mục 2.1).

## 4. Fuzz bộ đọc định dạng tự viết

Bộ máy dùng chung: `tests/Shared/FuzzHarness.cs` (đột biến từ đầu vào hợp lệ, kiểm treo, cấp phát, lỗi lập trình),
liên kết vào từng dự án test; mục tiêu ở lớp `ForkFuzzTests` của `tests/TsuFiles.Engines.Tests` và
`tests/TsuFiles.Setup.Tests`. Tệp gốc dựng bằng bộ dựng có sẵn (`GeoBuilders`, `SpreadsheetBuilders`, `MinimalPe`), không
cần tệp mẫu. 200 vòng mỗi mục tiêu ở mỗi lần CI, 20.000 vòng hằng tuần (`fuzz.yml` chạy lớp `ForkFuzzTests` của cả hai
dự án, lọc theo tên lớp nên mục tiêu mới tự vào workflow).

| Bộ đọc | Mục tiêu fuzz |
| --- | --- |
| MOBI/PalmDOC/HUFF-CDIC, Palm database | Có (11/11/2026) |
| ICNS | Bỏ cùng định dạng (schema 83, 03/12/2026) |
| Đường dẫn mục tệp nén (`ArchiveSafety`) | Kiểm thuộc tính (11/11/2026) |
| STL, PLY, OBJ, GLB, 3MF, FBX | Bỏ cùng định dạng (schema 83, 03/12/2026) |
| FIT (GPS) | Bỏ cùng định dạng (schema 84, 03/12/2026) |
| ALZ, EGG | Bỏ cùng định dạng (schema 88, 04/12/2026) |
| DICOM, FITS | Bỏ cùng định dạng (schema 85, 03/12/2026) |
| APNG | Có (02/12/2026). Lượt đầu 5.000 vòng tìm ra 2 lỗi đã sửa: APNG khung khổng lồ/quá cao làm treo (trần 64 MP, cạnh 16.384), EGG độ dài tên 32 bit cấp phát 1,8 GiB (trần 64 KB); giữ làm test hồi quy (ca EGG bỏ cùng định dạng ở schema 88) |
| Hộp MP4/MOV (`MovieBoxes`, Motion/Live Photo) | Có (02/12/2026) |
| Shapefile (PolyLine, Polygon, MultiPoint, PointZ) + DBF | Có (02/12/2026) |
| Bố cục XLS (`XlsLayout`: tệp compound + bản ghi BIFF) | Có (02/12/2026). `XlsLayout.Read` nuốt cả `IndexOutOfRange`, nên fuzz gọi thẳng `WorkbookStream`/`Parse` |
| Chữ trong trường ký của PDF (`PdfStampedText`: đọc qua PdfPig, tự giải nén và viết lại một PDF nhỏ, bộ tách toán tử tự viết) | Có (26/12/2026). Không dùng PDFsharp: nó đọc mọi đối tượng bằng đệ quy, mảng lồng 100.000 cấp làm tràn ngăn xếp và tắt cả tiến trình; PdfPig dừng ở độ sâu có hạn. Trần: 200 trường/trang, 5.000 đối tượng/trang, 6 tầng, 2.000 biểu mẫu/tệp, 256 KB/khung và 32 MB/luồng sau giải nén, tổng 4 MB nội dung khung và 128 MB luồng sau giải nén mỗi tệp |
| Kéo thả trình duyệt (`BrowserDragFormats`: FileGroupDescriptorW, moz-url, uri-list, DownloadURL, `.url`, HTML, data: URL) | Có (02/12/2026) |
| Gói Setup (`SetupPayload`: trailer, PE, giải nén) + bản kê (`PayloadManifest`, kiểm thuộc tính: đường dẫn luôn trong thư mục cài) | Có (02/12/2026). Lượt đầu 20.000 vòng mọi mục tiêu đợt này: không lỗi |

Định dạng chỉ đi qua engine/thư viện bên thứ ba (ảnh qua ImageMagick, văn phòng qua LibreOffice/Microsoft Office, PDF)
do dự án upstream của chúng fuzz (nhiều dự án ở OSS-Fuzz); TsuFiles chỉ ghim phiên bản + băm.

## 5. Crypto-agility (quy tắc 6)

- Chữ ký cập nhật hiện tại: ECDSA P-256 / SHA-256 trên `*SHA256SUMS.txt`, chữ ký `.sig` rời, **không mang tên thuật
  toán**. Định dạng này là hợp đồng với trình cập nhật đã cài (2.4.0-vn.1 trở đi) - GIỮ nguyên.
- Khi đổi định dạng ký hoặc `phien-ban.json` lên schema 2 (cùng bản kê chung `APP_INTEGRITY.md` mục 2.1.1): thêm trường
  `alg` (vd. `ecdsa-p256-sha256`) + số phiên bản định dạng, trình cập nhật bản mới đọc cả định dạng cũ trong một chu kỳ
  phát hành. Ghi quy trình vào `docs/vi/PHAT-HANH.md` lúc làm. Theo dõi ML-DSA (FIPS 204) để chuyển sang chữ ký lai khi
  .NET hỗ trợ ổn định trên mọi nền tảng phát hành.

### 5.1. Mật khẩu mở PDF trong cấu hình sẵn

Trên Windows, `presets.json` giữ mật khẩu mở PDF đã mã hoá bằng DPAPI theo người dùng (`CryptProtectData`, không hiện hộp
thoại), dạng `dpapi:v1:<base64>` (tên thuật toán + phiên bản, đổi được về sau): chỉ đúng tài khoản Windows đó đọc lại được
(trên máy đó; hồ sơ chuyển vùng/domain mang khoá DPAPI theo người dùng). Mật khẩu chỉ ở dạng rõ trong bộ nhớ. Tệp do bản cũ
ghi dạng chữ thường được mã hoá ngay lần mở đầu tiên. DPAPI lỗi (hồ sơ người dùng chưa nạp) thì mật khẩu được ghi như bản cũ
thay vì mất, và mã hoá lại ở lần mở sau. Tệp chép từ máy/tài khoản khác: mật khẩu không giải mã được, cấu hình từ chối tạo PDF
thiếu mật khẩu (`error.pdf_password_elsewhere`) cho tới khi người dùng nhập lại. Lịch sử và gói xuất cấu hình sẵn không chứa
mật khẩu ở dạng nào; zip "Xuất dữ liệu" chép nguyên `presets.json` nên mang bản đã mã hoá. Giới hạn: bản cũ (tới 26.12.1601)
mở tệp mới thấy cấu hình có mật khẩu bị lược nên từ chối chạy, nhưng lưu lại trong trình sửa của bản cũ thì bỏ khoá; bản chữ
thường cũ có thể còn trong `presets.json.broken` hay zip "Xuất dữ liệu" cũ.
Bản Linux/macOS (tạm dừng, ADR-0008) chưa có kho tương đương nên vẫn giữ chữ thường trong tệp quyền 600; làm khi khôi phục nền tảng đó.
Mã: `src/TsuFiles.Platform.Windows/DpapiSecretProtector.cs`, `UserDataStore.OpenPasswords`/`ForDisk`.

## 6. Rủi ro còn lại (chấp nhận có ghi lại)

| Rủi ro | Lý do chấp nhận | Khi nào xử lý |
| --- | --- | --- |
| HTTP chưa mã hoá khi chia sẻ trong LAN | Phiên ngắn, duyệt từng thiết bị, chỉ mạng nội bộ | Khi bỏ chia sẻ HTTP để chỉ dùng Lotus Share (ADR-0004) |
| Chưa có chứng thư Authenticode | Đã có chữ ký ECDSA riêng cho cập nhật; SignPath chưa đạt ngưỡng | Đo lại 01/2027 (STATE) |
| Bản cập nhật của bản cài theo máy nằm ngoài Program Files, trong thư mục lẫn tệp khác hoặc dưới thư mục cha ai cũng sửa được | Chặn cập nhật thì bản vá bảo mật không tới máy; không đổi quyền thư mục có tệp của người dùng. Nhật ký cài đặt ghi cảnh báo; bản cài mới thì từ chối chỗ đó | Không có kế hoạch (ca hiếm) |
| Cài song song với bản gốc dùng chung khoá registry/thư mục | Hard fork, bản gốc hiếm khi cùng máy | `docs/vi/KIEN-TRUC-BAO-MAT.md` mục 6 |

### 6.1. Cảnh báo code scanning chấp nhận / dương tính giả (RQ1, `SECURITY_BASELINE.md` 4.5)

Rà 03/12/2026 (phiếu `logs/handover/20261203-RQ1-tsufiles_ra-quet-sau-bao-mat.md`). Chỉ dismiss cảnh báo có dòng ở bảng dưới;
Scorecard Code-Review/Branch-Protection KHÔNG dismiss (ADR-0011 bộ quy ước - phiên điều phối áp ruleset 1 người duyệt).
Rà sâu 08/12/2026 (HD-0061): ruleset `main-protection` đã đúng RQ1 (1 người duyệt, `bypass_actors = 0`); Branch-Protection còn điểm 5 với
đúng hai dòng "1 người duyệt" và "up-to-date branches tắt" - trần của ADR-0011, ruleset thuộc nhóm DỪNG nên repo không tự nâng. Chấp nhận ở
mức repo; `gh-ra-quet.sh --cong` vẫn đếm là vi phạm cho tới khi bộ quy ước xử lý phiếu XD-0034.

| Cảnh báo | Kết luận | Xử lý |
| --- | --- | --- |
| CodeQL `cs/cleartext-storage-of-sensitive-information` (`Program.cs`, ghi `ElevationState` vào log) | Dương tính giả: CodeQL coi tên hằng `IntegrityLevel.Untrusted` là dữ liệu nhạy cảm; thực chất là mức toàn vẹn Windows công khai (Low/Medium/High), không phải bí mật | Dismiss "false positive". Dòng log giữ: cần để chẩn đoán kéo thả bị UIPI chặn |
| Scorecard Fuzzing (`FuzzingID`) | Repo CÓ fuzz (mục 4: `tests/Shared/FuzzHarness.cs`, `fuzz.yml` hằng tuần 20.000 vòng) nhưng Scorecard chỉ nhận OSS-Fuzz/ClusterFuzzLite hoặc fuzz gốc Go/Rust/Python/JS - không nhận harness .NET tự viết | Dismiss "won't fix". Xét lại nếu chuyển bộ đọc sang Rust (`cargo fuzz`) hoặc Scorecard nhận fuzz .NET |
| Scorecard Maintained (`MaintainedID`) | Repo tạo 09/11/2026 (chuyển vào org, ADR-0003) - Scorecard cho 0 điểm mọi repo dưới 90 ngày tuổi, bất kể hoạt động | Dismiss "won't fix"; tự hết sau 07/02/2027 |
| Scorecard Vulnerabilities (`VulnerabilitiesID`, GHSA-37g9-w4hg-h9qr `ws` < 8.23.0) | Lỗ hổng thật nhưng chỉ ở công cụ dev website (`wrangler` → `miniflare` ghim cứng `ws` 8.21.0), không vào sản phẩm | SỬA: `overrides.ws = 8.23.1` trong `website/package.json`, `npm audit` = 0. Không dismiss - tự đóng ở lượt Scorecard kế; bỏ `overrides` khi `miniflare` tự nâng `ws` |
| Scorecard Vulnerabilities, `npm audit` (`domutils` <= 4.0.2, 6 advisory: GHSA-42h4-gpjh-8xhf, GHSA-qx47-vpjg-465w, GHSA-f3vc-4w2g-4762, GHSA-5pwf-qwq7-cwxj, GHSA-pvqx-4ghw-x6gp, GHSA-67qx-9g9r-35qr) | Lỗ hổng thật (từ chối dịch vụ khi tài liệu lồng sâu) nhưng chỉ ở công cụ dựng website (`astro` → `svgo` → `css-select`), đầu vào là SVG của chính repo, không vào sản phẩm hay Worker | SỬA 23/12/2026: `overrides.domutils = 4.1.2`, `npm audit` = 0. Bỏ `overrides` khi `svgo` tự nâng |
| Scorecard Vulnerabilities, Dependabot (`pillow` 13.0.0, GHSA-rr9w-vmjp-9cg9, mức trung bình) | Chưa có bản vá. Lỗi chỉ ở phép chia/lấy dư của `ImageMath`; `tools/thuong-hieu/` không dùng `ImageMath`, chạy tay, chỉ đọc ảnh của chính repo, không vào sản phẩm | Không dismiss; nâng `pillow` ngay khi có bản vá |
| Scorecard Pinned-Dependencies (`.standards/scripts/ci-cho.sh`, `curl \| python3`) | Thật, trong bản sao bộ quy ước | SỬA: sync bộ quy ước v13.0.0 (đã giữ phản hồi trong biến). Không dismiss |

## 7. Lập luận đảm bảo (assurance case)

**Khẳng định**: TsuFiles đáp ứng yêu cầu bảo mật của mình: tệp người dùng (D3) không rời máy, tệp đầu vào độc hại không
chạy được mã hay ghi ra ngoài thư mục đích, chỉ bản cập nhật do dự án ký được cài, và không tiến trình nào được thêm
quyền ngoài ý người dùng. Lập luận gồm bốn phần; mỗi phần trỏ tới bằng chứng kiểm lại được.

### 7.1. Mô hình mối đe dọa và ranh giới tin cậy

Bốn ranh giới tin cậy ở mục 1 (nội dung tệp, mạng, tiến trình khác trên máy, chuỗi cung ứng) được phân rã thành tám bề
mặt ở mục 2; mỗi mối đe dọa STRIDE có lớp phòng thủ tại vị trí mã cụ thể, hoặc nằm ở bảng rủi ro chấp nhận (mục 6) kèm
lý do và thời điểm xử lý. Tính năng mới chạm dữ liệu, mạng hay quyền phải cập nhật tệp này trước khi viết mã (đầu tệp).

### 7.2. Nguyên tắc thiết kế an toàn được áp dụng

| Nguyên tắc (Saltzer và Schroeder) | Áp dụng trong TsuFiles |
| --- | --- |
| Cơ chế tiết kiệm (economy of mechanism) | Không máy chủ, không tài khoản, không telemetry; DLL menu Explorer nhỏ, không C runtime, không mạng (2.4); máy chủ HTTP chia sẻ tối giản (2.5) |
| Mặc định an toàn (fail-safe defaults) | Tải theo URL, chia sẻ mạng nội bộ tắt mặc định; giá trị lạ của biến môi trường về mặc định (2.6); chữ ký cập nhật sai thì không cài (2.2); dữ liệu không đọc được thì dùng mặc định và giữ tệp hỏng để xem |
| Kiểm tra mọi truy cập (complete mediation) | Mọi URL mở ra ngoài qua một chỗ `ExternalLinks` + danh sách trắng (2.8); mọi đường dẫn giải nén qua `ArchiveSafety`; từng địa chỉ IP của mỗi lần chuyển hướng qua `LocalNetwork.IsLocal` (2.3) |
| Thiết kế mở (open design) | Mã nguồn công khai; an toàn dựa vào khoá ký (ngoài repo) và thuật toán chuẩn (ECDSA P-256, SHA-256, AES-256), không dựa vào giấu cách làm |
| Tách đặc quyền (separation of privilege) | Bản phát hành cần cả hai: CI dựng từ thẻ trên `main` (mã vào `main` qua PR, CODEOWNERS cho vùng nhạy cảm) và chữ ký `SHA256SUMS` bằng khoá chỉ chủ dự án giữ, ký ngoài CI; ứng dụng chỉ cài bản có chữ ký đúng (2.2, 2.7) |
| Đặc quyền tối thiểu (least privilege) | Cài theo người dùng là mặc định, chỉ xin quyền quản trị khi người dùng chọn cài cho cả máy; tiến trình nâng quyền không ghi vào thư mục người dùng ghi được (2.2, 2.4); workflow `permissions` tối thiểu (2.7) |
| Ít cơ chế dùng chung (least common mechanism) | Engine ngoài chạy tiến trình riêng, tệp tạm trong thư mục tạm riêng (2.1); mutex + named pipe theo người dùng (2.6) |
| Chấp nhận tâm lý (psychological acceptability) | Modal rời ứng dụng ghi rõ đích, focus Huỷ (2.8); thiết bị lạ phải được duyệt từng cái (2.5); giao diện chỉ tiếng Việt |

### 7.3. Lỗ hổng phổ biến đã được chặn

| Lớp lỗi (CWE) | Chặn bằng |
| --- | --- |
| Lỗi an toàn bộ nhớ (CWE-787, CWE-125) | Bộ đọc định dạng viết bằng C# managed; mã C duy nhất (menu Explorer) không đọc nội dung tệp (mục 3); fuzz bộ đọc tự viết (mục 4) |
| Duyệt đường dẫn, zip slip, liên kết (CWE-22, CWE-59) | `ArchiveSafety` chặn `..`, đường dẫn tuyệt đối, symlink; Setup nâng quyền không ghi `%TEMP%` người dùng (2.4) |
| XXE, thực thể XML (CWE-611, CWE-776) | XML tắt DTD/resolver, giới hạn thực thể (2.1) |
| SSRF (CWE-918) | Chỉ http/https, kiểm IP từng bước chuyển hướng, cấm mạng nội bộ (2.3) |
| Cạn tài nguyên (CWE-400, CWE-409) | Giới hạn số mục/dung lượng/số bản ghi, kiểm dung lượng trống, tác vụ hủy được, fuzz đo thời gian và cấp phát (2.1) |
| Chuyển hướng mở (CWE-601) | Danh sách trắng `LinkPolicy` + modal xác nhận (2.8) |
| Tải mã không kiểm tính toàn vẹn (CWE-494) | Engine ghim SHA-256 trong mã; cập nhật kiểm SHA-256 + chữ ký ECDSA (2.1, 2.2) |
| Đua kiểm tra rồi dùng khi nâng quyền (CWE-367) | Trình gỡ nâng quyền chạy từ bản sao trong thư mục chỉ quản trị ghi (2.2) |
| Lộ bí mật trong mã (CWE-798) | Khoá ký ngoài repo; gitleaks + GitGuardian trên mọi PR (2.7) |

### 7.4. Bằng chứng

- Test tự động trên mọi PR (CI Windows), độ phủ cả sản phẩm đo hằng tuần với ngưỡng 80% (`.github/workflows/do-phu.yml`).
- Fuzz bộ đọc tự viết (mục 4), CodeQL C#, OpenSSF Scorecard, kiểm phụ thuộc NuGet có lỗ hổng.
- Bản phát hành có SBOM CycloneDX và GitHub artifact attestation; `SHA256SUMS` ký ECDSA kiểm được độc lập.
- Cảnh báo quét mã đã rà và lý do chấp nhận: mục 6.1.
