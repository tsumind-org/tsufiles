// Tên miền của hệ sinh thái - CHỖ DUY NHẤT của website (TM7 B9, D-15). Đổi TEN_MIEN sang 'tsumind.com' khi
// `curl -sI https://files.tsumind.com` và `https://tsumind.com` trả 200 (docs/PLAN.md Phase TM7b), cùng lúc với
// ForkDefaults.EcosystemDomain của ứng dụng và các tệp tĩnh public/ liệt kê ở Phase TM7b.
export const TEN_MIEN = 'tsudev.com'; // TMNC-EXCEPTION: tên miền cũ tới khi tsumind.com phục vụ (B9)
export const TRANG_CHU = `https://${TEN_MIEN}`;
export const SITE = `https://files.${TEN_MIEN}`;
export const HOST = `files.${TEN_MIEN}`;
