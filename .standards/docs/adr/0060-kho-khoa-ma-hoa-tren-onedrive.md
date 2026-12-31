# ADR-0060: Kho khoá ký, token và cấu hình đã mã hoá trên OneDrive, agent tự cất và tự dùng

- **Trạng thái**: CHẤP NHẬN - chủ dự án yêu cầu trong phiên điều phối ngày 27/12/2026, bộ quy ước `v13.174.0`
- **Ngày**: 27/12/2026
- **Thay**:
  - Quyết định cùng ngày ở phiếu `KN-0091` mục 1 ("agent không tạo, giữ hay dùng khoá ký phát hành").
  - **Rào chắn 2 của [ADR-0024](0024-toan-quyen-agent-giu-4-rao-chan.md) mục 2.1** ("agent không tạo, xoay, thay, đọc khoá riêng"), phần **tạo** và **đọc để dùng**. Phần **xoay, thay** khoá của
    sản phẩm đã phát hành giữ nguyên. ADR-0024 ghi rằng lời uỷ quyền trong chat không mở được rào này, nên việc mở nằm ở chính ADR này. **Chủ dự án xác nhận đích danh ngày 27/12/2026**, sau khi được nêu rõ rủi ro: "mở rào chắn số 2 của ADR-0024, cho agent tạo khoá ký mới và dùng khoá ký của repo qua kho mã hoá".
  - Phần "agent không chạm khoá riêng, không tạo khoá ký" ở [ADR-0022](0022-quyen-agent-toan-phan-co-rao-chan.md) (D-06) và [ADR-0002](0002-agent-tu-merge-pr-cua-may.md) điểm 4.
  - [ADR-0007](0007-kho-bi-mat-cli-may-agent.md) mục 3 điểm 5 dòng đầu, phần "không lên kho đám mây": nay được lên **kho này**, ở dạng mã hoá tại máy. Vẫn không lên Bitwarden Secrets Manager.
  - [ADR-0058](0058-agent-chi-dung-token-tu-kho.md) mục 2 điểm 1 và 5: thêm kho này làm nguồn thứ hai của token.
- **Liên quan**: ADR-0034 (sao lưu 3-2-1), ADR-0019 (xoay khoá), ADR-0022 (duyệt Environment), `SECURITY_BASELINE.md` mục 12.15

## 1. Bối cảnh

Khoá ký nằm rải ở từng máy, mỗi repo đặt tên và cất một kiểu. Rà ngày 27/12/2026 trên một máy thấy: ba thư mục OneDrive khác khuôn, một khoá ký nằm cạnh tệp mật khẩu ở dạng rõ, và vài tệp `.env`
chưa có bản sao nào. Hỏng ổ cứng là mất khoá ký, tức mất khả năng phát hành bản cập nhật cho người đã cài.

## 2. Quyết định

1. Mỗi máy có **một kho** ở thư mục OneDrive của chủ dự án (`TsuMIND-kho-khoa`). Mọi tệp trong kho được mã hoá bằng `age` **trước khi** ghi vào OneDrive.
2. Agent của từng repo được **tự tạo, tự cất, tự lấy ra dùng** khoá ký, token, cấu hình của repo mình, chỉ qua công cụ `tsu-kho` (`scripts/kho/tsu-kho.py`). Công cụ không in giá trị.
3. **Cây thư mục và tên tệp** do công cụ đặt, không đặt tay:

   ```text
   TsuMIND-kho-khoa/<owner>/<repo>/<loại>/<repo>__<loại>__<tên>__v0001__<máy>__<UTC>.tar.age   (kèm .sig)
   ```

   | Loại | Chứa | Ví dụ `<tên>` |
   | --- | --- | --- |
   | `ky-phat-hanh` | keystore Android, chứng chỉ ký mã, khoá GPG kho gói, kèm mật khẩu của nó | `android-upload`, `gpg-kho-goi` |
   | `ky-cap-nhat` | khoá updater (Tauri/minisign, Velopack, Sparkle), kèm mật khẩu | `tauri-updater` |
   | `token` | token, khoá API của nền tảng | `cloudflare-pages` |
   | `cau-hinh` | tệp `.env` và cấu hình có bí mật | `backend-env` |
   | `du-lieu` | dữ liệu nhỏ (tối đa 50 MB) cần để khôi phục, không có trong Git | `phieu-ban-giao` |

   `<owner>/<repo>` đúng như trên GitHub. `<tên>` nói **nền tảng và mục đích**, không ghi ngày hay số bản (công cụ tự thêm). Khoá và mật khẩu của nó nằm chung một mục, vì cả mục đã mã hoá.
4. **Ai mở được**: mỗi máy đã được tin có một khoá riêng, chỉ nằm trên máy đó; chủ dự án mở được bằng khoá khôi phục cất ngoài máy (chính là khoá giải mã sao lưu, `SECURITY_BASELINE.md` 12.12 điểm 6).
   Hai loại khoá này `MUST NOT` nằm trên OneDrive. Danh sách máy được tin nằm trên từng máy, không đọc từ OneDrive.
5. **Chống thay tệp**: mỗi tệp có chữ ký của máy ghi, ký cả đường dẫn. Chữ ký sai, máy lạ, mất bản mới nhất, hoặc hai tệp cùng số bản thì công cụ dừng, không tự chọn bản khác.
   **Giới hạn**: chỉ máy đã từng thấy bản mới nhất mới biết là nó bị mất. Máy mới, hoặc máy chưa thấy bản đó, sẽ dùng bản cũ hơn mà không báo. Việc cần chắc là bản mới thì đối chiếu số bản với máy ghi.
6. **Chỉ thêm**: thay khoá là thêm bản mới, bản cũ được giữ. Công cụ không có lệnh xoá.
7. **Token**: Bitwarden (`tsu-kv`) vẫn là nguồn gốc của token đã có ở đó, vì thu hồi tập trung và có nhật ký. Kho này giữ bản dự phòng, và là nguồn gốc của token chưa có trong Bitwarden. Kho Bitwarden
   không truy cập được thì agent `MAY` lấy từ kho này. Xoay token thì cập nhật cả hai nơi trước khi thu hồi token cũ.

## 3. Vẫn giữ nguyên

- Khoá ký, khoá updater của sản phẩm **đã phát hành** `MUST NOT` tự thay: người đã cài sẽ không nhận được bản cập nhật. Việc đó do chủ dự án quyết (`SECURITY_BASELINE.md` 12.3 điểm 4).
- Environment ký trên CI vẫn chỉ chủ dự án duyệt, bằng tay (ADR-0022). Agent có khoá không có nghĩa là được bỏ bước duyệt đó hay phát hành ngoài quy trình.
- Agent không mở khoá khôi phục, không giữ mật khẩu chính Bitwarden, không dùng `bw`.
- Bí mật của khách (`ubnd*`...) vẫn tách: chỉ phiên của repo đó dùng mục của repo đó, không trộn token giữa hai hệ.
- Không in giá trị bí mật ở bất kỳ đâu; không để bản rõ trên OneDrive hay ổ Windows.

- Khoá ký **giấy phép** (`tsu-lic`, [ADR-0008](0008-du-lieu-tuyet-doi-o-thiet-bi.md)) `MUST NOT` vào kho này: chủ dự án giữ ngoài máy agent.

## 4. Rủi ro chấp nhận

- **Agent bị lừa có thể ký bậy.** Trước đây agent không dùng khoá ký nên không làm được việc này. Đã giảm bằng: công cụ từ chối lệnh chỉ để xem nội dung, có nhật ký, bước duyệt Environment giữ nguyên.
  Đây là rào chống sơ ý; chương trình chạy cùng người dùng hệ thống vẫn đọc được khoá của máy.
- **Mất một máy đã được tin** là lộ mọi mục máy đó mở được: `go-may` ở các máy còn lại trước, không tin bản máy đó ghi, xoay token (`scripts/kho/README.md` mục 3). Khoá ký đã phát hành thì theo kế hoạch riêng.
- **Mất tài khoản OneDrive**: người khác chỉ có tệp mã hoá. Kho vẫn còn trên ổ của máy và ở máy khác.
- **Tên thì không giấu**: owner, repo, tên mục và tên máy nằm ở tên tệp, ai vào được OneDrive đều đọc được.
- **"Chỉ dùng mục của repo mình" là quy tắc**, công cụ không cưỡng chế: phiên nào trên máy cũng mở được mọi mục của máy đó.
- OneDrive là **một** bản ngoài máy, không thay ba lớp sao lưu của ADR-0034.

## 5. Phương án đã loại

- **Để tệp rõ trên OneDrive**: ai vào được tài khoản là có toàn bộ khoá.
- **Đưa khoá ký lên Bitwarden Secrets Manager**: gói Free giới hạn số project, giá trị là chuỗi ngắn, và access token của máy mở được mọi bó cùng nhóm.
- **Mật khẩu chung cho cả kho**: phải lưu mật khẩu ở nơi agent đọc được, và mất một máy thì phải đổi ở mọi máy.
- **Personal Vault của OneDrive**: tự khoá sau một thời gian và đòi xác minh, nên lịch tự chạy và agent không dùng được.
