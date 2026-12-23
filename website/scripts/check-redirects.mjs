// Gọi thử mọi đường dẫn cũ (src/lib/duong-dan-cu.mjs): phải 301 thẳng tới đích, giữ chuỗi truy vấn, đích trả 200.
//   node scripts/check-redirects.mjs                              dựng `wrangler dev` cục bộ trên dist/ (bộ xử lý _redirects thật)
//   node scripts/check-redirects.mjs https://files.tsumind.com    kiểm production sau khi deploy
import { spawn } from 'node:child_process';
import { CAP_CHUYEN_HUONG } from '../src/lib/duong-dan-cu.mjs';

const HAN_MS = 15_000;
const goi = (url) => fetch(url, { redirect: 'manual', signal: AbortSignal.timeout(HAN_MS) });
const cho = (ms) => new Promise((r) => setTimeout(r, ms));

async function moWrangler() {
  const cong = 8700 + Math.floor(Math.random() * 200);
  const p = spawn(process.execPath, ['node_modules/wrangler/bin/wrangler.js', 'dev', '--local', '--ip', '127.0.0.1', '--port', String(cong)],
    { stdio: ['ignore', 'pipe', 'pipe'], env: { ...process.env, WRANGLER_SEND_METRICS: 'false', CI: '1' } });
  let nhatKy = '';
  for (const s of [p.stdout, p.stderr]) s.on('data', (d) => { nhatKy += d; });
  const base = `http://127.0.0.1:${cong}`;
  for (let i = 0; i < 90 && p.exitCode === null; i++) {
    try { if ((await goi(`${base}/`)).status === 200) return { base, dong: () => p.kill('SIGTERM') }; } catch { /* chưa sẵn sàng */ }
    await cho(500);
  }
  p.kill('SIGTERM');
  throw new Error(`wrangler dev không lên:\n${nhatKy.slice(-2000)}`);
}

const { base, dong } = process.argv[2] ? { base: process.argv[2].replace(/\/$/, ''), dong: () => {} } : await moWrangler();
const loi = [];
async function kiem(cu, moi) {
  for (const truyVan of ['', '?a=1&b=2']) {
    const r = await goi(`${base}${cu}${truyVan}`);
    const den = r.headers.get('location') ?? '';
    // Đích ngoài đã có truy vấn riêng (?app=): giữ truy vấn của đích.
    const mong = new URL(moi.includes('?') ? moi : `${moi}${truyVan}`, base).href;
    const thuc = den ? new URL(den, base).href : '';
    if (r.status !== 301 || thuc !== mong) loi.push(`${cu}${truyVan}: ${r.status} ${den || '(không có location)'} (mong 301 ${mong})`);
  }
  if (moi.startsWith('/')) {
    const { status } = await goi(`${base}${moi}`);
    if (status !== 200) loi.push(`${moi}: ${status} (mong 200)`);
  }
}
try {
  await Promise.all(CAP_CHUYEN_HUONG.map(([cu, moi]) => kiem(cu, moi)));
  // Hợp đồng với bản đã cài: bản kê phiên bản trả thẳng 200, không chuyển hướng.
  const pb = await goi(`${base}/phien-ban.json`);
  if (pb.status !== 200) loi.push(`/phien-ban.json: ${pb.status} (mong 200, app đã cài không theo chuyển hướng)`);
} catch (e) {
  loi.push(`không gọi được: ${e.message}`);
} finally {
  dong();
}
for (const l of loi) console.error('[check-redirects] LỖI', l);
console.log(`[check-redirects] ${base}: ${CAP_CHUYEN_HUONG.length} đường dẫn cũ, ${loi.length} lỗi`);
process.exit(loi.length ? 1 : 0);
