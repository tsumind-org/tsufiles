# Quy trình phát hành TsuFiles

## 1. Khóa ký cập nhật

- Thuật toán: ECDSA P-256 / SHA-256, chữ ký dạng r||s 64 byte, base64, đặt trong `<tệp>.sig` cạnh mỗi tệp
  `*SHA256SUMS*.txt` của bản phát hành.
- Khóa công khai: `TsuFilesUpdatePublicKey` trong `Directory.Build.props` (được nhúng vào ứng dụng lúc build).
- Khóa bí mật: `~/.config/tsudev-files/keys/update-key.pem` (quyền 600, **ngoài mọi git working tree**).
  - `MUST` sao lưu khóa này ra nơi chỉ chủ dự án truy cập (ví dụ: trình quản lý mật khẩu, USB mã hóa). Mất khóa thì mọi
    bản đã cài không tự cập nhật được nữa; người dùng phải tải tay bản mới mang khóa mới.
  - `MUST NOT` commit, gửi qua chat/email, hoặc đưa vào GitHub Secrets trừ khi chuyển sang ký trong CI có môi trường
    được bảo vệ (environment + người duyệt).
  - Nên mã hóa khóa bằng passphrase: `openssl pkey -in update-key.pem -aes256 -out update-key.enc.pem`
    (script ký sẽ hỏi passphrase).
- Khóa bị lộ: tạo khóa mới, cập nhật `TsuFilesUpdatePublicKey`, phát hành bản mới ký bằng **khóa cũ** lần cuối (để bản
  đã cài nhận được khóa mới), rồi hủy khóa cũ. Ghi sự cố vào `logs/STATE.md` mục "Sự cố bảo mật".

## 2. Số phiên bản

- Trình cập nhật chỉ nhận bản có số phiên bản **lớn hơn** bản đang chạy (đọc từ tên tệp `tsudev-files-<x.y.z>-...`).
- `Version` trong `Directory.Build.props`, nhãn git `v<x.y.z>`; mục `## <x.y.z>` trong `CHANGELOG.md` thành ghi chú
  phát hành.
- Khi gộp upstream lên phiên bản mới, lấy theo số của upstream; bản sửa riêng của fork giữa hai lần gộp tăng số vá
  (ví dụ 2.4.0 -> 2.4.1).
- **Số build** `ForkDefaults.BuildNumber` tăng 1 ở MỖI bản phát hành (1 = 2.4.0-vn.1, 2 = 2.4.1, ...): bắt buộc cập
  nhật so số này, không so chuỗi phiên bản ([CAP-NHAT-BAT-BUOC.md](CAP-NHAT-BAT-BUOC.md)).

## 3. Các bước phát hành (chưa có chứng thư Authenticode)

1. Cập nhật `Version`, `ForkDefaults.BuildNumber` (+1 so với bản trước), `CHANGELOG.md`; chạy đủ kiểm tra cục bộ:
   `dotnet test`, `python3 -I tools/check_i18n_vi.py`.
   Mục CHANGELOG của bản: khối `<!-- update ... -->` (trình cập nhật đọc), rồi `### English summary` (vài gạch đầu
   dòng tiếng Anh: thay đổi chính, gãy tương thích, cách kiểm SHA256SUMS/chứng thực) và `### Chi tiết (tiếng Việt)`.
   Ghi chú tiếng Anh là yêu cầu của kế hoạch uy tín công khai (phiếu `20261113-03`, P1.2).
2. Mở PR vào `main`, chờ CI + workflow "Bảo mật" xanh, merge.
3. Gắn nhãn và đẩy: `git tag v2.4.1-vn.1 && git push origin v2.4.1-vn.1` (khuôn `v<x.y.z>-vn.<n>` của
   `packaging/package.json`; mục CHANGELOG phải là `## 2.4.1-vn.1` - release.yml lấy ghi chú theo đúng tên thẻ).
   Workflow `release.yml` build, test, đóng gói Windows/Linux (macOS tạm dừng,
   [ADR-0005](../adr/0005-tam-dung-phat-hanh-macos.md)) và tạo **bản nháp** (draft) kèm các tệp
   `*SHA256SUMS*.txt`. Bản Windows chưa ký Authenticode (SmartScreen sẽ cảnh báo lần đầu).
4. Trên WSL, ký các tệp checksum và tải chữ ký lên bản nháp:

   ```bash
   V=2.4.1-vn.1; D=$(mktemp -d)
   gh release download "v$V" -R tsumind-org/tsufiles -p '*SHA256SUMS*.txt' -D "$D"
   tools/sign-checksums-vn.sh "$D"/*SHA256SUMS*.txt
   gh release upload "v$V" -R tsumind-org/tsufiles "$D"/*.sig
   ```

   Script từ chối nếu khóa không khớp `TsuFilesUpdatePublicKey`, nằm trong git working tree hoặc có quyền đọc rộng.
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
7. **Sau khi** bản phát hành đã công khai: sửa `website/public/phien-ban.json` (`phienBan`, `moiNhat` = số build vừa
   phát hành; `toiThieu` chỉ nâng khi chủ dự án duyệt), PR, gộp, rồi chủ dự án deploy website
   (phiên điều phối chạy `tools/deploy-website.sh` - `website/README.md`). Chi tiết: [CAP-NHAT-BAT-BUOC.md](CAP-NHAT-BAT-BUOC.md).

## 4. Khi có chứng thư Authenticode

- Điền `TsuFilesExpectedPublisher` / `TsuFilesExpectedIssuer` (của **chính** chứng thư đó) trong `Directory.Build.props`.
- Đặt biến repo `TSUFILES_UNSIGNED_WINDOWS=false` và dùng `build/sign-release.ps1` (đã bỏ bước chép lên gương R2
  của upstream; `-NoMirror` không còn tác dụng).
- Lựa chọn 0 đồng cho dự án mã nguồn mở: SignPath Foundation (cần duyệt hồ sơ).
