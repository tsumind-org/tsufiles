// Tên miền của hệ sinh thái - CHỖ DUY NHẤT của website (TM7 B9, D-15; tsumind.com từ 01/12/2026), cùng giá trị với
// ForkDefaults.EcosystemDomain của ứng dụng.
export const TEN_MIEN = 'tsumind.com';
export const TRANG_CHU = `https://${TEN_MIEN}`;
// Viết đủ tên máy chủ để cổng check-network-egress.sh (bộ quy ước ADR-0008) đọc được; kiểm khớp TEN_MIEN ngay khi nạp.
export const HOST = 'files.tsumind.com';
export const SITE = 'https://files.tsumind.com';
if (HOST !== `files.${TEN_MIEN}` || SITE !== `https://${HOST}`) throw new Error('ten-mien.mjs: HOST/SITE lệch TEN_MIEN');
