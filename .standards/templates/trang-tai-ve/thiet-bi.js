// Nhận diện thiết bị cho trang chủ và trang Tải về (PACKAGING.md mục 8.2). Chạy trong <head>, không defer, để CSS chọn đúng khối ngay khung hình đầu:
//   <script src="/thiet-bi.js" data-co-ban="windows android"></script>
// data-co-ban: những máy đang có bản để tải, trong windows, windows-arm, android, linux, linux-arm, iphone, mac.
// Kết quả chỉ nằm ở thuộc tính của <html>, không lưu, không gửi đi đâu:
//   data-thiet-bi: khối đang hiện, là một giá trị ở data-co-ban, 'khac' (chưa có bản) hoặc 'khong-ro' (không chắc, để người dùng tự chọn);
//   data-may-that: loại máy đang mở trang; data-trong-app: đang mở trong Zalo, Facebook...
(function () {
  'use strict';
  var goc = document.documentElement;
  var the = document.currentScript;
  var coBan = ((the && the.getAttribute('data-co-ban')) || 'windows').split(/\s+/);

  function nhanDien() {
    var ua = navigator.userAgent;
    var cham = navigator.maxTouchPoints || 0;
    if (/Windows Phone|Tizen|SMART-TV|SmartTV|Web0S|PlayStation|Xbox|Nintendo/i.test(ua)) return 'khong-ro';
    if (/iPhone|iPod|iPad/.test(ua)) return 'iphone';
    if (/Macintosh/.test(ua)) return cham > 1 ? 'iphone' : 'mac'; // iPad báo mình là máy Mac nhưng có cảm ứng đa điểm
    if (/Android/.test(ua)) return 'android';
    if (/CrOS/.test(ua)) return 'khac';
    var win = ua.match(/Windows NT (\d+)/);
    if (win) {
      if (Number(win[1]) < 10) return 'khac';
      if (/ARM64|aarch64/i.test(ua)) return 'windows-arm';
      return /Win64|x64|WOW64/i.test(ua) ? 'windows' : 'khong-ro'; // Windows 10 32-bit không chạy được bộ cài x64
    }
    if (/Linux/.test(ua)) {
      var chinhLaTay = false;
      try { chinhLaTay = window.matchMedia('(pointer: coarse)').matches; } catch (e) { chinhLaTay = false; }
      if (chinhLaTay) return 'khong-ro'; // điện thoại Android bật "Trang web cho máy tính" cũng báo Linux
      if (/aarch64|arm64/i.test(ua)) return 'linux-arm';
      return /x86_64|amd64/i.test(ua) ? 'linux' : 'khong-ro';
    }
    return 'khong-ro';
  }

  var daTuChon = false;
  function datThietBi(may) {
    if (may === 'windows-arm' && coBan.indexOf(may) < 0) may = 'windows'; // Windows 11 trên ARM chạy được bộ cài thường
    if (may !== 'khong-ro' && coBan.indexOf(may) < 0) may = 'khac';
    goc.setAttribute('data-thiet-bi', may);
  }
  var mayThat;
  function datMayThat(may) {
    mayThat = may;
    goc.setAttribute('data-may-that', may);
    if (!daTuChon) datThietBi(may);
  }
  datMayThat(nhanDien());
  if (/Zalo|FBAN|FBAV|FB_IAB|Instagram|Messenger|TikTok|musical_ly|Bytedance/i.test(navigator.userAgent)) goc.setAttribute('data-trong-app', '');

  // Trình duyệt nhân Chromium giấu chip ARM trong userAgent: hỏi thêm rồi mới đổi khối.
  (function () {
    var may = mayThat;
    var uaData = navigator.userAgentData;
    if ((may !== 'windows' && may !== 'linux') || !uaData || !uaData.getHighEntropyValues) return;
    try {
      uaData.getHighEntropyValues(['architecture', 'bitness']).then(function (v) {
        if (v.architecture !== 'arm') return;
        datMayThat(may === 'linux' && v.bitness !== '64' ? 'khong-ro' : may + '-arm');
      }).catch(function () {});
    } catch (e) { /* tiện ích chống theo dõi thay hàm này: giữ kết quả từ userAgent */ }
  })();

  // Thẻ chọn máy (#tai-<máy>) đổi khối; liên kết tới nội dung trong mục đóng thì mở mục đó.
  function theoNeo() {
    var neo = '';
    try { neo = decodeURIComponent(window.location.hash.slice(1)); } catch (e) { return; }
    if (!neo && daTuChon) { // bấm Quay lại về lúc chưa chọn thẻ
      daTuChon = false;
      datThietBi(mayThat);
    }
    var dich = neo ? document.getElementById(neo) : null;
    if (!dich) return;
    if (dich.hasAttribute('data-may')) {
      daTuChon = true;
      datThietBi(dich.getAttribute('data-may'));
    }
    for (var cha = dich; cha; cha = cha.parentElement) if (cha.tagName === 'DETAILS') cha.open = true;
    dich.scrollIntoView();
  }
  function ganTaiVe() {
    if (!document.getElementById('may')) return; // trang chủ: chỉ cần thuộc tính ở <html>
    theoNeo();
    window.addEventListener('hashchange', theoNeo);
    // Bấm lại đúng liên kết đang ở thanh địa chỉ thì không có hashchange.
    document.addEventListener('click', function (e) {
      var a = e.target && e.target.closest ? e.target.closest('a[href^="#"]') : null;
      if (a && a.getAttribute('href') === window.location.hash) theoNeo();
    });
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', ganTaiVe);
  else ganTaiVe();
})();
