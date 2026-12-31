# ADR-0063: Một bộ tên GitHub Environment, tách bước dựng khỏi bước ký

- **Trạng thái**: CHẤP NHẬN - chủ dự án giao agent chọn phương án ngày 25/12/2026 (phiếu `HD-0278`), bộ quy ước `v13.178.0`
- **Ngày**: 28/12/2026
- **Liên quan**: [ADR-0003](0003-pham-vi-token-theo-tai-khoan-nhom-quyen.md), [ADR-0022](0022-quyen-agent-toan-phan-co-rao-chan.md) mục 2.2, `NAMING_CONVENTION.md` mục 20.1, `APP_INTEGRITY.md`

## 1. Bối cảnh

Mỗi repo đặt một tên khác nhau cho nơi giữ khoá ký, nên chủ dự án thấy tên khác nhau mỗi lần duyệt. Có repo khai Environment ký ngay ở job dựng: mã của gói phụ thuộc chạy
cùng máy với khoá, và job dựng hỏng thì phải duyệt lại.

## 2. Quyết định

### 2.1. Bộ tên

| Tên | Mục đích | Người duyệt | Ref được phép |
| --- | --- | --- | --- |
| `release` | mọi việc ký và phát hành | luôn có, chỉ chủ dự án | thẻ `v*`; `main` khi repo ký theo lượt chạy trên `main` |
| `release-<mục đích>` | chỉ khi buộc phải tách khoá (mục 2.2 điểm 3) | như `release` | như `release` |
| `production` | triển khai website, máy chủ; không giữ khoá ký | không; có khi repo giữ dữ liệu cá nhân production (ADR-0003) | `main` |
| `versions` | nâng bản kê phiên bản | không | `main` |
| `staging`, `preview` | môi trường thử | không | tuỳ repo |

Ngoại lệ giữ nguyên tên: `github-pages` và Environment do nền tảng tự tạo, `bot` ở hai kho gói cộng đồng, `apple` (khuôn `APPLE_CICD.md`), `packages` (kho gói ở `linux-packages`, job `packaging` của repo
sản phẩm theo `PACKAGING.md`) tới khi có quyết định riêng.

### 2.2. Dựng và ký ở hai job

1. Job dựng `MUST NOT` khai Environment giữ khoá ký; nó xuất gói chưa ký.
2. Một job ký khai `environment: release`, chạy sau mọi job dựng, chỉ tải gói và chạy công cụ ký đã ghim, không cài phụ thuộc của dự án. Mỗi secret chỉ đưa vào bước cần nó.
3. Chỉ dùng `release-<mục đích>` khi công cụ không ký tách rời được; lý do ghi trong ADR của repo.

### 2.3. Thứ tự đổi ở một repo đang phát hành

Chỉ đổi khi không có lượt phát hành đang chạy hay bản nháp chờ công bố.

1. Agent chạy `cau-hinh-phat-hanh.py --kiem`; chưa có `release` thì `--ghi`.
2. Khoá được nạp vào `release` từ bản gốc theo `SECURITY_BASELINE.md` mục 12.15. `MUST NOT` thay khoá.
3. Agent mở PR sửa workflow, có rà độc lập.
4. Phát hành một bản thật, kiểm chữ ký và chứng thư khớp bản trước.
5. Sau bước 4 mới xoá Environment cũ, và chủ dự án là người xoá. Xoá trước là mất đường lùi.

`lotus-share` làm trước để làm mẫu cho `tsucwico`.

## 3. Hệ quả

- `check-standards.sh` in LƯU Ý khi workflow dùng tên ngoài bộ. Chuyển thành TRƯỢT ở bản sau, khi mọi repo đã đổi.
- `cau-hinh-phat-hanh.py` và `duyet-moi-truong.py` vẫn nhận tên cũ (`ky-*`, tên chứa `sign`, `updater`), nếu không nơi ký cũ mất lớp chặn trong lúc chuyển.
- Repo mới dùng bộ tên này ngay.
- Cổng chỉ kiểm TÊN, đọc bằng biểu thức chính quy. Nó không phát hiện khoá ký còn nằm ở `production`, job dựng khai Environment ký, hay tên viết ở dạng YAML ít gặp. Đạt cổng không
  thay cho rà workflow. Phải thay bộ đọc trước khi chuyển thành TRƯỢT.
- Repo ký theo lượt chạy trên `main` phải thêm nhánh `main` vào `release`: `cau-hinh-phat-hanh.py --ghi` chỉ thêm thẻ `v*`.
