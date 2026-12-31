# Trang Tải về theo thiết bị

Mẫu cho [`PACKAGING.md`](../../docs/PACKAGING.md) mục 8.2. Bản đầy đủ đang chạy: website Lotus Share, trang `/tai-ve/`. Website mới dùng địa chỉ `/download/` ([`URL_AND_UI_TERMS.md`](../../docs/URL_AND_UI_TERMS.md)).

| Tệp | Dùng |
| --- | --- |
| `thiet-bi.js` | Chép vào thư mục tĩnh. Nhận diện máy, đổi khối khi bấm thẻ chọn, mở mục đóng theo neo |
| `thiet-bi.css` | Chép vào CSS chung. Chỉ có phần ẩn, hiện; kiểu dáng lấy từ token |
| `test-thiet-bi.cjs` | Kiểm nhận diện máy, đổi khối, mở mục theo neo, không cần trình duyệt: `node test-thiet-bi.cjs [đường dẫn thiet-bi.js của repo]` |

Mọi trang nạp tệp trong `<head>`, không `defer`, không `async`. `data-co-ban` chỉ liệt kê máy đang có bản tải thật:

```html
<script src="/thiet-bi.js" data-co-ban="windows android"></script>
```

Trang Tải về:

```html
<h1>Tải TsuVidu</h1>
<p class="khi-trong-app">Bạn đang mở trang này trong một ứng dụng khác, nơi thường không tải được tệp. Bấm nút menu ở góc màn hình, chọn <strong>Mở bằng trình duyệt</strong>.</p>
<div id="may">
  <section class="may may--windows" id="tai-windows" data-may="windows">
    <h2>TsuVidu cho Windows</h2>
    <a class="nut nut--chinh" href="...">Tải cho Windows</a>
    <p>Phiên bản 26.12.2801 · 12 MB · miễn phí</p>
    <ol><li>Mở tệp vừa tải.</li><li>Bấm Cài đặt.</li></ol>
  </section>
  <section class="may may--android" id="tai-android" data-may="android">...</section>
  <section class="may may--khac" id="tai-khac" data-may="khac">
    <h2>Chưa có bản cho máy này</h2>
    <p>TsuVidu chạy trên Windows 10, 11 và Android. Mở trang này trên một trong các máy đó để tải.</p>
  </section>
</div>
<section class="chon-may">
  <h2><span class="tru-may">Bạn muốn cài trên máy nào?</span><span class="khi-may khi-may--da-ro">Chọn thiết bị khác</span></h2>
  <ul><li><a href="#tai-windows">Windows</a></li><li><a href="#tai-android">Android</a></li></ul>
</section>
<div class="qua-dien-thoai">(mã QR mở trang này, chỉ khi có bản cho điện thoại)</div>
<h2>Trợ giúp và tuỳ chọn khác</h2>
<details><summary>Cài bằng lệnh</summary>...</details>
<details><summary>Mọi gói tải</summary>...</details>
<details><summary>Kiểm tra tệp và chữ ký</summary>...</details>
```

Nút ở trang chủ, trỏ tới trang Tải về:

```html
<a class="nut nut--chinh" href="/download/"><span class="tru-may">Tải TsuVidu</span><span class="khi-may khi-may--windows">Tải cho Windows</span><span class="khi-may khi-may--android">Tải cho Android</span></a>
```

Kiểm bằng trình duyệt thật trước khi phát hành: tắt JavaScript vẫn chọn được máy; bấm thẻ rồi bấm Quay lại thì về đúng khối; máy chưa có bản không có nút tải chính; trang không tràn ngang ở màn hình 320px.
