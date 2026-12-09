# Tuyên bố liên tục khoá ký - TsuFiles

Chuẩn: bộ quy ước `DISTRIBUTION_TRUST.md` mục 2.1, mẫu `.standards/templates/lien-tuc-khoa/`; phiếu
`logs/handover/20261204_DP-0005.tsufiles_lien-tuc-khoa-ky.md`; Phase REL1 nhóm R3 (`docs/PLAN.md`).

`tsufiles.json` khẳng định: đổi tên TsuDEV ⇒ TsuMIND (repo `tsudev-org/tsudev-files` ⇒ `tsumind-org/tsufiles`) KHÔNG đổi
khoá ký cập nhật. Kiểm kê khoá ký tự quản của TsuFiles:

| id | Thuật toán | Vai trò | Có trong bản đã phát hành |
| --- | --- | --- | --- |
| `tsufiles-updater` | ECDSA P-256 / SHA-256 | khoá chính ký `SHA256SUMS*` | 2.4.0-vn.1, 2.4.1-vn.1 |
| `tsufiles-updater-du-phong` | ECDSA P-256 / SHA-256 | khoá dự phòng ngoại tuyến (UQ3) | chưa (vào app từ bản đầu khuôn `26.M.DDNN`) |

Không có khoá nào khác: chưa có chứng thư Authenticode (`TsuFilesExpectedPublisher` trống), Scoop/winget không ký, bản kê
phiên bản chung do `tsumind-org/tsumind` ký (không phải khoá của sản phẩm này). `public_key` là đúng chuỗi base64
SubjectPublicKeyInfo ghim trong `TsuFilesUpdatePublicKey` (`Directory.Build.props`); vân tay = SHA-256 của SPKI DER.

## Kiểm

```sh
python3 -I .standards/scripts/kiem-lien-tuc-khoa.py --nhap docs/key-continuity/tsufiles.json   # thoát 3 = khuôn đạt, chờ ký
python3 -I .standards/scripts/kiem-lien-tuc-khoa.py docs/key-continuity/tsufiles.json          # thoát 0 = đủ chữ ký
```

Cổng nhận `alg: "ecdsa-p256"` từ bản bộ quy ước có phiếu XD-0045 (trước đó chỉ minisign/ed25519/openpgp).

## Ký (việc của chủ dự án - agent không chạm khoá riêng)

Sau khi tệp đã gộp và SHA-256 đã chốt (phiếu DP-0005 mục Kết quả), KHÔNG sửa `tsufiles.json` nữa. Ký trên máy giữ khoá,
cùng công cụ ký `SHA256SUMS` (định dạng chữ ký giống hệt trình cập nhật kiểm):

```sh
set -eu
d=$(mktemp -d) && cp docs/key-continuity/tsufiles.json "$d/"
tools/sign-checksums-vn.sh ~/.config/tsudev-files/keys/update-key.enc.pem "$d/tsufiles.json"
mv "$d/tsufiles.json.sig" docs/key-continuity/tsufiles.json.tsufiles-updater.sig
tools/sign-checksums-vn.sh ~/.config/tsudev-files/keys/update-key-du-phong.enc.pem "$d/tsufiles.json"
mv "$d/tsufiles.json.sig" docs/key-continuity/tsufiles.json.tsufiles-updater-du-phong.sig
rm -r "$d"
sha256sum docs/key-continuity/tsufiles.json   # phải trùng SHA-256 đã chốt
```

(Đường dẫn khoá dự phòng theo nơi chủ dự án cất; script tự đối chiếu khoá với `TsuFilesUpdatePublicKey` và tự kiểm lại chữ ký.)
Rồi chạy lệnh kiểm không `--nhap` (thoát 0) ⇒ agent mở PR thêm hai tệp `.sig` và gửi phiếu `WEB` tới `tsumind-org/tsumind` để
công bố tại `https://tsumind.com/.well-known/tsumind/key-continuity/tsufiles.json`.

## Người dùng kiểm

Khoá công khai lấy từ bản đã cài (hoặc `Directory.Build.props` ở thẻ `v2.4.1-vn.1`). Chữ ký là base64 của `r||s` 64 byte;
`openssl` cần dạng DER - dùng cổng ở trên (thuần Python, không cần gói ngoài) là cách gọn nhất.
