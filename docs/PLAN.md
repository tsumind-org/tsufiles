# PLAN.md - Kế hoạch theo Phase (TsuFiles)

> Nguồn sự thật của tiến độ (AGENT_PROTOCOL 4.2). Mỗi Phase: checklist + tiêu chí nghiệm thu; xong thì đánh `[x]` và ghi
> `logs/STATE.md`. Hàng đợi việc khác (TG1, phân phối, SignPath...) vẫn ở `logs/STATE.md`.

## Phase TM7a - Đổi tên TsuDEV → TsuMIND (làm ngay)

Phiếu: `logs/handover/20261130-TM7_doi-ten-tsudev-tsumind.md` (B0-B7, B9 phần cấu hình, B11, B12).

- [x] B11 URL `tsudev-org` → `tsumind-org` + bộ quy ước `v10.7.0` (PR #147)
- [x] B1 kiểm kê: trước 1108 dòng khớp `tsu ?dev` (phiếu mục 4), sau B11 1071; sau TM7a `check-naming` strict = 0
- [x] B2 `allowlist-legacy.txt` (lịch sử, tên bên thứ ba, hợp đồng updater, khoá; mục TẠM cho phần chờ)
- [x] B3 chữ hiển thị TsuDEV → TsuMIND (Company/Copyright/Publisher, CLI help, i18n, website, OG image, tài liệu)
- [x] B4 định danh: `TSUFILES_FUZZ_ITERATIONS`, `TSUFILES_UNSIGNED_WINDOWS`, `TSUFILES_SKIP_PROPS_CHECK` (đọc tên cũ tới
      TM11); khoá theme website `tsumind-theme` (đọc `tsudev-theme` khi khoá mới trống, có ca kiểm); `tools/doi-ten-tsufiles.py`
- [x] B5 chân trang website: biểu tượng TsuMIND (`.standards/assets/brand/tsumind/dist/symbol`); logo sản phẩm giữ
- [x] B6 không còn `/home/devtsuitstmy`
- [x] B7 CI: `check-naming.sh` (`NAMING_LEGACY=full NAMING_STRICT=1`) trong `security.yml` job "Quy ước tsumind"
- [x] B9 (phần cấu hình) tên miền gom một chỗ: `ForkDefaults.EcosystemDomain` (.NET), `website/src/lib/ten-mien.mjs`

Nghiệm thu: build/format/test xanh; `check-naming` strict thoát 0; `check-standards.sh` + `sync-standards.sh --check` đạt.

## Phase TM7c - Định danh app + chuyển dữ liệu (B8)

Làm ngay được (không phụ thuộc hạ tầng); tách Phase vì chạm trình cài 3 nền tảng và cần test di trú.

- [x] macOS: `CFBundleIdentifier` `com.tsudev.tsufiles` → `com.tsumind.tsufiles` (`installer/macos/Info.plist`,
      `ForkDefaults.BundleIdentifier`, `installer/macos/uninstall.sh` nhận cả hai, dịch vụ Finder); ghi chú cấp lại quyền
- [x] Linux: tệp `com.tsumind.tsufiles.desktop` (install.sh xoá tệp cũ `com.tsudev.tsufiles.desktop`, uninstall xoá cả
      hai) + test `LinuxInstallerTests` theo khuôn di trú `com.filee` → `com.tsudev`
- [x] GNOME: UUID tiện ích `tsufiles-donut@tsumind.com` (`git mv` thư mục; install tắt + gỡ UUID cũ; `tests/gnome`)
- [x] Lotus Share: mở bằng `com.tsumind.lotusshare`, lùi về `com.tsudev.lotusshare` khi chưa có (theo TM7 của repo lotus-share)
- [x] Windows: kiểm AppUserModelID/registry/mutex còn chuỗi `tsudev` không (đo 30/11: không thấy); giữ `TsuFiles`
- [x] Không đổi khoá ký/updater (`git diff` khoá công khai rỗng); xoá mục TẠM "B8" khỏi `allowlist-legacy.txt`

Nghiệm thu: test di trú Linux/macOS xanh; cài đè bản cũ không để lại lối tắt/tiện ích trùng; strict gate thoát 0.
Kết quả 30/11/2026 (nhánh `chore/tm7c-dinh-danh-app`): 4 test mới (`LinuxInstallerTests` nâng cấp 2.4.1 + giữ tệp lạ +
gỡ mọi tên, `MacOSIntegrationTests` LaunchAgent cũ, `LotusShareTests` mã gói cũ/mới/nhị phân); Platform 131 + Core 1302
xanh; format, `check-naming` strict, `doi-ten-tsufiles --kiem`, `check-standards` đạt; khoá ký/updater không đổi.
Windows: không có `tsudev` trong AppUserModelID/registry/mutex (`src/TsuFiles.Platform.Windows`, `src/TsuFiles.Setup`).

## Phase TM7b - Phần chờ (mở khoá bên ngoài)

| Mục | Điều kiện mở khoá | Việc khi mở khoá |
| --- | --- | --- |
| B9 bật `*.tsumind.com` | `curl -sI https://files.tsumind.com` và `https://tsumind.com` trả `200` (TM4 + TM6; đo 30/11/2026: chưa phân giải) | Đổi `ForkDefaults.EcosystemDomain` + `website/src/lib/ten-mien.mjs`; thêm route `files.tsumind.com` vào `website/wrangler.jsonc` (giữ route cũ tới TM11); sửa tệp tĩnh `website/public/{robots.txt,.well-known/security.txt}`, nhãn ảnh OG (`tools/thuong-hieu/tao-tai-san.py`), README, tài liệu; test `VersionGateTests`, `SponsorTests`, `QuietAppTests`, `ForkBrandingTests`; deploy website; xoá mục TẠM "B9" |
| Email `security@tsumind.com` | TM10 báo xong | `security.txt`, `security.astro`, `check-dist.mjs`, SECURITY.md |
| B10 updater + gói | B8 xong + kênh `*.tsumind.com` phục vụ | `phien-ban.json` trên tên mới; winget `tsumind.TsuFiles` (`packaging/package.json`), Scoop/Homebrew/APT-RPM theo phiếu repo gói; giữ tệp `tsudev-files-*` cho updater 2.4.0-vn.1; xoá mục TẠM "B10" |
| Bước 5 org trống `tsudev-org` | Mọi repo về 0 dòng `tsudev-org/` | Việc của phiên điều phối - repo này đã về 0 (trừ lịch sử + chứng thực bản cũ) |
| TM11 dọn song song | Phiếu TM11 | Bỏ đọc tên biến/khoá cũ (`TMNC-EXCEPTION`) |
