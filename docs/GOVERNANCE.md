# Quản trị dự án TsuFiles

Tài liệu này nói ai quyết định, ai làm gì, dự án sẽ làm và không làm gì trong năm tới. Cách gửi mã: [CONTRIBUTING.md](../CONTRIBUTING.md).
Báo lỗ hổng: [SECURITY.md](../SECURITY.md).

## 1. Mô hình quyết định

TsuFiles do TsuMIND xây dựng, sở hữu và quản lý, theo mô hình **một chủ dự án quyết định**.

- Chủ dự án chốt hướng sản phẩm, giấy phép, giao diện và việc phát hành.
- Quyết định kỹ thuật quan trọng ghi thành ADR trong [`docs/adr/`](adr/) (bối cảnh, phương án, lý do). Muốn đổi một quyết định thì mở
  issue hoặc PR dẫn chiếu ADR đó.
- Ai cũng có thể đề xuất qua [Issues](https://github.com/tsumind-org/tsufiles/issues) hoặc
  [Discussions](https://github.com/tsumind-org/tsufiles/discussions). Khi ý kiến khác nhau, chủ dự án quyết định và ghi lý do ở chỗ thảo luận.

## 2. Vai trò và trách nhiệm

| Vai trò | Ai | Trách nhiệm |
| --- | --- | --- |
| Chủ dự án | TsuMIND (`@tsumind-tsudev`) | Hướng sản phẩm; giữ khoá ký cập nhật; ký và xuất bản bản phát hành; xử lý báo cáo lỗ hổng |
| Người bảo trì | Nhóm `@tsumind-org/maintainers` | Duyệt PR chạm vùng nhạy cảm ([`.github/CODEOWNERS`](../.github/CODEOWNERS)); phân loại issue; gộp Dependabot |
| Người đóng góp | Bất kỳ ai gửi PR hoặc issue | Theo CONTRIBUTING.md và [Quy tắc ứng xử](../CODE_OF_CONDUCT.md) |

Mọi thay đổi vào `main` qua pull request; ruleset `main-protection` đòi CI xanh và một lượt duyệt, không ai được bỏ qua.
Nhóm bảo trì hiện cũng do chủ dự án phụ trách, nên lượt duyệt này chưa phải là rà soát của một người độc lập.

## 3. Tính liên tục

Dự án hiện phụ thuộc **một người**: chủ dự án. Đây là rủi ro đã biết, ghi thẳng để người dùng tự cân nhắc.

- Mã, lịch sử, tài liệu phát hành và script dựng đều công khai theo giấy phép MIT, nên người khác dựng lại hoặc tách nhánh được.
- Cập nhật tin một khoá ký chính và một khoá dự phòng; quy trình khi mất khoá ở [PHAT-HANH.md](vi/PHAT-HANH.md).
- **Chưa có** người thứ hai giữ quyền tổ chức GitHub, tên miền và khoá ký.

## 4. Lộ trình 12 tháng

Sẽ làm (chi tiết từng việc: [PLAN.md](PLAN.md)):

- Tăng độ giống bản gốc khi chuyển Word, Excel và PDF, nhất là văn bản hành chính tiếng Việt.
- Giữ bản Windows x64 ổn định, vá bảo mật và cập nhật phụ thuộc đều đặn.
- Ký mã Windows qua SignPath Foundation khi đủ điều kiện; phân phối qua winget cùng với Scoop.

Không làm:

- Tài khoản, đồng bộ đám mây, telemetry hay quảng cáo: mọi tệp được xử lý trên máy người dùng.
- Giao diện ngôn ngữ khác tiếng Việt.
- Bản Windows ARM64 riêng ([ADR-0010](adr/0010-chi-mot-target-windows-x64.md)).
- Linux và macOS đang tạm dừng, chưa có ngày làm lại ([ADR-0005](adr/0005-tam-dung-phat-hanh-macos.md), [ADR-0008](adr/0008-tam-dung-linux.md)).
