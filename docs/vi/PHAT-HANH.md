# Quy trình phát hành TsuFiles

## 1. Khóa ký cập nhật

- Thuật toán: ECDSA P-256 / SHA-256, chữ ký dạng r||s 64 byte, base64, đặt trong `<tệp>.sig` cạnh mỗi tệp
  `*SHA256SUMS*.txt` của bản phát hành.
- Khóa công khai: `TsuFilesUpdatePublicKey` trong `Directory.Build.props` (được nhúng vào ứng dụng lúc build). Từ UQ3
  (01/12/2026) đây là **vòng khóa**: các khóa cách nhau `|`, tối đa 4, khóa chính đứng đầu; ứng dụng nhận chữ ký của
  bất kỳ khóa nào trong vòng (`UpdateSignature.Verify`). Bản <= 2.4.1 chỉ biết khóa chính.
- Khóa bí mật: `~/.config/tsudev-files/keys/update-key.enc.pem` (PKCS#8 mã hóa AES-256, PBKDF2 200000 vòng, quyền 600,
  **ngoài mọi git working tree**; mã hóa 01/12/2026, cùng khóa - khóa công khai không đổi; bản rõ đã `shred`).
  Passphrase: `~/.config/tsumind/tsufiles-khoa-chinh.env` (`TSUFILES_KHOA_CHINH_MATKHAU`). Ký: `tools/sign-checksums-vn.sh <tệp>`
  - script tự nạp passphrase (không in, chỉ qua `-passin env:`) và TỪ CHỐI nếu tệp không phải của người chạy, khác quyền
  600, thư mục khác 700, hoặc nằm trên `/mnt` (ổ Windows).
  - Bảo vệ tệp passphrase trên máy (quyết định 01/12/2026, phiếu XK2): giữ trên máy để ký thuận tiện; bản gốc ở trình
    quản lý mật khẩu của chủ dự án; KHÔNG chép lên đám mây/ổ Windows; `~/.config` không nằm trong bản sao lưu tuần
    (`sao-luu-tuan` chỉ gói `~/projects`, mã hoá GPG); hook noleak chặn agent đọc giá trị. Máy bị chiếm quyền người dùng
    ⇒ coi như lộ cả khoá lẫn passphrase ⇒ xoay theo mục "Khóa chính bị lộ" bên dưới.
  - `MUST` sao lưu khóa này ra nơi chỉ chủ dự án truy cập (ví dụ: trình quản lý mật khẩu, USB mã hóa). Mất khóa thì mọi
    bản đã cài không tự cập nhật được nữa; người dùng phải tải tay bản mới mang khóa mới.
  - `MUST NOT` commit, gửi qua chat/email, hoặc đưa vào GitHub Secrets trừ khi chuyển sang ký trong CI có môi trường
    được bảo vệ (environment + người duyệt).
  - Sao lưu: tệp `.enc.pem` và passphrase ở HAI nơi khác nhau (không để cùng một dịch vụ đám mây); lên đám mây thì
    passphrase phải ở trình quản lý mật khẩu hoặc gói bằng `age -p` (SECURITY_BASELINE 12.2).
- Khóa dự phòng (UQ3): `~/.config/tsufiles/keys/update-key-du-phong.enc.pem` (PKCS#8 mã hóa AES-256, PBKDF2
  200000 vòng; thư mục 700, tệp 600), khóa công khai `update-key-du-phong.pub.b64` cạnh nó và ở vị trí thứ hai của
  vòng khóa. Passphrase ở `~/.config/tsumind/tsufiles-khoa-du-phong.env` (`TSUFILES_KHOA_DU_PHONG_MATKHAU`, 600; bảo vệ như khoá chính).
  - Đã cất (01/12/2026): tệp `.enc.pem` trên OneDrive, passphrase trong trình quản lý mật khẩu - HAI nơi khác nhau.
    Khóa dự phòng không dùng để ký thường ngày.
  - Ký bằng khóa dự phòng: `tools/sign-checksums-vn.sh ~/.config/tsufiles/keys/update-key-du-phong.enc.pem <tệp>`
    (tự nạp passphrase như khoá chính; không có tệp thì openssl hỏi).
- Khóa chính bị lộ hoặc mất (bản đã cài mang vòng khóa có khóa dự phòng):
  1. Tạo khóa dự phòng MỚI; sửa `TsuFilesUpdatePublicKey` = `<khóa dự phòng hiện tại>|<khóa dự phòng mới>` (bỏ khóa chính).
  2. Phát hành bản mới, ký `SHA256SUMS` bằng **khóa dự phòng hiện tại** - bản đã cài tin nó nên tự cập nhật, và từ đó
     không còn tin khóa chính.
  3. Khóa dự phòng hiện tại thành khóa chính; cất khóa dự phòng mới ngoại tuyến. Ghi sự cố vào `logs/STATE.md` mục
     "Sự cố bảo mật". Khóa chính bị lộ thì `MUST` làm ngay: cho tới bản mới, kẻ giữ khóa ký được bản cập nhật.
- Bản đã cài chưa có khóa dự phòng (<= 2.4.1) mà khóa chính bị lộ: phát hành bản mới ký bằng **khóa cũ** lần cuối (để
  bản đã cài nhận vòng khóa mới), rồi hủy khóa cũ. Mất khóa chính thì các bản đó phải tải tay.

## 2. Số phiên bản

- Khuôn `YY.M.DDNN` (bộ quy ước `VERSIONING.md` 2.1-2.2, Phase REL1 R0) từ bản sau `2.4.1-vn.1`: thẻ `v26.12.1001`, mục
  `## 26.12.1001` trong `CHANGELOG.md` thành ghi chú phát hành, tiêu đề Release `TsuFiles 26.12.1001`. Bản Filee gốc làm nền
  (`ForkDefaults.UpstreamBaseVersion`) chỉ ghi ở màn Giới thiệu và `tsufiles --version` ("Dựa trên Filee 2.4.0"), KHÔNG nhét vào
  chuỗi phiên bản. Thẻ cũ `v2.4.x-vn.N` không đổi tên, không xoá (2.4 điểm 1).
- Trình cập nhật chỉ nhận bản có số phiên bản **lớn hơn** bản đang chạy (đọc từ tên tệp). Mỗi Release mang HAI bộ tên cùng
  nội dung (`src/TsuFiles.Core/ReleaseNames.cs`): khuôn mới `tsufiles_<ver>_windows-x64-setup.exe`, `-portable.zip`, tệp gộp
  `SHA256SUMS.txt`; và bộ tên cũ `tsudev-files-<ver>-win-Setup.exe`, `-win-Portable.zip`, `-SHA256SUMS.txt` mà trình cập nhật
  2.4.x đã cài chỉ đọc (`tests/TsuFiles.App.Tests/LegacyUpdaterCompatTests.cs` chứng minh nó coi `v26.M.DDNN` là mới hơn).
  `release.yml` dừng nếu thiếu một trong sáu tệp.
  Ký `SHA256SUMS.txt` và `tsudev-files-<ver>-SHA256SUMS.txt` bằng **khoá chính** (2.4.x chỉ tin khoá chính) và kiểm đủ hai `.sig`
  trên bản nháp trước khi Publish - workflow không kiểm được `.sig` vì bước ký là việc tay. Thẻ `-beta.N`/`-rc.N` thành Pre-release
  (không thành Latest, updater không tự cài).
- `Version` trong `Directory.Build.props` chỉ cho bản tự dựng; bản phát hành lấy từ thẻ.
- **Số build** `ForkDefaults.BuildNumber` tăng 1 ở MỖI bản phát hành (1 = 2.4.0-vn.1, 2 = 2.4.1, 3 = bản đầu khuôn mới, ...): bắt buộc cập
  nhật so số này, không so chuỗi phiên bản ([CAP-NHAT-BAT-BUOC.md](CAP-NHAT-BAT-BUOC.md)).

## 3. Các bước phát hành (chưa có chứng thư Authenticode)

1. Cập nhật `Version`, `ForkDefaults.BuildNumber` (+1 so với bản trước), `CHANGELOG.md`; chạy đủ kiểm tra cục bộ:
   `dotnet test`, `python3 -I tools/check_i18n_vi.py`.
   Mục CHANGELOG của bản: khối `<!-- update ... -->` (trình cập nhật đọc; chỉ dòng `vi:`) rồi `### Chi tiết (tiếng Việt)`.
   Chỉ tiếng Việt (bộ quy ước ADR-0021, phiếu HD-0018): không còn `### English summary` / dòng `en:` - thay yêu cầu ghi chú
   tiếng Anh của phiếu `20261113-03` P1.2.
   Đường mạng (bộ quy ước ADR-0008, phiếu NB1R): `.standards/scripts/check-network-egress.sh` phải ĐẠT; trên máy Windows
   thử bản dựng ứng viên (a) **chế độ máy bay**: chuyển đổi tệp, mở Cài đặt, xem lịch sử, kéo tệp từ trình duyệt - đủ tính
   năng, chỉ kiểm cập nhật/tải engine báo không có mạng; (b) **đo proxy** (Fiddler/mitmproxy làm proxy hệ thống, mở app,
   kiểm cập nhật, cài một engine, chuyển vài tệp, kéo một liên kết từ trình duyệt): mọi yêu
   cầu chỉ tới máy chủ trong `network-egress.json` (`update_hosts`), kéo liên kết không sinh yêu cầu nào. Ghi kết quả vào
   ghi chú PR phát hành.
2. Mở PR vào `main`, chờ CI + workflow "Bảo mật" xanh, merge.
3. Gắn nhãn và đẩy: `git tag -m "TsuFiles 26.12.1001" v26.12.1001 && git push origin v26.12.1001` (khuôn `vYY.M.DDNN` của `packaging/package.json`,
   `NN` đếm trong ngày từ `01`; mục CHANGELOG phải là `## 26.12.1001` - release.yml lấy ghi chú theo đúng tên thẻ và từ chối
   thẻ lệch khuôn).
   Workflow `release.yml` build, test, đóng gói Windows (Linux tạm dừng, [ADR-0008](../adr/0008-tam-dung-linux.md);
   macOS tạm dừng, [ADR-0005](../adr/0005-tam-dung-phat-hanh-macos.md)) và tạo **bản nháp** (draft) kèm các tệp
   `*SHA256SUMS*.txt`. Bản Windows chưa ký Authenticode (SmartScreen sẽ cảnh báo lần đầu).
4. Trên WSL, ký các tệp checksum và tải chữ ký lên bản nháp:

   ```bash
   V=26.12.1001; D=$(mktemp -d)
   gh release download "v$V" -R tsumind-org/tsufiles -p '*SHA256SUMS*.txt' -D "$D"
   tools/sign-checksums-vn.sh "$D"/*SHA256SUMS*.txt
   gh release upload "v$V" -R tsumind-org/tsufiles "$D"/*.sig
   ```

   Script từ chối nếu khóa không khớp khóa nào trong `TsuFilesUpdatePublicKey`, nằm trong git working tree hoặc có quyền đọc rộng.
5. Kiểm tra bản nháp: mỗi `*SHA256SUMS*.txt` đều có `.sig`; mỗi gói có chứng thực nguồn gốc build (từ 2.4.1,
   bước "Attest build provenance" của `release.yml`):
   `gh release download "v$V" -R tsumind-org/tsufiles -p '*linux-x64.tar.gz' -D "$D" &&
   gh attestation verify "$D"/*linux-x64.tar.gz -R tsumind-org/tsufiles`. Có thêm SBOM
   `tsudev-files-<ver>-sbom.cdx.json` (CycloneDX 1.7, từ 2.4.1) được chứng thực cho mọi gói:
   `gh attestation verify "$D"/*linux-x64.tar.gz -R tsumind-org/tsufiles --predicate-type https://cyclonedx.org/bom`.
   Từ bản sau 2.4.1-vn.1, bản nháp có thêm hai bundle chứng thực `tsudev-files-<ver>-provenance.intoto.jsonl` và
   `tsudev-files-<ver>-sbom.intoto.jsonl` (bước "Attach attestation bundles"; OpenSSF Scorecard Signed-Releases cần
   chúng) - kiểm ngoại tuyến được: `gh attestation verify <gói> -R tsumind-org/tsufiles --bundle <bundle>`. Không ký
   ECDSA hai tệp này (đã ký Sigstore) và không đổi tên: tên tệp cố ý không trùng hậu tố trình cập nhật tìm.
   Rồi xuất bản:
   `gh release edit "v$V" -R tsumind-org/tsufiles --draft=false --latest`.
6. Bản cài cũ sẽ nhận cập nhật: tải SHA256SUMS -> kiểm chữ ký ECDSA -> kiểm số phiên bản mới hơn -> tải bộ cài ->
   kiểm SHA-256 -> cài. Sai bất kỳ bước nào thì từ chối và mở trang phát hành.
7. **Sau khi** bản phát hành đã công khai và tải được: nâng mục `tsufiles` của bản kê chung `versions.json` qua
   `POST /api/pipeline/versions/tsufiles/<kênh>` của tsumind.com (`github` ngay; `scoop`/`winget` chỉ khi kênh đó đã có bản -
   [CAP-NHAT-BAT-BUOC.md](CAP-NHAT-BAT-BUOC.md) mục 4). Làm NGAY sau Publish: từ lúc Release mới công khai tới lúc bản kê nâng,
   người đang bị modal khoá bấm "Cập nhật ngay" bị từ chối (gói khác `latest` của bản kê có chữ ký - `APP_INTEGRITY.md` 2.7 ca (f),
   Phase REL1 R2c); app đọc lại bản kê trước mỗi lần cập nhật nên bấm lại sau khi nâng là được. `version_raise` tự động (R5) bịt khoảng này. Cùng lúc sửa `website/public/phien-ban.json` cho bản 2.4.1 đã cài
   (`phienBan`, `moiNhat` = số build vừa phát hành; `toiThieu` giữ 1 khi Linux/macOS còn tạm dừng), PR, gộp - job "Deploy production" của `website.yml` (tầng 0) tự
   deploy. Ngay lúc bấm Publish, `website-sau-phat-hanh.yml` đã kích `website.yml` trên `main` để `/download/`, trang chủ, `/changelog/`
   build lại với bản mới (hai trang đầu đọc GitHub Releases lúc build; `/changelog/` chỉ hiện từ bản ghi trong `phien-ban.json`, nên đổi khi tệp đó được nâng); kiểm `https://files.tsumind.com/download/` hiện đúng số bản.
   Dự phòng khi CI hỏng: `tools/deploy-website.sh` (`website/README.md`). Chi tiết: [CAP-NHAT-BAT-BUOC.md](CAP-NHAT-BAT-BUOC.md).
8. **Manifest winget** (Phase CN2d, mã `tsumind.TsuFiles`): sinh từ `packaging/package.json` - bộ cài Setup.exe, `Scope: user`,
   im lặng `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART`, không ép `/CURRENTUSER`/`/ALLUSERS` (máy cài theo máy giữ phạm vi: Setup tự
   nâng quyền nên `winget upgrade` vẫn hiện UAC; từ chối ⇒ mã 2 = `cancelledByUser`). `DisplayVersion` = nguyên thẻ bỏ `v`
   (`26.12.1001`), đúng giá trị Setup ghi vào mục gỡ cài đặt:

   ```bash
   python3 -I tools/winget-manifest.py --tag "v$V" --sums "$D/SHA256SUMS.txt" --ra "$D/winget"
   ```

   Kiểm trên Windows: `winget validate --manifest <thư mục vừa in>`. Nộp vào `microsoft/winget-pkgs` (lần đầu ở mã mới, rồi
   `komac update`) chỉ sau khi chủ dự án chốt đổi mã trên PR #477194 (phiếu DP-0006 G8) và có `WINGET_TOKEN`; thử cài bằng
   `winget install --manifest` trên Windows Sandbox trước khi nộp (`PACKAGING.md` 2.3 điểm 4).

## 4. Khi có chứng thư Authenticode

- Điền `TsuFilesExpectedPublisher` / `TsuFilesExpectedIssuer` (của **chính** chứng thư đó) trong `Directory.Build.props`.
- Đặt biến repo `TSUFILES_UNSIGNED_WINDOWS=false` và dùng `build/sign-release.ps1` (đã bỏ bước chép lên gương R2
  của upstream; `-NoMirror` không còn tác dụng).
- Lựa chọn 0 đồng cho dự án mã nguồn mở: SignPath Foundation (cần duyệt hồ sơ).

## Dựng lại từng byte (C1 `build_repeatable`)

- Dựng bằng `-p:ContinuousIntegrationBuild=true` (CI tự bật qua `GITHUB_ACTIONS`; dựng cục bộ phải truyền cờ này).
- Hai lần dựng cùng commit, **cùng thư mục, cùng bộ công cụ** (`global.json`, `RestoreLockedMode`) cho 294/294 tệp giống từng byte (đo 17/12/2026,
  publish win-x64 R2R).
- CI tự kiểm (`.github/workflows/dung-lap-lai.yml`, hằng tháng và khi đổi script dựng): hai runner riêng chạy `build-installer.ps1` trên cùng commit rồi so băm từng tệp của app,
  chương trình Setup và `setup.exe` hoàn chỉnh. Đo 26/12/2026: 336/336 tệp giống. Trước đó `FileeExplorerMenu.msix` lệch 8 byte giờ đóng gói, kéo theo `setup.exe`;
  `make-explorer-package.cs` nay ghi giờ cố định 01/01/1980. Tệp zip portable không so: zip ghi giờ sửa của từng tệp.
- Khác thư mục thì `TsuFiles.dll` của app lệch 53 byte (đường dẫn PDB tuyệt đối do bước biên dịch XAML của Avalonia ghi lại sau Roslyn) và `TsuFiles.pdb`
  lệch. `PathMap` và `DebugType=embedded` đều không tới được bước đó. Người dựng lại để so sánh phải dùng cùng đường dẫn thư mục với bản đối chiếu (bản CI dựng ở `$GITHUB_WORKSPACE`).
