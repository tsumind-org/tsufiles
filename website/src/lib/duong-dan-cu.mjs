// Đường dẫn cũ đã công bố -> đường dẫn chuẩn (URL_AND_UI_TERMS.md, ADR-0045, phiếu HD-0245). App đã cài, manifest và
// liên kết cũ còn dùng nên 301 giữ VĨNH VIỄN: chỉ thêm dòng, không xoá, không dùng lại đường dẫn cũ cho nội dung khác.
// Nguồn chung: check-dist.mjs so với public/_redirects, check-redirects.mjs gọi thử từng đường.
// /phien-ban.json và /tai/<thẻ>/<tệp> KHÔNG đổi: bản đã cài đọc phien-ban.json và không theo chuyển hướng.
export const DUONG_DAN_CU = {
  '/tai-ve/': '/download/',
  '/huong-dan/': '/docs/',
  '/nhat-ky/': '/changelog/',
  '/bao-mat/': '/security/',
  '/bao-mat/kien-truc/': '/security/architecture/',
  '/ban-quyen/': '/license/',
  '/dong-lenh/': '/cli/',
  '/gop-y/': '/feedback/',
  '/dinh-dang/': '/formats/',
  // Trang đồng hành duy nhất của hệ (ADR-0030, ADR-0038); ?app= để trang đó biết sản phẩm.
  '/ung-ho/': 'https://tsumind.com/ung-ho?app=tsufiles',
};

// Từng cặp [nguồn, đích], gồm cả dạng không có "/" cuối để 301 đi thẳng, không qua hai chặng.
export const CAP_CHUYEN_HUONG = Object.entries(DUONG_DAN_CU).flatMap(([cu, moi]) => [[cu, moi], [cu.slice(0, -1), moi]]);
