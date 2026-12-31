# ADR-0064: Máy chạy CI dự phòng cho repo Private, và quyền tự khắc phục khi vướng giới hạn

- **Trạng thái**: CHẤP NHẬN - chủ dự án uỷ quyền ngày 28/12/2026, bộ quy ước `v13.179.0`
- **Ngày**: 28/12/2026
- **Liên quan**: [ADR-0034](0034-chay-agent-tren-cloud-va-sao-luu-may-agent.md), [ADR-0063](0063-ten-environment-va-tach-buoc-ky.md), `AGENT_PROTOCOL.md` mục 6.10

## 1. Bối cảnh

Org gói Free chỉ có số phút GitHub Actions giới hạn cho repo Private. Khi hết phút hoặc thanh toán lỗi, job trên máy GitHub không khởi chạy và repo đứng lại. Đo ở `xanuicam/ubnd`
ngày 18/12/2026: job tự host vẫn được xếp hàng trong lúc job trên máy GitHub bị từ chối.

## 2. Quyết định

### 2.1. Một máy chạy CI chung, một job một lúc

`scripts/runner-ci/` dựng tài khoản hệ thống `tsu-ci` và bộ điều phối. Mỗi job dùng một cấu hình JIT một lần và một bản runner chép mới, xoá sau khi xong. Token GitHub ở phía chủ máy,
job không thấy. Repo đã có máy riêng (`ubnd-ci`) giữ nguyên máy đó.

### 2.2. Rào chắn (`MUST`)

- Tài khoản riêng, không sudo, không nhóm phụ; không đọc được `/home`, ổ Windows, cầu nối WSL, socket của chủ máy.
- Tường lửa chặn job nối tới dịch vụ của máy và mạng riêng.
- Bộ cài tự đo rào bằng chính tài khoản đó; đo không đạt thì tắt.
- Chỉ repo Private không cho fork; bộ điều phối kiểm trước mỗi lần giao.
- Tường lửa, chế độ mạng WSL (`nat`) và tiến trình sót được kiểm lại trước MỖI job; bộ cài đo thêm polkit từ ngoài rào.

### 2.3. Không bao giờ chạy trên máy

Job dùng Environment ký (`release`, `release-*`, `packages`), lượt chạy theo thẻ phiên bản và theo sự kiện `release`, PR từ fork, PR của Dependabot. Cổng `check-ten-moi-truong.py`
báo job ký không ghi thẳng tên máy GitHub. Phép lọc trong bộ điều phối KHÔNG phải rào chắn: GitHub giao cho máy bất kỳ job nào khớp nhãn,
nên nơi chạy do workflow quyết và máy phải chịu được mọi job bằng sandbox.

### 2.4. Cách một repo dùng

Sửa `runs-on` của job kiểm thử thành dòng dưới, rồi đặt biến repo `CI_RUNNER=tsu-ci`. Xoá biến là về máy GitHub ngay.

```yaml
runs-on: ${{ (vars.CI_RUNNER != '' && github.event.pull_request.head.repo.fork != true && github.actor != 'dependabot[bot]' && github.event_name != 'release' && !startsWith(github.ref, 'refs/tags/')) && vars.CI_RUNNER || 'ubuntu-24.04' }}
```

### 2.5. Quyền tự khắc phục khi vướng giới hạn

Khi hết phút, chạm hạn mức hay lỗi do giới hạn của bất kỳ nền tảng nào, agent `MAY` tự chọn và làm phương án khắc phục (máy tự host, bộ đệm, gộp hay tách job, đổi lịch,
dịch vụ miễn phí khác) và `MUST` ghi một dòng lý do. Quyền này KHÔNG cho phép: trả tiền hay đổi gói; chuyển repo thành công khai; tắt hay nới cổng kiểm, test, quét bảo mật; gộp khi
CI chưa xanh; `--admin`; đưa khoá ký ra khỏi nơi đang giữ; đặt giới hạn chi tiêu khác 0. Cần một trong các việc đó thì hỏi chủ dự án.

## 3. Hệ quả và giới hạn

- Máy tắt hoặc phiên WSL tắt thì job xếp hàng chờ. Chờ lâu thì xoá biến `CI_RUNNER`.
- Không có Docker và không có `sudo`: job dùng service container hay `sudo apt-get` phải sửa, hoặc chạy trên máy GitHub. Gói hệ thống cần thêm thì khai trong `cai-dat.sh`.
- Mã trong job đọc được cấu hình JIT của chính nó; cấu hình chỉ nhận một job.
- Socket UNIX kiểu abstract đi theo không gian mạng, tường lửa và quyền tệp không chặn được.
- GitHub có thể thu phí máy tự host về sau (đã công bố rồi hoãn); khi đó xét lại.
- Repo dùng máy tự host không gắn cloud (ADR-0034).
