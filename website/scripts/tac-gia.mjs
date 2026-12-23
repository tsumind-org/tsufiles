// Sinh dữ liệu trang /license/: tác giả, đồng tác giả, người đóng góp, các phiên bản (phiếu 20261125-BQ1, Phase BQ1).
//
// KHÔNG chạy lúc build: script gọi GitHub REST (contributors, users, releases) và tải ảnh đại diện về
// public/anh/tac-gia/ rồi ghi src/data/tac-gia.generated.json - cả hai ĐƯỢC COMMIT. Trang chỉ đọc tệp đã commit,
// nên dựng không cần mạng và người xem không gọi GitHub (CSP img-src 'self', ADR-0008: chỉ tệp tĩnh cùng nguồn).
// Chạy tay: `GITHUB_TOKEN=... node scripts/tac-gia.mjs`; CI: .github/workflows/tac-gia.yml hằng tuần chỉ kiểm, lệch thì mở issue (KN-0054).
//
// Lỗi bất kỳ (mạng, HTTP, dữ liệu lạ, ảnh không phải ảnh) => thoát mã 1, KHÔNG ghi đè tệp cũ.
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const goc = dirname(fileURLToPath(import.meta.url));
const OUT = join(goc, '../src/data/tac-gia.generated.json');
const THU_MUC_ANH = join(goc, '../public/anh/tac-gia');
const API = 'https://api.github.com';
const REPO_GOC = 'KnifeLemon/Filee';
// GHLINK-MAY: repo để gọi API contributors/releases lúc sinh dữ liệu, không hiển thị (HD-0220)
const REPO = 'tsumind-org/tsufiles';
// Tài khoản của chủ dự án (tác giả) - gộp vào khối Tác giả, không đếm là người đóng góp.
const CHU_DU_AN = new Set(['tsumind-dev', 'tsumind-tsudev', 'tsudev-tsudev', 'nguyentrangtinhsu']);
// Tác giả gốc của Filee (THIRD-PARTY-NOTICES.md: "Myeonggu Kim (KnifeLemon)") - khối Đồng tác giả.
const DONG_TAC_GIA = 'KnifeLemon';
// Tài khoản tự động: bot GitHub, Dependabot, Actions và tài khoản công cụ trợ lý lập trình (đồng ký tên commit,
// không phải người) - không phải người đóng góp.
const LA_BOT = (u) => u.type !== 'User' || /\[bot\]$/i.test(u.login) || /^(dependabot|github-actions|claude|copilot)$/i.test(u.login);
// Người đóng góp yêu cầu gỡ khỏi trang (hướng dẫn ở mục "Nguồn dữ liệu" của /license/): thêm login vào đây.
const AN = new Set([]);
const ANH_CO = 64; // px, hiển thị 32px (màn hình mật độ 2x)
const ANH_TOI_DA = 64 * 1024;

const TOKEN = process.env.GITHUB_TOKEN || process.env.GH_TOKEN || '';
const dung = (tb) => {
  console.error(`[tac-gia] LỖI: ${tb}`);
  process.exit(1);
};

async function goi(url, kieu = 'json') {
  let res;
  for (let lan = 1; ; lan++) {
    try {
      const headers = { 'user-agent': 'tsufiles-website-build', 'x-github-api-version': '2022-11-28' };
      if (url.startsWith(`${API}/`)) {
        headers.accept = 'application/vnd.github+json';
        if (TOKEN) headers.authorization = `Bearer ${TOKEN}`;
      }
      res = await fetch(url, { signal: AbortSignal.timeout(20000), headers });
      if (res.status < 500 || lan === 3) break;
    } catch (e) {
      if (lan === 3) dung(`không tải được ${url} sau 3 lần (${e.cause?.code ?? e.message})`);
    }
    await new Promise((r) => setTimeout(r, 2000 * lan));
  }
  if (!res.ok) dung(`${url} trả HTTP ${res.status}${res.status === 403 ? ' (hết lượt? đặt GITHUB_TOKEN)' : ''}`);
  return kieu === 'json' ? res.json() : { loai: res.headers.get('content-type') ?? '', du: Buffer.from(await res.arrayBuffer()) };
}

async function tatCa(duong) {
  const kq = [];
  for (let trang = 1; trang <= 20; trang++) {
    const phan = await goi(`${API}${duong}${duong.includes('?') ? '&' : '?'}per_page=100&page=${trang}`);
    if (!Array.isArray(phan)) dung(`${duong}: không phải mảng`);
    kq.push(...phan);
    if (phan.length < 100) return kq;
  }
  dung(`${duong}: quá 20 trang`);
}

const LOGIN = /^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})$/;
const ngay = (iso) => new Intl.DateTimeFormat('en-GB', { timeZone: 'Asia/Ho_Chi_Minh', day: '2-digit', month: '2-digit', year: 'numeric' }).format(new Date(iso));

// 1. Người đóng góp của hai repo, gộp theo id tài khoản.
const nguoi = new Map();
for (const [khoa, repo] of [['goc', REPO_GOC], ['tsufiles', REPO]]) {
  for (const u of await tatCa(`/repos/${repo}/contributors`)) {
    if (!u || typeof u.login !== 'string' || !Number.isInteger(u.id) || !Number.isInteger(u.contributions)) dung(`${repo}: mục contributors lạ`);
    if (LA_BOT(u) || AN.has(u.login)) continue;
    if (!LOGIN.test(u.login)) dung(`${repo}: login không hợp lệ ${JSON.stringify(u.login)}`);
    const n = nguoi.get(u.id) ?? { id: u.id, login: u.login, avatar: u.avatar_url, hoSo: u.html_url, commit: { goc: 0, tsufiles: 0 } };
    n.commit[khoa] += u.contributions;
    nguoi.set(u.id, n);
  }
}
if (!nguoi.size) dung('không có người đóng góp nào');

// 2. Các phiên bản TsuFiles (bản gốc chỉ liên kết trang Releases của Filee) - lấy TRƯỚC khi ghi ảnh để lỗi ở đây
// không để lại ảnh mới/xoá ảnh cũ mà JSON cũ còn trỏ tới.
const phatHanh = (await tatCa(`/repos/${REPO}/releases`)).filter((r) => !r.draft && r.published_at);
const moiNhat = (await goi(`${API}/repos/${REPO}/releases/latest`)).tag_name;
const phienBan = phatHanh
  .sort((a, b) => b.published_at.localeCompare(a.published_at))
  .map((r) => {
    if (!/^v[0-9][0-9A-Za-z.+-]*$/.test(r.tag_name)) dung(`tag lạ ${JSON.stringify(r.tag_name)}`);
    // Không giữ html_url: trang không dẫn tới Release trên GitHub (PRODUCT_POLICY 3.10, ADR-0036, HD-0220).
    return { tag: r.tag_name, ngay: ngay(r.published_at), moiNhat: r.tag_name === moiNhat, thuNghiem: !!r.prerelease };
  });
if (!phienBan.some((p) => p.moiNhat)) dung(`bản mới nhất ${moiNhat} không có trong danh sách`);

// 3. Tên hiển thị (hồ sơ công khai) + ảnh đại diện tự lưu - chỉ người được hiện trên trang (không tài khoản chủ dự án).
mkdirSync(THU_MUC_ANH, { recursive: true });
const DUOI = { 'image/png': 'png', 'image/jpeg': 'jpg', 'image/gif': 'gif', 'image/webp': 'webp' };
const laAnh = (b) => b.subarray(0, 8).equals(Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a])) // PNG
  || (b[0] === 0xff && b[1] === 0xd8 && b[2] === 0xff) // JPEG
  || b.subarray(0, 4).toString('latin1') === 'GIF8'
  || (b.subarray(0, 4).toString('latin1') === 'RIFF' && b.subarray(8, 12).toString('latin1') === 'WEBP');
const giuAnh = new Set();
for (const n of nguoi.values()) {
  if (CHU_DU_AN.has(n.login)) {
    delete n.avatar;
    delete n.hoSo; // tài khoản của hệ: không dẫn hồ sơ GitHub (HD-0220)
    continue;
  }
  // Hồ sơ GitHub công khai của người đóng góp bên thứ ba (ghi công): đúng dạng https://github.com/<login>.
  const hoSo = /^https:\/\/github\.com\/([A-Za-z0-9-]+)$/.exec(String(n.hoSo));
  if (hoSo?.[1]?.toLowerCase() !== n.login.toLowerCase()) dung(`${n.login}: html_url lạ ${n.hoSo}`);
  const ho = await goi(`${API}/users/${n.login}`);
  n.ten = typeof ho.name === 'string' && ho.name.trim() ? ho.name.trim().replace(/\s+/g, ' ').slice(0, 80) : n.login;
  const url = new URL(String(n.avatar));
  if (url.protocol !== 'https:' || !/^avatars\.githubusercontent\.com$/.test(url.hostname)) dung(`${n.login}: avatar_url lạ ${url}`);
  url.searchParams.set('s', String(ANH_CO));
  const { loai, du } = await goi(url.href, 'nhi-phan');
  const duoi = DUOI[loai.split(';')[0].trim()];
  if (!duoi || !laAnh(du) || du.length > ANH_TOI_DA) dung(`${n.login}: ảnh đại diện không hợp lệ (${loai}, ${du.length} byte)`);
  n.anh = `/anh/tac-gia/${n.id}.${duoi}`;
  giuAnh.add(`${n.id}.${duoi}`);
  const tep = join(THU_MUC_ANH, `${n.id}.${duoi}`);
  if (!existsSync(tep) || !readFileSync(tep).equals(du)) writeFileSync(tep, du);
  delete n.avatar;
}

// 4. Ghi (không ghi thời điểm tải: tệp chỉ đổi khi dữ liệu đổi).
const tong = (n) => n.commit.goc + n.commit.tsufiles;
const ds = [...nguoi.values()];
const dong = ds.find((n) => n.login === DONG_TAC_GIA);
if (!dong) dung(`không thấy tác giả gốc ${DONG_TAC_GIA}`);
const chu = ds.filter((n) => CHU_DU_AN.has(n.login));
const khac = ds.filter((n) => !CHU_DU_AN.has(n.login));
const duLieu = {
  nguonGoc: 'https://github.com/KnifeLemon/Filee',
  tacGia: { commit: chu.reduce((s, n) => s + n.commit.tsufiles, 0), taiKhoan: chu.map((n) => n.login).sort() },
  dongTacGia: dong,
  soNguoiDongGop: khac.length, // khác chủ dự án, gồm cả tác giả gốc (phiếu BQ1 mục 4)
  nguoiDongGop: khac.filter((n) => n !== dong).sort((a, b) => tong(b) - tong(a) || a.login.localeCompare(b.login)),
  phienBan,
  releasesGoc: 'https://github.com/KnifeLemon/Filee/releases',
};
// Xoá ảnh thừa ngay trước khi ghi JSON (mọi bước có thể lỗi đã qua).
for (const t of readdirSync(THU_MUC_ANH)) if (!giuAnh.has(t)) rmSync(join(THU_MUC_ANH, t));
writeFileSync(OUT, JSON.stringify(duLieu, null, 2) + '\n');
console.log(`[tac-gia] ${duLieu.soNguoiDongGop} người đóng góp, ${phienBan.length} phiên bản (mới nhất ${moiNhat}), ${giuAnh.size} ảnh`);
