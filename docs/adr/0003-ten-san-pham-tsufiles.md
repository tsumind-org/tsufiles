# ADR-0003: Tên sản phẩm TsuFiles, logo con cú, lệnh `tsufiles`

- **Trạng thái**: Đã chấp nhận (12/11/2026, chủ dự án)
- **Thay thế một phần**: ADR-0001 (tên hiển thị `tsudev-files`), ADR-0002 mục 3 (tên đích `Tsudev.Files.*`,
  `tsudev-files.exe`, giữ bí danh `filee`)

## 1. Bối cảnh

Chủ dự án (12/11/2026) chốt tên sản phẩm mới **TsuFiles** cho thống nhất với hệ sinh thái tsudev, kèm bộ logo con cú
(`assets/brand/source/tsufiles-1.webp`, `tsufiles-2.webp`). Mọi tên cũ (`Filee`, `filee`, `tsudev-files`,
`Tsudev.Files`) phải biến mất khỏi sản phẩm, trừ chỗ giấy phép hoặc lịch sử bắt buộc giữ.

## 2. Quyết định

| Hạng mục | Trước | Sau |
| --- | --- | --- |
| Tên hiển thị | `tsudev-files` | **TsuFiles** |
| Namespace, project, assembly thư viện | `Tsudev.Files.*` | `TsuFiles.*` |
| Định danh C#/MSBuild | `TsudevFiles*`, `Filee*` | `TsuFiles*` |
| Tệp chạy | `Filee.exe`, `filee-cli` | `TsuFiles.exe`, `tsufiles-cli` |
| Lệnh dòng lệnh | `filee` | `tsufiles` - **không** giữ bí danh `filee` (chủ dự án chọn, chấp nhận script cũ gãy) |
| Biến môi trường | `FILEE_*` | `TSUFILES_*` |
| Thư mục dữ liệu, khóa registry, AppGuid | `Filee` | `TsuFiles` + di trú một lần từ chỗ cũ |
| Tệp phát hành | `tsudev-files-<ver>-...` | `tsufiles-<ver>-...` (trình cập nhật bản mới nhận cả hai tiền tố) |
| Repo GitHub | `tsumind-org/tsufiles` | `tsumind-org/tsufiles` - đổi ở phase cuối |
| Website | `files.tsudev.com` | giữ nguyên tên miền; Worker đổi tên `tsufiles` |
| Giao diện | `Soft`, `Material You` | thêm kiểu **TsuFiles Cú đêm** (đen + tím theo logo), mặc định cho cài mới |

Giữ nguyên: thông báo bản quyền MIT của Myeonggu Kim (KnifeLemon) và Filee contributors trong `LICENSE`,
`THIRD-PARTY-NOTICES.md` (bắt buộc theo giấy phép); khóa JSON đầu ra của dòng lệnh; lịch sử (`CHANGELOG.md` bản cũ,
`logs/`, ADR cũ).

## 3. Thứ tự thực hiện (mỗi phase một PR)

1. **T1 - logo**: con cú thay logo dải lụa trong dây chuyền `tools/thuong-hieu/tao-tai-san.py` (gộp cùng PR P6 #47).
2. **T2 - mã nguồn + hiển thị**: `tools/doi-ten-tsufiles.py` thêm bảng `Tsudev.Files` -> `TsuFiles`, chạy `dotnet format`;
   chuỗi giao diện/tài liệu/website sang TsuFiles; kiểu giao diện Cú đêm.
3. **T3 - định danh lúc chạy** (bản 2.4.1, thay P5b): exe, lệnh, biến môi trường, thư mục dữ liệu + di trú, Setup tiếp
   quản bản `2.4.0-vn.*` đã cài và thay lối tắt/icon cũ, ExplorerMenu/COM, GNOME, bundle macOS.
4. **T4 - repo**: đổi tên repo `tsumind-org/tsufiles`, URL trong `ForkDefaults`/`Directory.Build.props`, `git remote`,
   thư mục cục bộ, Worker. Tên `tsudev-files` vào danh sách cấm tạo lại (chuyển hướng GitHub mất ngay khi tên cũ bị
   chiếm, bản 2.4.0-vn.1 đã cài sẽ không cập nhật được).

## 4. Hệ quả

- Bản 2.4.0-vn.1 đã cài cập nhật lên 2.4.1 qua URL cũ (GitHub chuyển hướng), Setup 2.4.1 đổi lối tắt, icon, thư mục.
- Script gọi `filee` phải sửa thành `tsufiles` (ghi rõ trong CHANGELOG 2.4.1).
- Ảnh bìa `tsufiles-1.webp` có chữ "tsufiles.io" và "for the web" không đúng sự thật (sản phẩm là ứng dụng desktop,
  tên miền là files.tsudev.com): chỉ dùng phần con cú, không đăng nguyên ảnh.

## 5. Bổ sung 13/11/2026 - ràng buộc của trình cập nhật bản 2.4.0-vn.1 (khảo sát T3b)

Trình cập nhật trong bản 2.4.0-vn.1 đã cài (`v2.4.0-vn.1:src/Filee.App/Services/UpdateService.cs`) là thứ duy nhất đưa
người dùng hiện có lên bản mới (bản đó chưa có cơ chế bắt buộc cập nhật). Nó đòi:

1. Tên tệp cài khớp `^(?:Filee|tsudev-files)-(\d+\.\d+\.\d+)-` và hậu tố `-win-Setup.exe` / `-linux-<rid>.tar.gz`,
   tệp tổng kiểm `-SHA256SUMS.txt` / `-linux-<rid>-SHA256SUMS.txt` ký bằng khóa cập nhật hiện tại.
2. Linux: gói tar.gz có đúng một thư mục chứa `install.sh` VÀ tệp chạy tên `Filee`; sau `install.sh --upgrade` nó chạy
   lại `<thư mục cài cũ>/Filee --background --whats-new` (thư mục cài cũ: `~/.local/share/filee/application`).
3. Windows: chạy Setup mới; Setup phải tự tiếp quản bản cài dưới AppGuid cũ.

Hệ quả (thay dòng "Tệp phát hành" ở bảng mục 2): **tiền tố tệp phát hành giữ `tsudev-files-`** chừng nào còn cần đưa bản
2.4.0-vn.1 lên bản mới (đổi sang `tsufiles-` sẽ làm các bản đó im lặng không bao giờ cập nhật). Gói Linux giữ tệp
`Filee` (lối chuyển tiếp gọi sang `TsuFiles`) và `install.sh` để lại lối chuyển tiếp ở thư mục cài cũ cho lần chạy lại
đầu tiên. Thư mục dữ liệu và biến môi trường không bị ràng buộc này (T3b-1, `Settings/LegacyDataMigration.cs`).

## 6. Bổ sung 13/11/2026 - T3b-4 (chủ dự án duyệt đổi bundle macOS, repo và thư mục)

- macOS: `TsuFiles.app`, `com.tsudev.tsufiles` (chấp nhận người dùng cấp lại quyền). Linux: extension
  `tsufiles-donut@tsudev.com`, KWin `tsufiles-donut`, WM_CLASS `TsuFiles`, `com.tsudev.tsufiles.desktop`. Windows: giá trị
  Run và khóa `*\shell\TsuFiles`, lối tắt `TsuFiles.lnk`.
- **Giữ có chủ đích** (bản 2.4.0-vn.1 đã cài hoặc dữ liệu người dùng phụ thuộc, không hiển thị cho người dùng):
  tiền tố tệp phát hành `tsudev-files-` và launcher `Filee` (mục 5); thư mục cài Linux `~/.local/share/filee/application`
  và tệp đánh dấu `.filee-package` = `com.filee.app` (trình cập nhật 2.4.0 dùng nó tìm thư mục cài); khóa
  `X-Filee-Managed`; AppGuid Inno Setup và các giá trị `Filee Setup: *` (Setup đọc lựa chọn cũ); định danh gói MSIX
  `Filee.ExplorerMenu` / `CN=Filee` (đổi phải tính lại FamilyName và gỡ gói cũ - tên hiển thị đã là TsuFiles); marker
  engine `.filee-component` (đổi thì engine đã tải bị coi là chưa cài); id hành động Thunar `filee-convert`.

## 7. Bổ sung 13/11/2026 - T4 đổi tên repo

- 13/11/2026: `tsudev-org/tsudev-files` đổi thành **`tsudev-org/tsufiles`** (`gh repo rename`). Secret scanning, push
  protection, ruleset "Bảo vệ main" (id 26937532) giữ nguyên sau khi đổi (đã kiểm). URL cũ chuyển hướng 301, kể cả
  API `repos/.../releases/latest` mà trình cập nhật 2.4.0-vn.1 gọi (đã kiểm chuỗi API -> bản phát hành -> tệp tải).
- **Cấm vĩnh viễn** tạo lại repo/fork/đổi tên thành `tsudev-files` trong `tsudev-org` (và `tsudev-tsudev`): chuyển hướng
  mất ngay và bản 2.4.0-vn.1 đã cài sẽ cập nhật từ repo sai. Đã ghi vào `~/.claude/CLAUDE.md` của máy phát triển.
- Mã, tài liệu, website trỏ địa chỉ mới; nhật ký (`logs/`), CHANGELOG bản cũ, ADR cũ giữ nguyên (lịch sử).
- Worker Cloudflare `tsudev-files` và thư mục cục bộ `~/projects/tsudev-files` đổi tên do chủ dự án làm (phiếu bàn giao).

- 30/11/2026 (D-18, TM7 B11): tổ chức `tsudev-org` đổi tên thành **`tsumind-org`**; repo giữ tên `tsufiles`. Mã, tài
  liệu, website, workflow trỏ `tsumind-org/tsufiles`; URL cũ còn chuyển hướng. Chứng thực build của bản tới 2.4.1-vn.1
  mang danh tính `tsudev-org/tsufiles` - tài liệu kiểm bản cũ ghi đúng tên đó. Lệnh cấm trên áp cho cả `tsumind-org`.

## 8. Bổ sung 16/11/2026 - bỏ tên cũ khỏi chữ hiển thị, chú thích và tài liệu

Chủ dự án yêu cầu TsuFiles không còn mang tên sản phẩm cũ. `tools/xoa-ten-cu.py` đổi chữ "Filee" đứng riêng thành
"TsuFiles" trong bản dịch, chú thích mã, tiêu đề cửa sổ, thông báo và tài liệu, đổi `filee.ico`/`filee.png` thành
`tsufiles.ico`/`tsufiles.png`; `--kiem` phải ra 0.

GIỮ NGUYÊN (không phải sót):

- Thông báo bản quyền MIT trong `LICENSE`, `THIRD-PARTY-NOTICES.md` và trang `/ban-quyen/`: giấy phép bắt buộc giữ
  trong mọi bản sao, xóa đi là vi phạm bản quyền. Lịch sử (`logs/`, `CHANGELOG.md`, các ADR) cũng giữ.
- Định danh lúc chạy mà bản đã cài còn dùng (mục 5, 6): `Filee.exe`, `Filee.app`, tiền tố tệp phát hành, AppId Inno
  Setup, `Filee.ExplorerMenu`... Gói Linux chép thêm `filee.png` vì lối tắt menu của bản cài trước 2.4.2 trỏ vào tên đó
  và trình cập nhật trong app không chạy lại `install.sh`.
- `ForkDefaults.Brand()` vẫn đổi tên lúc chạy (lưới an toàn cho chuỗi còn sót), test của nó cố ý dùng chữ "Filee".

## 9. Bổ sung 02/12/2026 - dọn tên cũ còn lại (Phase DT1), danh sách tên giữ vì hợp đồng

Chủ dự án uỷ quyền 02/12/2026 bỏ mọi tên cũ không cần thiết. Đã đổi (không bản cài nào đọc các tên này):

- Hiện ra ngoài: mô tả chữ ký Authenticode `/d TsuFiles /du https://files.tsumind.com` (trước là trang của dự án gốc);
  PRODID iCalendar `-//TsuMIND//TsuFiles//EN`; thông tin phiên bản của DLL menu Explorer (Company, Product, Copyright).
- Nội bộ lúc chạy: tệp/thư mục tạm `TsuFiles-update`, `TsuFiles-Setup-*`, `TsuFiles-Uninstall-*`, `tsufiles-thumb-*`,
  `tsufiles-warmup-*`, `tsufiles-msix-*`; khoá phông `fonts:TsuFiles`; tên mutex/pipe `TsuFiles-<băm>`;
  `assemblyIdentity` `TsuFiles.Desktop`; tiền tố danh sách tệp `TsuFiles-convert-` (app nhận cả `Filee-convert-` vì
  Explorer có thể giữ DLL bản cũ qua lần cập nhật).
- Mã nguồn: thư mục `src/TsuFiles.ExplorerMenu/` (`TsuFilesExplorerMenu.c/.rc/.def`), tên định danh
  (`ShellCannotReachApp`, `UsesOwnCopy`...), chú thích còn ghi `Filee.exe`/lệnh `filee`, dữ liệu test.

GIỮ (hợp đồng với bản đã cài; đổi là gãy im lặng):

| Tên | Ai đọc | Bỏ được khi |
| --- | --- | --- |
| Gói menu Explorer `Filee.ExplorerMenu`, `CN=Filee, OID...`, FamilyName, `Application Id="Filee"`, verb `ConvertWithFilee`, `FileeExplorerMenu.dll/.msix`, CLSID | Gói thưa đã đăng ký trên máy (đăng ký lại cần quyền quản trị) | Có lý do đổi manifest (tăng `ManifestVersion`) - khi đó đổi luôn tên + gỡ gói cũ |
| Tiền tố tệp phát hành `tsudev-files-`, regex `^(?:Filee\|tsudev-files\|tsufiles)-` | Trình cập nhật 2.4.0-vn.1 / 2.4.1-vn.1 (mục 5) | Mọi bản đã cài qua cổng bắt buộc cập nhật (V1, phiếu `20261117-V1`) |
| Launcher `Filee` trong gói Linux, thư mục cài `~/.local/share/filee/application`, `.filee-package`, `com.filee.app`, `X-Filee-Managed` | Updater + `install.sh --upgrade` của bản đã cài (mục 5-6) | Như trên |
| Registry Setup `Software\...\Uninstall\Filee`, giá trị `Filee Setup: *`, AppId Inno Setup, `%LocalAppData%\Filee` cũ | Setup khi cập nhật bản cài cũ | Không (giữ để tiếp quản bản 1.x/2.4.0) |
| Dọn `Filee.exe`, `Filee.lnk`, `Filee.app`, `Filee.workflow`, `filee-donut@filee.sh`, log `filee-*.log`, `filee-cli` | Mã di trú/dọn bản cũ | Khi bỏ hỗ trợ nâng cấp từ 2.4.0-vn.* |
| `ForkDefaults.UpstreamName`, `Brand()`, `LICENSE`, `/ban-quyen/`, `.standards-upstream` | Nghĩa vụ giấy phép MIT, lưới an toàn | Không |

Đường dẫn tạm của CI (`filee-screens`, `filee-startup.log`, `filee-smoke`, checkout `filee`) đổi ở PR riêng vì chạm
workflow (vùng chủ dự án duyệt).
