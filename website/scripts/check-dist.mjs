// Kiểm tra bản build (ECOSYSTEM_IDENTITY mục 2.2 và 4): mọi trang có title đúng khuôn, og:site_name = TsuMIND, canonical
// không www, description 120-160 ký tự, không CSS nội tuyến (CSP), script duy nhất là /theme.js nạp chặn trong <head>
// trước stylesheet và được CSP cho phép, liên kết mở tab mới có rel đủ,
// chỉ dùng gạch ngang ngắn trong chữ hiển thị (AGENTS.md mục 7), liên kết nội bộ không gãy; chỉ tiếng Việt (không hreflang, /en/* 301), JSON-LD trang chủ,
// sitemap đủ trang (PRODUCT_POLICY 5.1); không liên kết, địa chỉ tới GitHub của hệ (PRODUCT_POLICY 3.10 mục 7a, ADR-0036, HD-0220).
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { CAP_CHUYEN_HUONG } from '../src/lib/duong-dan-cu.mjs';
import { SITE } from '../src/lib/ten-mien.mjs';

const dist = join(dirname(fileURLToPath(import.meta.url)), '../dist');
// Địa chỉ GitHub của hệ ở bất kỳ đâu (href, src, chữ, tham số ?uri= của trang bên thứ ba). Cùng danh sách chủ với
// .standards/scripts/check-lien-ket-github.py; cổng đó quét mã nguồn, bước này quét HTML đã dựng (nội dung động, mục 7a).
const HE = '(?:tsumind-org|tsudev-org|tsudev-tsudev|tsumind-tsudev|tsumind-dev|nguyentrangtinhsu|tsugamelabs|tsutmylink)';
const GITHUB_HE = new RegExp(`(?:github\\.com|githubusercontent\\.com)(?:\\/|%2f)+(?:(?:repos|orgs|users|sponsors)(?:\\/|%2f)+)?${HE}(?![a-z0-9-])|${HE}\\.github\\.io|['"\\s>(]${HE}\\/[a-z0-9._-]+`, 'i');
const loi = [];
const lienKet = [];
function duyet(thuMuc) {
  for (const e of readdirSync(thuMuc, { withFileTypes: true })) {
    const p = join(thuMuc, e.name);
    if (e.isDirectory()) duyet(p);
    else if (e.isFile() && e.name.endsWith('.html')) kiemTra(p, readFileSync(p, 'utf8'));
  }
}
function kiemTra(tep, html) {
  const ten = tep.slice(dist.length);
  const title = html.match(/<title>([^<]*)<\/title>/)?.[1] ?? '';
  if (!/^(.+ - )?TsuFiles \| TsuMIND$/.test(title)) loi.push(`${ten}: title sai khuôn: ${title}`);
  if (!html.includes('<meta property="og:site_name" content="TsuMIND">')) loi.push(`${ten}: thiếu og:site_name TsuMIND`);
  if (!html.includes(`<link rel="canonical" href="${SITE}/`)) loi.push(`${ten}: thiếu canonical`);
  const mota = html.match(/<meta name="description" content="([^"]*)"/)?.[1] ?? '';
  const dai = [...mota.replace(/&[a-z#0-9]+;/g, 'x')].length;
  if (dai < 120 || dai > 160) loi.push(`${ten}: description ${dai} ký tự (cần 120-160)`);
  // Script: đúng một thẻ <script src="/theme.js"></script> (không defer/async/module: phải chặn để không nháy màu),
  // nằm trong <head> và trước stylesheet đầu tiên. Script nội tuyến bị CSP chặn im lặng ở production.
  const theScript = [...html.matchAll(/<script(?![^>]*type="application\/ld\+json")[^>]*>/g)].map((m) => m[0]);
  if (theScript.length !== 1 || theScript[0] !== '<script src="/theme.js">') loi.push(`${ten}: script phải đúng một <script src="/theme.js">: ${theScript.join(' ')}`);
  const viTriScript = html.indexOf('<script src="/theme.js">');
  const viTriCss = html.search(/<link[^>]*rel="stylesheet"/);
  if (viTriScript < 0 || viTriScript > html.indexOf('</head>') || (viTriCss >= 0 && viTriScript > viTriCss)) loi.push(`${ten}: theme.js phải nằm trong <head>, trước stylesheet`);
  // Bộ chọn giao diện (phiếu 20261110-05): đúng ba lựa chọn, radiogroup, nằm ở chân trang; mặc định Tối.
  const luaChon = [...html.matchAll(/data-chon-giao-dien="([a-z]+)"/g)].map((m) => m[1]).join(',');
  if (luaChon !== 'light,dark,system') loi.push(`${ten}: bộ chọn giao diện cần đúng light,dark,system: ${luaChon}`);
  const viTriChon = html.indexOf('id="giao-dien"');
  if (viTriChon < html.indexOf('<footer') || !/id="giao-dien" role="radiogroup" aria-label="Giao diện"/.test(html)) loi.push(`${ten}: bộ chọn giao diện phải là radiogroup trong <footer>`);
  if (!/<html lang="vi" data-theme="dark" data-product="files">/.test(html)) loi.push(`${ten}: thẻ html phải có data-theme="dark" (dự phòng khi tắt JS) và data-product="files" (bản sắc v5)`);
  if (/<style[\s>]/.test(html) || / style="/.test(html)) loi.push(`${ten}: có CSS nội tuyến (CSP chặn)`);
  for (const a of html.matchAll(/<a [^>]*target="_blank"[^>]*>/g)) {
    if (!a[0].includes('rel="noopener noreferrer"')) loi.push(`${ten}: thiếu rel noopener noreferrer: ${a[0]}`);
  }
  // Em-dash/en-dash trong phần chữ do trang này viết. Nhật ký thay đổi và giấy phép bên thứ ba sao nguyên văn
  // từ upstream (ngoại lệ đã ghi trong logs/STATE.md) nên được bỏ qua.
  if (!/^\/(changelog|license)\//.test(ten)) {
    const chu = html.replace(/<pre[\s\S]*?<\/pre>/g, '').replace(/<[^>]+>/g, ' ');
    if (/[\u2013\u2014]/.test(chu)) loi.push(`${ten}: có em-dash/en-dash trong chữ hiển thị`);
  }
  // Chỉ tiếng Việt (ADR-0021, phiếu HD-0018): <html lang="vi">, không hreflang.
  if (!/<html lang="vi"[\s>]/.test(html)) loi.push(`${ten}: thiếu <html lang="vi">`);
  if (/hreflang=/.test(html)) loi.push(`${ten}: còn hreflang (site chỉ tiếng Việt, ADR-0021)`);
  // JSON-LD: chỉ trang chủ, đúng một khối SoftwareApplication đọc được; không chứa "<" thô (thoát thành \u003c).
  const ld = [...html.matchAll(/<script type="application\/ld\+json">([\s\S]*?)<\/script>/g)].map((m) => m[1]);
  if (ten === '/index.html') {
    if (ld.length !== 1) loi.push(`${ten}: cần đúng một JSON-LD, có ${ld.length}`);
    else {
      try {
        const d = JSON.parse(ld[0]);
        if (d['@type'] !== 'SoftwareApplication' || d.name !== 'TsuFiles' || d.url !== `${SITE}/`) loi.push(`${ten}: JSON-LD sai @type/name/url`);
        if (d.image && !existsSync(join(dist, new URL(d.image).pathname))) loi.push(`${ten}: JSON-LD image không có trong dist: ${d.image}`);
      } catch (e) { loi.push(`${ten}: JSON-LD không phải JSON hợp lệ (${e.message})`); }
      if (ld[0].includes('<')) loi.push(`${ten}: JSON-LD có ký tự < chưa thoát`);
    }
  } else if (ld.length) loi.push(`${ten}: JSON-LD chỉ đặt ở trang chủ`);
  for (const m of html.matchAll(/(?:href|src)="(\/[^"#?]*)/g)) lienKet.push([ten, m[1]]);
  // HD-0220: không liên kết nào tới GitHub của hệ; chữ hiển thị cũng không (chỉ khối lệnh cài sao chép được trong <code>
  // được giữ, PRODUCT_POLICY 3.10 điểm 3). JSON-LD là chữ máy đọc nhưng vẫn là bề mặt (sameAs) nên cũng quét.
  for (const m of html.matchAll(/<[^>]+>/g)) if (GITHUB_HE.test(m[0])) loi.push(`${ten}: thẻ dẫn tới GitHub của hệ: ${m[0].slice(0, 160)}`);
  // Chỉ bỏ qua ĐÚNG chuỗi lệnh thêm bucket Scoop trong <code> (lệnh cần URL git để chạy); phần còn lại của khối mã vẫn bị quét.
  // GHLINK-MAY: mẫu lệnh cài Scoop được phép hiện dạng chữ (PRODUCT_POLICY 3.10 điểm 3), dùng để kiểm, không hiển thị
  const LENH_BUCKET = /scoop bucket add [a-z0-9-]+ https:\/\/github\.com\/tsumind-org\/scoop-bucket(?![\w./-])/g;
  const chuHienThi = html.replace(/<code(?:\s[^>]*)?>([\s\S]*?)<\/code>/g, (_, ma) => ` ${ma.replace(LENH_BUCKET, ' ')} `).replace(/<[^>]+>/g, ' ');
  const thay = GITHUB_HE.exec(chuHienThi);
  if (thay) loi.push(`${ten}: chữ hiển thị có địa chỉ GitHub của hệ: ...${chuHienThi.slice(Math.max(0, thay.index - 60), thay.index + 60).replace(/\s+/g, ' ')}...`);
}
duyet(dist);
// CSP của production (public/_headers -> dist/_headers): cho phép script cùng nguồn, không 'unsafe-inline'/'unsafe-eval'
const csp = readFileSync(join(dist, '_headers'), 'utf8').match(/Content-Security-Policy:\s*(.+)/)?.[1] ?? '';
const scriptSrc = csp.split(';').map((x) => x.trim()).find((x) => x.startsWith('script-src ')) ?? '';
if (!scriptSrc.split(/\s+/).includes("'self'")) loi.push(`_headers: CSP thiếu script-src 'self' (theme.js sẽ bị chặn): ${csp}`);
if (/'unsafe-(inline|eval)'/.test(csp)) loi.push(`_headers: CSP không được có 'unsafe-inline'/'unsafe-eval'`);
if (!existsSync(join(dist, 'theme.js'))) loi.push('thiếu dist/theme.js');
// Nút tải /tai/<thẻ>/<tệp>: không có tệp trong dist, _redirects chuyển tiếp (kiểm dòng chuyển hướng ở dưới).
const TAI = /^\/tai\/[^/]+\/[^/]+$/;
for (const [ten, duong] of lienKet) {
  if (TAI.test(duong)) continue;
  const dich = join(dist, decodeURI(duong));
  if (!existsSync(dich) && !existsSync(join(dich, 'index.html'))) loi.push(`${ten}: liên kết nội bộ gãy: ${duong}`);
}
// Bắt buộc cập nhật (phiếu hệ sinh thái 20261112-04, docs/vi/CAP-NHAT-BAT-BUOC.md): phien-ban.json đúng khuôn và
// 1 <= toiThieu <= moiNhat <= ForkDefaults.BuildNumber của mã nguồn (không đẩy bản đang có lên "bắt buộc" nhầm).
{
  const tep = join(dist, 'phien-ban.json');
  const nguon = readFileSync(join(dirname(fileURLToPath(import.meta.url)), '../../src/TsuFiles.Core/ForkDefaults.cs'), 'utf8');
  const build = Number(nguon.match(/public const int BuildNumber = (\d+);/)?.[1] ?? NaN);
  let pb = null;
  try { pb = JSON.parse(readFileSync(tep, 'utf8')); } catch (e) { loi.push(`phien-ban.json: không đọc được (${e.message})`); }
  if (pb) {
    const khoa = Object.keys(pb).filter((k) => k !== 'platforms').sort().join(',');
    if (khoa !== 'moiNhat,phienBan,schema,toiThieu') loi.push(`phien-ban.json: khóa sai: ${khoa}`);
    // `platforms` (tuỳ chọn, APP_INTEGRITY 2.1.1; bản đã cài bỏ qua): nền tảng tạm dừng (ADR-0005 macOS, ADR-0008
    // Linux) ghi `paused: true`. Ở schema 1, khóa CHẶN là `toiThieu` (`moiNhat` chỉ để báo có bản mới), nên quy tắc
    // "nhỏ nhất" của APP_INTEGRITY 2.1.1 là: toiThieu <= moiNhat của MỌI nền tảng (kể cả paused) - bản Linux/macOS cũ
    // không bị khoá vì Windows ra bản.
    if (pb.platforms !== undefined) {
      const tenHopLe = ['windows', 'linux', 'macos', 'android', 'ios', 'web'];
      for (const [ten, nt] of Object.entries(pb.platforms ?? {})) {
        if (!tenHopLe.includes(ten)) loi.push(`phien-ban.json: nền tảng lạ: ${ten}`);
        const khoaNt = Object.keys(nt ?? {}).sort().join(',');
        if (!['moiNhat,phienBan', 'moiNhat,paused,phienBan'].includes(khoaNt)) loi.push(`phien-ban.json: platforms.${ten} khóa sai: ${khoaNt}`);
        if (!/^\d+\.\d+\.\d+$/.test(String(nt?.phienBan))) loi.push(`phien-ban.json: platforms.${ten}.phienBan sai`);
        if (!Number.isInteger(nt?.moiNhat) || nt.moiNhat < pb.toiThieu) loi.push(`phien-ban.json: platforms.${ten}.moiNhat phải là số nguyên >= toiThieu (nâng toiThieu sẽ khoá bản ${ten} không có bản để cập nhật)`);
        if ('paused' in (nt ?? {}) && nt.paused !== true) loi.push(`phien-ban.json: platforms.${ten}.paused chỉ được là true`);
      }
    }
    if (pb.schema !== 1) loi.push('phien-ban.json: schema phải là 1');
    if (!/^\d+\.\d+\.\d+$/.test(String(pb.phienBan))) loi.push(`phien-ban.json: phienBan sai: ${pb.phienBan}`);
    if (!Number.isInteger(pb.moiNhat) || !Number.isInteger(pb.toiThieu)) loi.push('phien-ban.json: moiNhat/toiThieu phải là số nguyên');
    else if (!Number.isInteger(build)) loi.push('ForkDefaults.cs: không thấy BuildNumber');
    else if (!(1 <= pb.toiThieu && pb.toiThieu <= pb.moiNhat && pb.moiNhat <= build))
      loi.push(`phien-ban.json: cần 1 <= toiThieu (${pb.toiThieu}) <= moiNhat (${pb.moiNhat}) <= BuildNumber (${build})`);
  }
  // /en/* (đường dẫn tiếng Anh cũ hay đoán) chuyển 301 về trang tiếng Việt (ADR-0021).
  const redirects = existsSync(join(dist, '_redirects')) ? readFileSync(join(dist, '_redirects'), 'utf8') : '';
  // GHLINK-MAY: dòng chuyển hướng nút tải tới tệp đính kèm Release (lớp máy), kiểm có mặt trong _redirects
  const dongTai = '/tai/:the/:tep https://github.com/tsumind-org/tsufiles/releases/download/:the/:tep 302';
  for (const dong of ['/en / 301', '/en/* / 301', dongTai]) {
    if (!redirects.split('\n').some((d) => d.trim().replace(/\s+/g, ' ') === dong)) loi.push(`_redirects: thiếu "${dong}"`);
  }
  // Đường dẫn cũ (HD-0245): đủ dòng 301, đích có thật, không còn trang nào ở đường dẫn cũ.
  for (const [cu, moi] of CAP_CHUYEN_HUONG) {
    if (!redirects.split('\n').includes(`${cu} ${moi} 301`)) loi.push(`_redirects: thiếu "${cu} ${moi} 301"`);
    if (moi.startsWith('/') && !existsSync(join(dist, moi, 'index.html'))) loi.push(`_redirects: đích ${moi} không có trang`);
    if (existsSync(join(dist, cu))) loi.push(`${cu}: đường dẫn cũ còn trang`);
  }
  const headers = readFileSync(join(dist, '_headers'), 'utf8');
  if (!/\/phien-ban\.json\n(?:  .+\n)*  Cache-Control: public, max-age=300/.test(headers)) loi.push('_headers: phien-ban.json cần Cache-Control max-age=300');
}
// security.txt (RFC 9116, phiếu 20261125-SEC2 E4): có mailto security@tsumind.com, không Contact GitHub (HD-0220), Policy trỏ /security/, Expires còn
// >= 30 ngày và không quá 1 năm tính từ lúc build - quá hạn thì dừng build để nhớ gia hạn.
{
  const st = readFileSync(join(dist, '.well-known/security.txt'), 'utf8');
  if (!/^Contact: mailto:security@tsumind\.com$/m.test(st)) loi.push('security.txt: thiếu Contact: mailto:security@tsumind.com');
  if (/^Contact: (?!mailto:)/m.test(st) || GITHUB_HE.test(st)) loi.push('security.txt: Contact chỉ là mailto:, không GitHub (HD-0220)');
  if (!/^Policy: https:\/\/files\.tsumind\.com\/security\/$/m.test(st)) loi.push('security.txt: Policy phải là https://files.tsumind.com/security/');
  const het = Date.parse(st.match(/^Expires: (\S+)$/m)?.[1] ?? '');
  const conNgay = (het - Date.now()) / 86_400_000;
  if (!(conNgay >= 30 && conNgay <= 366)) loi.push(`security.txt: Expires còn ${Math.round(conNgay)} ngày (cần 30-366)`);
}
// sitemap.xml: mọi trang HTML (trừ 404) có mặt, và mọi <loc> trỏ tới trang có thật - quên thêm trang mới thì dừng build.
{
  const sm = readFileSync(join(dist, 'sitemap.xml'), 'utf8');
  const loc = new Set([...sm.matchAll(/<loc>([^<]+)<\/loc>/g)].map((m) => m[1].slice(SITE.length)));
  const trang = [];
  (function gom(thuMuc, tienTo) {
    for (const e of readdirSync(thuMuc, { withFileTypes: true })) {
      if (e.isDirectory()) gom(join(thuMuc, e.name), `${tienTo}${e.name}/`);
      else if (e.name === 'index.html') trang.push(tienTo);
    }
  })(dist, '/');
  for (const t of trang) if (!loc.has(t)) loi.push(`sitemap.xml: thiếu ${t}`);
  for (const l of loc) if (!trang.includes(l)) loi.push(`sitemap.xml: ${l} không có trang`);
}
for (const l of loi) console.error('[check-dist] LỖI', l);
console.log(`[check-dist] ${loi.length} lỗi`);
process.exit(loi.length ? 1 : 0);
