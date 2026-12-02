# PHIẾU - UT1: thứ tự nền tảng TUYỆT ĐỐI Website → Windows → Android; DỪNG ngay iOS/macOS/Linux

- **Mã phiếu**: 20261202-UT1 - **Từ**: phiên điều phối `tsudev-standards` - **Đến**: phiên của repo `tsufiles`
- **Trạng thái**: HOÀN THÀNH (02/12/2026, #193 gộp + website production; còn sync `v12.0.0` khi có thẻ) - **Mức**: CAO (chủ dự án yêu cầu trực tiếp 02/12/2026, áp NGAY) - **Chuẩn**: bộ quy ước `v12.0.0`,
  `docs/adr/0009-thu-tu-nen-tang-website-windows-android.md`, `LANGUAGE_SELECTION.md` v4.0.0 mục 5.3, `PRODUCT_POLICY.md` v5.0.0 mục 2

## 1. Yêu cầu chủ dự án (nguyên ý)

Mọi dự án `MUST` có website giới thiệu riêng (chuyên nghiệp, hiện đại, gọn gàng/tối giản, không trùng giao diện/tính năng với dự án khác).
Chỉ Windows ⇒ website + phần mềm Windows hoàn thiện (tệp cài `.exe` + lệnh cài qua terminal). Windows + Android ⇒ website + Windows TRƯỚC,
rồi Android. Có cả iOS/macOS/Linux ⇒ website + Windows → Android; **iOS/macOS/Linux tạm dừng, hỏi chủ dự án để ấn định thời gian**, rồi
ghi vào kế hoạch để nhắc. **Mọi dự án đang có định hướng/kế hoạch macOS/iOS phải dừng NGAY** (tiết kiệm thời gian, tốc độ build).
Riêng **Lotus Share** làm song song Linux.

## 2. Đo trên máy (02/12/2026, chỉ đọc)

| Mục | Kết quả |
| --- | --- |
| Workflow dựng macOS/iOS | không thấy |
| Workflow đóng gói Linux | không thấy |
| Workflow phát hành | `release.yml` |
| Thư mục nền tảng | không thấy |

## 3. Việc phải làm

- [ ] **NGAY**: gỡ hoặc tắt mọi job macOS/iOS (`runs-on: macos-*`, `xcodebuild`, `flutter build ios|ipa|macos`, notarize).
  Workflow là tệp nhạy cảm ⇒ PR riêng, chủ dự án duyệt. KHÔNG xoá Release/gói đã phát hành.
- [ ] Linux: tắt job đóng gói (`.deb`/`.rpm`/AppImage/Flatpak) (đo: không thấy); job test/lint chạy trên runner Linux mặc định GIỮ (không phải nền tảng).
- [ ] Bản kê phiên bản (nếu sản phẩm đã có bản ở nền tảng dừng): đặt `paused: true` cho nền tảng đó (`APP_INTEGRITY.md` 2.1.1) để người
  dùng hiện có không bị khoá. Lỗi bảo mật mức cao ở bản đã phát hành ⇒ báo chủ dự án, không tự dựng lại pipeline.
- [ ] Website: khối nền tảng ghi đúng "Có trên Windows" / "Android: sắp có" / "Linux, macOS, iOS: tạm dừng phát triển";
  tệp `.exe` + lệnh `winget install --id <id> -e` / `scoop install tsumind/<app>` có nút sao chép; bố cục tối giản, không trùng sản phẩm khác.
- [ ] `docs/ARCHITECTURE.md` mục "Nền tảng": Website → Windows → Android + ngày đạt cổng Windows (ADR-0009 2.3); nền tảng dừng ghi
  "chờ chủ dự án ấn định". `docs/PLAN.md`: Phase Windows trước Android; bỏ/hoãn Phase iOS/macOS/Linux.
- [ ] KHÔNG tự chọn ngày cho iOS/macOS/Linux. Khi Windows + Android đạt cổng (hoặc có lý do người dùng thật) ⇒ hỏi chủ dự án
  (`AskUserQuestion`), có ngày ⇒ thêm Phase `⏰ <ngày>` vào PLAN + dòng `Lịch nền tảng (ADR-0009): <nền tảng> từ DD/MM/YYYY` vào
  ARCHITECTURE + nhắn phiên điều phối để ghi ADR-0009 mục 4.
- [ ] Đồng bộ bộ quy ước `v12.0.0` (`./scripts/sync-standards.sh --ref v12.0.0`); cổng `check-standards.sh` 5g đạt.
- [ ] Điền mục Kết quả, nhắn phiên điều phối (`ListAgents` → `SendMessage`).

## Kết quả (phiên repo điền)

- 02/12/2026, phiên `agent-tsufiles`: chủ dự án xác nhận trực tiếp DỪNG Linux (thay quyết định MAC0 26/11). Repo
  [ADR-0008](../../docs/adr/0008-tam-dung-linux.md); PR nhánh `feat/ut1-dung-linux`.
- Đo lại: job đóng gói Linux nằm ở `portable.yml` (ma trận `rid: linux-x64/linux-arm64`, gọi từ `ci.yml` + `release.yml`) -
  cổng đo ban đầu bỏ sót; phiên điều phối đã sửa cổng 5g (tsumind-standards#190, 0fc6fc2).
- macOS/iOS: không có job (đã tắt từ MAC0, ADR-0005). Không có Android.
- Linux: `ci.yml`/`release.yml` thôi gọi `portable.yml` (chỉ còn `workflow_dispatch`); job test trên runner Linux
  (`metadata-linux`, `fuzz.yml`) giữ. `packaging/package.json` bỏ asset `linux-*` + kênh `apt`/`rpm`. Release 2.4.x giữ.
- Bản kê: `website/public/phien-ban.json` thêm `platforms.linux`/`platforms.macos` `{"phienBan":"2.4.1","moiNhat":2,"paused":true}`
  (schema 1 của bản đã cài bỏ qua khóa lạ - test `VersionGateTests`). Schema 1 chặn bằng `toiThieu`, không bằng `moiNhat`,
  nên `check-dist.mjs` kiểm `toiThieu` <= `moiNhat` của mọi nền tảng (quy tắc "nhỏ nhất" APP_INTEGRITY 2.1.1).
  Nâng `toiThieu` > 2 vẫn khóa bản Linux/macOS đã cài cho tới INT1 đợt 2 - ghi ở ADR-0008 mục 3.
- Website: "Có trên Windows"; thẻ Linux "Tạm dừng phát triển", FAQ Linux; trang Tải về ghi Linux/macOS tạm dừng. Lệnh
  `winget` chưa hiện vì winget chưa ở `channels` (👤 `WINGET_TOKEN`); Scoop có nút chép.
- ARCHITECTURE "Nền tảng": Website → Windows, ngày đạt cổng Windows chưa có; Linux/macOS "chờ chủ dự án ấn định".
  macOS: mốc "quý 1/2027" của ADR-0005 thay bởi ADR-0009 (chờ chủ dự án ấn định, phiên điều phối đã hỏi); ADR-0005 giữ
  làm lịch sử. Trang công khai (website, README, CHANGELOG) ghi "tạm dừng phát triển", không hứa ngày (PRODUCT_POLICY
  5.1 điểm 4).
- 02/12: chủ dự án gộp #193 (và #192); run 46923638202 "Deploy production" đạt; `files.tsumind.com/phien-ban.json` có
  `platforms.{linux,macos}.paused`. Chủ dự án chốt macOS cũng DỪNG, chưa có ngày (ADR-0009 mục 4) - #193 đã khớp.
- Còn: sync `v12.0.0` khi tsumind-standards#190 có thẻ (ghi ở STATE).
