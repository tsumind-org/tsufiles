// MTA-STS policy (RFC 8461) cho tên miền nhận thư qua Cloudflare Email Routing.
// Bản cho tsudev.com: testing từ 25/11/2026, enforce từ 31/12/2026 (phiếu MTA1, chủ dự án cho làm không chờ thêm báo cáo).
// Chuẩn: tsumind-standards docs/EMAIL.md mục 5. Đổi chính sách: deploy Worker trước, kiểm curl, rồi mới TĂNG `id` trong TXT _mta-sts.
// Quay lui: đặt MODE = 'testing', deploy, tăng `id`. KHÔNG xoá Worker hay bản ghi: bên gửi còn giữ chính sách cũ trong MAX_AGE.
const MODE = 'enforce';
const MAX_AGE = 1209600; // 14 ngày; ổn định 30 ngày thì nâng 2592000
const POLICY = `version: STSv1\nmode: ${MODE}\nmx: *.mx.cloudflare.net\nmax_age: ${MAX_AGE}\n`;

export default {
  async fetch(request) {
    const url = new URL(request.url);
    if (url.pathname === '/.well-known/mta-sts.txt') {
      return new Response(POLICY, {
        headers: {
          'content-type': 'text/plain; charset=utf-8',
          'cache-control': 'public, max-age=3600',
          'x-content-type-options': 'nosniff',
        },
      });
    }
    return new Response('Not found\n', { status: 404 });
  },
};
