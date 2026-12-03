# Hồ sơ huy hiệu, chứng nhận, kênh phân phối - TsuFiles

> Chuẩn: bộ quy ước `docs/CERTIFICATION.md` mục 1.3 (hồ sơ là tệp trong repo). Kế hoạch + trạng thái: `docs/PLAN.md` mục
> "Kế hoạch huy hiệu". Tệp hồ sơ có trước chuẩn này giữ nguyên chỗ (README, liên kết công cụ trỏ tới) - bảng dưới là mục lục.

| Mã | Kênh | Hồ sơ | Ghi chú |
| --- | --- | --- | --- |
| C1 | OpenSSF Best Practices (id 16719) | [`../best-practices.md`](../best-practices.md), [`../best-practices.json`](../best-practices.json) | Điền lại: `~/projects/logs/tools/bestpractices/bp-wsl.cjs fill 16719 docs/best-practices.json` (chạy thử) rồi `--submit` |
| C2 | OpenSSF Scorecard | [`../../.github/workflows/scorecard.yml`](../../.github/workflows/scorecard.yml) | Cảnh báo được miễn: [`../THREAT_MODEL.md`](../THREAT_MODEL.md) mục 6.1 |
| C3 | Chứng thực bản phát hành | [`../vi/PHAT-HANH.md`](../vi/PHAT-HANH.md) | `release.yml`: provenance + SBOM CycloneDX |
| C5 | Scoop, winget | [`../ARCHITECTURE.md`](../ARCHITECTURE.md) (thứ tự nền tảng), repo `tsumind-org/scoop-bucket` | Scoop: gói `tsudev-files` ở `tsumind-org/scoop-bucket` (giữ tên cũ - hợp đồng bản đã cài) |
| C6 | Ký mã Windows | [`../CODE_SIGNING_POLICY.md`](../CODE_SIGNING_POLICY.md) | SignPath: đo lại đầu 01/2027 |
| C7 | Báo nhầm antivirus (WDSI, VirusTotal) | [`../store/antivirus.md`](../store/antivirus.md) | |
| C4 | Microsoft Store | chưa lập | Chỉ khi đăng ký miễn phí (chủ dự án 03/12/2026) |
| C9 | Search Console, Bing Webmaster | - | Xác minh mức tên miền `tsumind.com` cho cả hệ (phiên điều phối) |
| C10, C11 | Nhãn hiệu, quyền tác giả | - | Không áp dụng: có phí (nguyên tắc chi phí 0) |
