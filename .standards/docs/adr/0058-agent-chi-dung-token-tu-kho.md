# ADR-0058: Agent chỉ dùng token lấy từ kho Bitwarden, ngoại lệ là danh sách đóng

- **Trạng thái**: CHẤP NHẬN, áp dụng theo bước - phiên điều phối chọn phương án theo uỷ quyền làm liền mạch của chủ dự án (phiếu `HD-0286`), bộ quy ước `v13.163.0`.
  Mục 5: chủ dự án quyết ngày 26/12/2026 (`v13.165.0`)
- **Ngày**: 26/12/2026
- **Thay một phần bởi**: [ADR-0060](0060-kho-khoa-ma-hoa-tren-onedrive.md) (27/12/2026): thêm kho mã hoá trên OneDrive cho khoá ký và làm nguồn dự phòng của token (mục 2 điểm 1, 5; mục 3 dòng 2)
- **Thay**: [ADR-0007](0007-kho-bi-mat-cli-may-agent.md) mục 3 điểm 8, câu "Tệp `.env` cũ giữ nguyên tới lần xoay kế tiếp". Phần còn lại của ADR-0007 giữ nguyên
- **Liên quan**: ADR-0003 (tầng token), ADR-0031 (token gốc), ADR-0052 (ba máy), ADR-0053 (lọc IP), `SECURITY_BASELINE.md` mục 12.6, 12.7

## 1. Bối cảnh

Kho đã là nguồn gốc của token, nhưng phần lớn script vẫn đọc thẳng tệp trên máy. Hệ quả đo được: token đã xoay mà bản trong kho còn cũ, không ai biết vì không ai dùng bản trong kho.
Mỗi tệp còn là một chỗ lộ, không thu hồi tập trung được và không có nhật ký.

## 2. Quyết định

1. Agent và script chạy trên máy `MUST` lấy token, khoá API bằng `tsu-kv chay <bó> -- <lệnh>`. `MUST NOT` đọc thẳng `~/.config/tsumind/*.env` hay tệp tương tự, trừ mục 3.
2. Công cụ chỉ đọc được tệp: `tsu-kv chay <bó> --tep <BIEN> -- <lệnh>`. Tệp nằm trên tmpfs (không ghi lên đĩa, vẫn có thể vào swap), quyền 600, tự xoá khi lệnh xong. `tsu-kv nap` chỉ còn dùng khi chuyển đổi.
3. Mỗi bó `MUST` đủ biến để tự kiểm được token (vd. token Cloudflare đi kèm `CLOUDFLARE_ACCOUNT_ID`) và có ghi chú `han=YYYY-MM-DD` khớp hạn thật, hoặc `han=khong`.
4. Token mới hay vừa xoay: cập nhật kho **trước**, `tsu-kv xac-minh <bó>` báo `sống`, chuyển nơi dùng, rồi mới thu hồi token cũ. Nền tảng chưa có API kiểm thì chạy một
   lệnh chỉ đọc bằng token mới. Kết quả `không rõ` (mạng, lọc IP) không phải căn cứ để xoay hay thu hồi.
5. Kho không truy cập được thì **dừng và báo**, không tự lùi về tệp cũ. Khôi phục sự cố có chủ dự án tham gia là trường hợp riêng.
6. Phiên điều phối chạy `tsu-kv --tai-khoan may-dieu-phoi xac-minh` mỗi tuần và sau mỗi lần xoay; bó chết hoặc lệch thì sửa trong ngày.

## 3. Ngoại lệ (danh sách đóng, thêm dòng phải sửa ADR này)

| # | Ngoại lệ | Vì sao không lấy từ kho |
| --- | --- | --- |
| 1 | Access token của machine account (`bws-*.env`) | Là chìa mở kho |
| 2 | Khoá ký phát hành và mật khẩu của nó (updater, keystore, ký mã, GPG kho gói) | ADR-0007 mục 3 điểm 5 cấm đưa lên kho mà agent đọc được |
| 3 | Khoá riêng của bản sao lưu, khoá ký cấu hình của app, passphrase của chúng | Như dòng 2; bản khôi phục theo mục 5 |
| 4 | Secret của CI, Worker, Render, Vercel | Ở kho của nền tảng, ưu tiên OIDC; máy agent không đọc lại |
| 5 | Phiên do công cụ tự quản (`gh`, Supabase CLI) | Công cụ tự giữ; `gh` chỉ dùng qua `GH_TOKEN=$(gh auth token --user ...)` |
| 6 | Dự án của khách | Kho riêng của khách (ADR-0007 mục 3 điểm 9) |

## 4. Thi hành và chuyển đổi

1. **Cổng 5v** (`scripts/check-doc-tep-bi-mat.py`): script trong repo đọc thẳng tệp token là lỗi. LƯU Ý tới hết 28/02/2027, TRƯỢT từ 01/03/2027. Miễn trừ ở
   `.standards-tep-bi-mat-bo-qua`: tối đa 90 ngày và có lý do; dòng chỉ nhắc tới tệp thì ghi `TEP-TOKEN-NGOAI-LE: <lý do>` ngay trên dòng; riêng ngoại lệ 2, 3 ghi `khoa-ky:` và `khong-han`.
2. **Từng repo**: sửa bó trong kho nếu lệch, đổi script, chạy thử lệnh chỉ đọc qua kho, chạy thật một lần, rồi mới xoá tệp cũ.
3. Chỉ xoá tệp cũ khi `tsu-kv so-sanh` khớp **và** `tsu-kv xac-minh` báo sống. Kho lệch mà xoá tệp là mất token.
4. **Hook** chặn nạp tệp token: làm sau khi các repo đã chuyển, cảnh báo trước rồi mới chặn. Bật sớm sẽ làm hỏng đường triển khai đang chạy.
5. Mỗi máy một access token riêng: đã có ở ADR-0052 mục 2 điểm 2.

## 5. Kho của người là Bitwarden (chủ dự án 26/12/2026)

1. Kho mật khẩu chính của chủ dự án là **Bitwarden Password Manager** (kho cá nhân, tách khỏi Secrets Manager). Thay ADR-0007 mục 3 điểm 6; KeePassXC thôi là kho chính.
2. **Mật khẩu chính Bitwarden và mã khôi phục 2FA** `MUST` có bản giấy ngoài Bitwarden: để trong chính kho đó thì mất kho là không lấy lại được.
3. **Khoá giải mã bản sao lưu** (`sao-luu-ngoai-may.key`) cất ở kho cá nhân, thêm một bản giấy. Tệp `.age` cất ở **nơi khác** (máy khác của hệ), `MUST NOT` cùng để trong Bitwarden: ai mở được
   kho đó sẽ có toàn bộ khoá.
4. **Khoá ký, khoá sao lưu và passphrase của chúng** khôi phục từ tệp `.age`, không chép rời vào Bitwarden. Chúng và khoá giải mã vẫn `MUST NOT` lên Secrets Manager. Agent vẫn không dùng `bw`, không giữ mật khẩu chính, không mở kho cá nhân.

## 6. Hệ quả

- Tốt: kho lệch thì lệnh đầu tiên báo ngay; bớt chỗ lộ; thu hồi tại một nơi; có nhật ký.
- Giá: cần mạng khi chạy; phải sửa script ở nhiều repo; kho sự cố thì việc cần token phải chờ.
- **Không phải cô lập tuyệt đối**: agent chạy cùng người dùng hệ thống với tệp access token nên về kỹ thuật vẫn đọc được mọi bó token đó mở (ADR-0007 mục 4). Muốn cô lập thật phải có
  người dùng hệ thống riêng hoặc dịch vụ trung gian giữ token; xét sau khi mục 4 xong.

## 7. Phương án đã loại

- Cấm mọi tệp ngay: hỏng triển khai ở bó đang lệch, và mắc ở chìa mở kho, khoá ký.
- Thêm dịch vụ trung gian ngay: phải xây và vận hành thêm, trong khi script còn chưa đi qua kho.
