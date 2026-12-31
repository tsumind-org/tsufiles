#!/usr/bin/env node
// Kiểm nhận diện thiết bị bằng userAgent mẫu (PACKAGING.md mục 8.2): node test-thiet-bi.cjs [đường dẫn thiet-bi.js]
'use strict';
const fs = require('fs');
const path = require('path');
const vm = require('vm');
const ma = fs.readFileSync(process.argv[2] || path.join(__dirname, 'thiet-bi.js'), 'utf8');

const CR = 'AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0';
const AN = `Mozilla/5.0 (Linux; Android 10; K) ${CR} Mobile Safari/537.36`;
const IOS = 'AppleWebKit/605.1.15 (KHTML, like Gecko)';
const LINUX = `Mozilla/5.0 (X11; Linux x86_64) ${CR} Safari/537.36`;
const WIN = `Mozilla/5.0 (Windows NT 10.0; Win64; x64) ${CR} Safari/537.36`;
const MAC = `Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) ${IOS} Version/26.0 Safari/605.1.15`;
const chip = (architecture, bitness = '64') => ({ getHighEntropyValues: () => Promise.resolve({ architecture, bitness }) });

// Phần tử giả đủ cho theoNeo: mục nâng cao đóng sẵn và khối Android.
async function mo({ ua, cham = 0, tay = false, uaData, co = 'windows android', neo = '' }) {
  const tt = {}, nghe = {};
  const muc = { tagName: 'DETAILS', open: false, parentElement: null };
  const pt = (may, cha) => ({ tagName: 'DIV', parentElement: cha, hasAttribute: () => !!may, getAttribute: () => may, scrollIntoView() {} });
  const id = { may: pt(null, null), 'tai-android': pt('android', null), 'cai-bang-lenh': pt(null, muc) };
  const window = { location: { hash: neo }, matchMedia: () => ({ matches: tay }), addEventListener: (t, f) => { nghe[t] = f; } };
  const document = {
    documentElement: { setAttribute: (k, v) => { tt[k] = v; } }, currentScript: { getAttribute: () => co },
    readyState: 'complete', getElementById: x => id[x] || null, addEventListener() {},
  };
  vm.runInNewContext(ma, { window, document, navigator: { userAgent: ua, maxTouchPoints: cham, userAgentData: uaData } });
  await new Promise(r => setTimeout(r, 5));
  return { tt, muc, sangNeo: h => { window.location.hash = h; nghe.hashchange(); } };
}

let truot = 0, so = 0;
const ca = (ten, that, mong) => {
  so++;
  if (JSON.stringify(that) === JSON.stringify(mong)) return;
  truot++;
  console.log(`TRƯỢT ${ten}: ${JSON.stringify(that)}, mong ${JSON.stringify(mong)}`);
};
const DU = 'windows windows-arm android linux linux-arm';
const CA = [
  ['Windows Chrome', { ua: WIN, uaData: chip('x86') }, 'windows'],
  ['Windows Firefox', { ua: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:146.0) Gecko/20100101 Firefox/146.0' }, 'windows'],
  ['Windows ARM, chỉ có bộ cài thường', { ua: WIN, uaData: chip('arm') }, 'windows'],
  ['Windows ARM, có bản riêng', { ua: WIN, uaData: chip('arm'), co: DU }, 'windows-arm'],
  ['Windows 7', { ua: 'Mozilla/5.0 (Windows NT 6.1; Win64; x64; rv:115.0) Gecko/20100101 Firefox/115.0' }, 'khac'],
  ['Windows 10 32-bit', { ua: 'Mozilla/5.0 (Windows NT 10.0; rv:146.0) Gecko/20100101 Firefox/146.0' }, 'khong-ro'],
  ['userAgentData ném lỗi', { ua: WIN, uaData: { getHighEntropyValues() { throw new Error('x'); } } }, 'windows'],
  ['userAgentData bị từ chối', { ua: WIN, uaData: { getHighEntropyValues: () => Promise.reject(new Error('x')) } }, 'windows'],
  ['userAgentData trả rỗng', { ua: WIN, uaData: { getHighEntropyValues: () => Promise.resolve(undefined) } }, 'windows'],
  ['Android Chrome', { ua: AN, cham: 5, tay: true }, 'android'],
  ['Android, sản phẩm chỉ có Windows', { ua: AN, cham: 5, tay: true, co: 'windows' }, 'khac'],
  ['Android chế độ máy tính', { ua: LINUX, cham: 5, tay: true, co: DU }, 'khong-ro'],
  ['Linux', { ua: LINUX, uaData: chip('x86'), co: DU }, 'linux'],
  ['Linux, sản phẩm không có bản', { ua: LINUX }, 'khac'],
  ['Linux ARM', { ua: LINUX, uaData: chip('arm'), co: DU }, 'linux-arm'],
  ['Linux ARM 32-bit', { ua: LINUX, uaData: chip('arm', '32'), co: DU }, 'khong-ro'],
  ['iPhone', { ua: `Mozilla/5.0 (iPhone; CPU iPhone OS 16_7 like Mac OS X) ${IOS} Version/16.6 Mobile/15E148 Safari/604.1`, cham: 5, tay: true }, 'khac'],
  ['iPad báo là Mac, có bản iPhone', { ua: MAC, cham: 5, tay: true, co: 'windows iphone' }, 'iphone'],
  ['Mac', { ua: MAC }, 'khac'],
  ['Chromebook', { ua: `Mozilla/5.0 (X11; CrOS x86_64 14541.0.0) ${CR} Safari/537.36` }, 'khac'],
  ['Trình duyệt lạ', { ua: 'TrinhDuyetLa/1.0' }, 'khong-ro'],
];

(async () => {
  for (const [ten, o, mong] of CA) ca(ten, (await mo(o)).tt['data-thiet-bi'], mong);
  ca('iPad: loại máy thật', (await mo({ ua: MAC, cham: 5 })).tt['data-may-that'], 'iphone');
  ca('mở trong Zalo', 'data-trong-app' in (await mo({ ua: `${AN} Zalo android/12121250` })).tt, true);
  ca('mở trong Facebook', 'data-trong-app' in (await mo({ ua: `${AN} [FB_IAB/FB4A;FBAV/540.0.0.0;]` })).tt, true);
  ca('trình duyệt thường', 'data-trong-app' in (await mo({ ua: AN })).tt, false);

  const t = await mo({ ua: WIN, uaData: chip('x86') });
  t.sangNeo('#tai-android');
  ca('bấm thẻ Android', [t.tt['data-thiet-bi'], t.tt['data-may-that']], ['android', 'windows']);
  t.sangNeo('');
  ca('bấm Quay lại', t.tt['data-thiet-bi'], 'windows');
  t.sangNeo('#cai-bang-lenh');
  ca('neo mở mục đóng sẵn', t.muc.open, true);
  t.sangNeo('#%E0%A4%A');
  ca('neo hỏng không làm lỗi trang', t.tt['data-thiet-bi'], 'windows');
  const s = await mo({ ua: WIN, uaData: chip('arm'), co: DU, neo: '#tai-android' });
  ca('hỏi chip trả lời muộn không đè lựa chọn', [s.tt['data-thiet-bi'], s.tt['data-may-that']], ['android', 'windows-arm']);
  console.log(truot ? `TRƯỢT ${truot}/${so} ca` : `ĐẠT ${so} ca`);
  process.exit(truot ? 1 : 0);
})();
