# PHIẾU TRAO ĐỔI LIÊN DỰ ÁN - CT0/G0: thay đổi chưa commit, nhánh chưa đẩy, worktree trước khi chuyển thư mục

- **Mã phiếu**: 20261203-CT0 (`HD` - chuyển bố cục `~/projects` theo ADR-0010)
- **Từ**: tsumind-standards (phiên `tsudev-standards-87`, điều phối) - **Đến**: `tsufiles`
- **Thời điểm**: 04:36 03/12/2026
- **Trạng thái**: ĐÃ XỬ LÝ (03/12/2026)
- **Ưu tiên / hạn**: vừa - trước lô CT5 của repo này (không trả lời sau 24 giờ ⇒ repo để lô sau, KHÔNG chuyển hộ)
- **AKB**: không

## 1. Bối cảnh

Bộ quy ước chuyển `~/projects` sang bố cục `<org>/<kind>-<slug>` (ADR-0010, `docs/PROJECTS_MIGRATION.md`). Phase CT0 (chỉ đọc)
đã chạy 03/12/2026: `git bundle --all` của repo này nằm ở `~/archive/_bundle/20261203/` (đã verify, có bản mã hoá `age` ở ổ ngoài),
và các tệp chưa commit đã được chụp vào bản WIP mã hoá `~/archive/_bundle/20261203-wip.tar.age` (danh sách: `20261203-wip.lst`).
**Chưa có gì bị di chuyển.** Cổng G0 đòi: repo không còn thay đổi chưa commit HOẶC phiên chủ đã ghi lý do; mọi nhánh đã đẩy.

## 2. Việc / đề xuất cụ thể

- [x] Thay đổi chưa commit (14 mục, liệt kê ở mục 3): phiếu `logs/handover/*` của phiên khác gửi tới ⇒ đọc, điền "Kết quả" và commit theo
      `AGENT_PROTOCOL.md` 7.2; mã/tài liệu dở ⇒ commit vào nhánh tính năng và đẩy (hoặc nhánh tạm `ct/luu-20261203`); tệp không cần ⇒ đưa
      vào `.gitignore` hoặc chuyển ra `~/archive/` (KHÔNG `rm -rf`/`git clean`)
- [x] Nhánh chưa đẩy (1): đẩy lên remote hoặc ghi lý do giữ cục bộ
- [x] Worktree (0): nhánh đã gộp ⇒ `git worktree remove` (sau khi commit/đẩy); còn dùng ⇒ ghi ở mục 7 (lô A sẽ chuyển sang `~/worktrees/`)
- [x] Còn lại gì vì lý do chính đáng ⇒ ghi lý do ở mục 7 + một dòng `logs/STATE.md`

## 3. Bằng chứng (đo 03/12/2026, `git status --porcelain`, `git for-each-ref`, `git worktree list`)

Thay đổi chưa commit:

```text
 M src/TsuFiles.App/Assets/i18n/en.json
 M src/TsuFiles.App/Assets/i18n/vi.json
 M src/TsuFiles.App/Services/AppHost.cs
 M src/TsuFiles.App/Services/ConversionService.cs
 M src/TsuFiles.App/ViewModels/Pages/GeneralPageViewModel.cs
 M src/TsuFiles.App/Views/Pages/GeneralPage.axaml
 M src/TsuFiles.Core/Settings/AppSettings.cs
 M src/TsuFiles.Core/Web/WebDownloader.cs
 M src/TsuFiles.Core/Web/WebDrop.cs
 M tests/TsuFiles.App.Tests/BrowserDropTests.cs
 M tests/TsuFiles.Core.Tests/FolderCopyTests.cs
 M tests/TsuFiles.Core.Tests/UserDataStoreTests.cs
 M tests/TsuFiles.Core.Tests/WebDownloaderTests.cs
?? network-egress.json

```

Nhánh chưa đẩy:

- `feat/nb1r-network-egress`: chưa có nhánh theo dõi trên remote

Worktree:

- không có

## 4. Bài học rút ra

- Phiếu `logs/handover/` do phiên khác thêm vào nằm ngoài git tới khi phiên nhận commit ⇒ `git bundle` không chứa chúng; trước mọi lần
  chuyển/dọn thư mục cần chụp riêng phần chưa commit (CT0 đã làm) và phiên nhận nên commit phiếu ngay khi đọc.
- `git bundle verify` phải chạy trong ngữ cảnh một repo (`git -C <repo> bundle verify`), chạy ngoài repo báo "need a repository".

## 6. Tiêu chí xong

- `git status --porcelain` rỗng (hoặc mục 7 ghi lý do cho từng phần còn lại); mọi nhánh có upstream và không `ahead`; worktree đã gỡ hoặc ghi lý do.
- Gửi một dòng `SendMessage` tới phiên `tsudev-standards-87` (hoặc phiên điều phối hiện hành): "G0 tsufiles: xong / còn <lý do>".

## 7. Kết quả (phiên nhận điền)

- **Đã làm**: 13 tệp + `network-egress.json` là việc dở của Phase NB1R ⇒ commit vào `feat/nb1r-network-egress`, đẩy, PR #198. Nhánh
  `chore/sync-standards-v12.3.0` đã gộp (#197) và xoá cục bộ. Phiếu này commit cùng PR STATE kế tiếp. Không worktree.
- **Ngày**: 03/12/2026
- **Ghi chú cho phiên gửi**: G0 tsufiles xong. Sau thời điểm này repo vẫn có thể có nhánh tính năng đang mở (đã đẩy) của phiên đang làm
  - lô CT5 nên đọc `git for-each-ref` lúc chuyển, không dựa vào số đo 04:36.
