# Tài sản thương hiệu TsuFiles

Một tệp vector, một script, mọi biểu tượng/logo/favicon sinh ra từ đó (`.standards/docs/BRAND_ASSETS.md` mục 7, 15.1).
**Không sửa tay tệp sinh ra** - lần chạy sau sẽ ghi đè.

| Tệp | Là gì |
| --- | --- |
| `tsufiles-mark.svg` | **Logo nguồn**: con cú cầm thư mục, nền trong suốt, không chữ. Viền tím đọc được trên cả nền Sáng và Tối nên không cần bản `-light`. SHA-256 ghi trong `tools/thuong-hieu/tao-tai-san.py` |
| `tsufiles-mark.png`, `tsufiles-mark-512.png` | Bản 1024 px (tài liệu, bài viết) và 512 px (README) |
| `source/tsufiles-1.webp`, `source/tsufiles-2.webp` | Ảnh bìa và ảnh giới thiệu chủ dự án gửi, chỉ lưu làm tham chiếu hình dáng - không phải logo |

Script còn sinh (cùng nguồn):

| Tệp | Dùng cho |
| --- | --- |
| `src/TsuFiles.App/Assets/Icons/tsufiles.png` (512) | Trang Giới thiệu, đầu cửa sổ chính, hộp thoại, logo động của Setup (`AppLogo`), icon gói Linux, icon macOS (`build/build-portable.ps1` dựng `.icns`), logo gói menu Explorer |
| `src/TsuFiles.App/Assets/Icons/tsufiles.ico` | Icon cửa sổ, thanh tác vụ, khay hệ thống; icon `.exe` của ứng dụng, Setup, CLI |
| `website/public/favicon.ico`, `favicon-{16,32,96}.png` | Favicon files.tsumind.com |
| `website/public/apple-touch-icon.png` | iOS (180, nền `#0A0A0A`) |
| `website/public/android-chrome-*.png` | PWA 192/512, bản `maskable` có nền và vùng an toàn |
| `website/public/brand/tsufiles-mark.svg` | Logo đầu trang website, chép nguyên từ logo nguồn |
| `website/public/og-image.png` | Ảnh chia sẻ 1200x630 (màu theo token chế độ Tối) |

`website/public/brand/tsumind-symbol-{32,64}.*` là **biểu tượng TsuMIND** chép nguyên từ
`.standards/assets/brand/tsumind/dist/symbol/` (bộ quy ước, BRAND_ASSETS mục 16.2), chỉ dùng ở chân trang cho liên kết
về trang chủ hệ sinh thái - script này không đụng tới nó.

## Đổi logo

```bash
sha256sum assets/brand/tsufiles-mark.svg                       # sửa SVG xong, chép vào SOURCE_SHA256 trong script
python3 -m venv /tmp/brand && /tmp/brand/bin/pip install -r tools/thuong-hieu/requirements.txt
/tmp/brand/bin/python -I tools/thuong-hieu/tao-tai-san.py      # sinh lại tất cả, cuối cùng tự kiểm (ĐẠT)
dotnet test tests/TsuFiles.App.Tests --filter "FullyQualifiedName~BrandAssetsTests"
```

Sinh lại huy hiệu "bản cũ" theo `src/TsuFiles.App/Assets/UpdateBadge/README.md`. Rồi xem bằng mắt: icon 16/24/32 px trên
nền sáng và tối, `og-image.png`, đầu trang website (`cd website && npm run dev`).

## Cổng kiểm

CI (`.github/workflows/security.yml`, job "Quy ước tsumind") chạy `.standards/scripts/check-logo-nen.py` (BRAND_ASSETS 15.1-15.2)
trên logo nguồn, icon trong app, logo website, icon PWA maskable (cổng đo vùng an toàn), kèm `--css website/src` (không bo
góc/cắt logo). Favicon, apple-touch, android-chrome không maskable cũng nằm trong lệnh nhưng cổng tự bỏ qua (icon hệ điều hành,
BRAND_ASSETS 15.1 điểm 1) - đủ lớp mật độ của chúng (mục 15.2 điểm 4) kiểm tay khi sinh lại. Không quét, có lý do:

- `assets/brand/source/*`: ảnh bìa có nền và chữ, chỉ để tham chiếu hình dáng, không dùng làm logo ở đâu cả.
- `src/TsuFiles.App/Assets/UpdateBadge/*`: biểu tượng đã ghép huy hiệu "bản cũ" bằng `ghep-huy-hieu.mjs` của bộ quy ước - huy
  hiệu cố ý nằm sát góc dưới phải (APP_INTEGRITY 2.6) nên cổng báo "chạm mép", và mỗi tệp là cỡ đích (48/128 px) chứ không phải
  nguồn. Nguồn của chúng là `tsufiles-mark.svg` (đã quét). Phiếu báo bộ quy ước: XD-0052.
- `website/public/anh/tac-gia/*`: ảnh đại diện người đóng góp (trang Bản quyền), không phải logo.
- `website/public/brand/tsumind-symbol-*`: biểu tượng chung TsuMIND chép từ `.standards/assets/brand/tsumind/dist/` (bộ quy ước tự kiểm).

## Cách script xử lý

- Dựng SVG ở 2048 px rồi **thu nhỏ** bằng LANCZOS trên alpha nhân sẵn (không viền tối quanh hình); không cỡ nào phải phóng to.
- **Cỡ nhỏ (<= 48 px)** bỏ lề và làm nét nhẹ, để 16 px vẫn nhận ra hình.
- `.ico` có đủ lớp 16/20/24/32/40/48/64/96/128/256 (Windows chọn đúng lớp ở mọi mức phóng 100-250 %).
