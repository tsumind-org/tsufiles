# ADR-0011: Danh sách trắng lối ra ngoài ứng dụng của TsuFiles (thêm trang phông chữ cố định)

- **Trạng thái**: Chấp nhận - 10/12/2026 (Phase REL1 R2d, phiếu HD-0103; bộ quy ước 13.73.0 ADR-0030, `PRODUCT_POLICY.md` v7.0.0 mục 3.9).
- **Phạm vi**: `src/TsuFiles.Core/Links/LinkPolicy.cs`, `src/TsuFiles.App/Services/ExternalLinks.cs` và mọi nút mở trình duyệt của ứng dụng.

## 1. Bối cảnh

- Bộ quy ước mục 3.9 + mẫu `templates/UNG_HO_VA_MO_NGOAI_APP.md` mục 3: mọi lối ra ngoài ứng dụng qua modal xác nhận và chỉ mở URL khớp
  danh sách trắng ghim trong mã: `https` tới `tsumind.com`, `*.tsumind.com`, `github.com/tsumind-org/...`, trang cửa hàng của chính app
  và scheme cửa hàng trong danh sách đóng. Repo muốn thêm tên miền khác `MUST` có ADR (phiếu HD-0103 mục 1).
- Kiểm kê 10/12/2026 các lối ra của TsuFiles: Giới thiệu (mã nguồn, trang sản phẩm, trang chủ, góp ý), Ủng hộ, Cài đặt → Chung
  ("Vì sao" → `/privacy`), thẻ "đề nghị định dạng" (form issue GitHub), cập nhật (trang tải về, tải thủ công), liên kết trong
  Thông báo bên thứ ba / Có gì mới, và nút **"Lấy phông chữ"** trên thẻ kết quả khi tài liệu dùng phông máy không có
  (`Services/FontSources.cs`). Chỉ nhóm cuối trỏ ra ngoài danh sách chuẩn: `learn.microsoft.com/en-us/typography/font-list/<họ phông>`,
  `fonts.google.com/`, `support.apple.com/en-us/108939`, `github.com/pravins/lohit`.
- TsuFiles không có trên Google Play / Microsoft Store (không `applicationId`, không mã Store) ⇒ không có trang hay scheme cửa hàng nào.

## 2. Quyết định

1. **Một chỗ mở trình duyệt**: `ExternalLinks.OpenAsync(url, đích, nút gốc)` - `LinkPolicy.TryAllow` (kiểm chuỗi gốc rồi phân tích bằng
   `Uri.TryCreate`) ⇒ modal `OpenExternalWindow` (focus Huỷ, Esc/đóng = Huỷ, không "Đừng hỏi lại") ⇒ mở `uri.AbsoluteUri`. URL bị từ chối:
   không modal, không mở, một dòng log cục bộ chỉ gồm scheme + máy chủ. Test kiểm tĩnh `ExternalLinksTests.Nothing_else_in_the_source_opens_a_link`
   chặn `Launcher`, `NavigateUri`, `Process.Start` một URL ở mọi tệp khác của `src/`.
2. **Danh sách trắng = danh sách chuẩn + đúng bốn trang phông chữ cố định** (so máy chủ chính xác và đường dẫn):
   - `learn.microsoft.com`, đường dẫn bắt đầu `/en-us/typography/font-list/`;
   - `fonts.google.com`, đường dẫn đúng `/` (không trang tìm kiếm: tên phông lấy từ tài liệu người dùng, không được vào URL - ADR-0008
     bộ quy ước mục 2.2);
   - `support.apple.com`, đường dẫn đúng `/en-us/108939`;
   - `github.com`, đường dẫn đúng `/pravins/lohit` hoặc bắt đầu `/pravins/lohit/`.
   Đây là trang của chính nhà phát hành phông (Microsoft, Google, Apple, tác giả Lohit) - nơi người dùng xem giấy phép và cách lấy phông.
   Chúng không phải dịch vụ của TsuMIND nên không thuộc trách nhiệm "không chuyển hướng mở" của mục 3 điểm 8; rủi ro còn lại ghi ở
   `docs/THREAT_MODEL.md` mục 2.8.
3. **Không thêm tên miền upstream** (`KnifeLemon/Filee`): ứng dụng không có nút nào mở repo gốc; tên dự án gốc chỉ hiện dạng chữ
   ("Dựa trên Filee"). Liên kết ngoài danh sách trong Thông báo bên thứ ba và ghi chú phát hành hiện dạng chữ chọn/sao chép được
   (`Controls/MarkdownView.cs`), không mở từ TsuFiles.
4. **Mở tệp/ứng dụng của chính người dùng không phải "lối ra"**: mở tệp kết quả, hiện trong Explorer, "Mở bằng", gửi sang Lotus Share là
   hành động trên tệp do người dùng chọn, không dẫn tới URL - giữ nguyên, không qua modal.
5. *(Hết hiệu lực 24/12/2026: nút và modal Đồng hành đã gỡ hẳn theo ADR-0047 của bộ quy ước.)* **Không có nút Ủng hộ theo kênh**: TsuFiles chỉ phát hành bản tải trực tiếp, winget và Scoop - đều thuộc dòng "Có" của
   `PRODUCT_POLICY.md` mục 3 điểm 4 ⇒ không cờ dựng `TSU_KENH`; ca test (e) của mẫu ghi `na`. Lên Microsoft Store sau này vẫn "Có";
   chỉ thêm cờ khi có bản Google Play/App Store.

## 3. Hệ quả

- Thêm trang phông mới (họ phông khác) ⇒ sửa `FontSources.cs` **và** ADR này (mục 2.2) + `LinkPolicy.FontPages` + ca test
  `LinkPolicyTests`; không dùng tiền tố rộng hơn trang cần mở.
- Khi `tsumind_ui`/thành phần C# dùng chung có bản cho Avalonia, chuyển sang dùng và giữ bốn trang phông như phần mở rộng của repo.
