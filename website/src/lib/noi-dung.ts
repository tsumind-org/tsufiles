// Nội dung trang lấy trực tiếp từ các tệp .md của repo (một nguồn duy nhất cho tài liệu) và từ GitHub Releases lúc build.
import { readFileSync } from 'node:fs';
import { dirname, join, normalize } from 'node:path';
import { Marked } from 'marked';

export const SAN_PHAM = 'TsuFiles';
// GHLINK-MAY: tên repo cho lệnh gọi API Release lúc build (danh sách gói, SHA-256), không hiển thị
export const REPO = 'tsumind-org/tsufiles';
/** Trang tải về, trang báo lỗi/góp ý, thư bảo mật: thay mọi lối tới GitHub (PRODUCT_POLICY 3.10, ADR-0036, phiếu HD-0220). */
export const TRANG_TAI_VE = '/download/';
export const TRANG_GOP_Y = '/feedback/';
export const THU_LIEN_HE = 'contact@tsumind.com';
export const THU_BAO_MAT = 'security@tsumind.com';
import { SITE } from './ten-mien.mjs';
export { SITE, TRANG_CHU, TEN_MIEN } from './ten-mien.mjs';

// Gốc repo: build chạy trong thư mục website/ (npm run build), nên gốc là thư mục cha.
const GOC = normalize(join(process.cwd(), '..'));

/** Tệp .md của repo -> đường dẫn trên website. Tệp khác của repo không thành liên kết (HD-0220: không dẫn tới GitHub). */
export const TRANG_MD: Record<string, string> = {
  'README.md': '/',
  'SECURITY.md': '/security/',
  'docs/vi/KIEN-TRUC-BAO-MAT.md': '/security/architecture/',
  'CHANGELOG.md': '/changelog/',
  'THIRD-PARTY-NOTICES.md': '/license/#thanh-phan-ben-thu-ba',
  'LICENSE': '/license/#giay-phep-mit',
  'docs/CODE_SIGNING_POLICY.md': '/code-signing-policy/',
};

export function docTep(duongDan: string): string {
  return readFileSync(join(GOC, duongDan), 'utf8').replace(/^﻿/, '');
}

/** Slug kiểu GitHub: chữ thường, bỏ dấu câu, khoảng trắng -> "-" (giữ chữ có dấu tiếng Việt). */
export function slug(text: string): string {
  // Bỏ thẻ HTML lặp tới khi hết (một lượt có thể để lại thẻ ghép lồng như "<scr<b>ipt>")
  let s = text.toLowerCase().trim();
  for (let truoc = ''; truoc !== s; ) {
    truoc = s;
    s = s.replace(/<[^<>]*>/g, '');
  }
  return s.replace(/&[a-z#0-9]+;/g, '').replace(/[^\p{L}\p{N}\s_-]/gu, '').replace(/\s/g, '-');
}

/** Trang website của một tệp repo (`SECURITY.md`, `docs/x.md` + neo), hoặc null khi tệp không có trang. */
function trangCuaTep(tuyetDoi: string, neo: string | undefined): string | null {
  const trang = TRANG_MD[tuyetDoi.replace(/\/$/, '')];
  if (!trang) return null;
  return neo ? `${trang.split('#')[0]}#${neo}` : trang;
}

/** Đích trên website của một liên kết trong .md của repo; null = không thành liên kết (chỉ giữ chữ). */
function viTriLienKet(href: string, tepMd: string): string | null {
  if (/^(https?:|mailto:|#)/.test(href)) return laGithubCuaHe(href) ? doiLienKetGithub(href) : href;
  const [duong = '', neo] = href.split('#', 2);
  const tuyetDoi = normalize(join(dirname(tepMd), decodeURI(duong))).replace(/\\/g, '/');
  return trangCuaTep(tuyetDoi, neo);
}

/**
 * Org/tài khoản GitHub của hệ (PRODUCT_POLICY 3.10 điểm 1). Mục 7a: nội dung động (Markdown của repo, dữ liệu API lúc build)
 * cổng tĩnh không thấy, nên lớp hiển thị lọc qua đây; scripts/check-dist.mjs kiểm lại toàn bộ HTML đã dựng.
 */
const HE = '(?:tsumind-org|tsudev-org|tsudev-tsudev|tsumind-tsudev|tsumind-dev|nguyentrangtinhsu|tsugamelabs|tsutmylink)';
const GITHUB_HE = new RegExp(
  `^https?:\\/\\/(?:www\\.)?(?:github\\.com\\/+(?:orgs\\/+|users\\/+|sponsors\\/+)?|gist\\.github\\.com\\/+|raw\\.githubusercontent\\.com\\/+|codeload\\.github\\.com\\/+|api\\.github\\.com\\/+(?:repos|orgs|users)\\/+)${HE}(?:[/?#]|$)`
  + `|^https?:\\/\\/${HE}\\.github\\.io(?:[/?#]|$)`,
  'i',
);

export function laGithubCuaHe(url: string): boolean {
  return GITHUB_HE.test(url.trim());
}

/** Chuỗi có chứa địa chỉ GitHub của hệ ở BẤT KỲ đâu (vd. tham số `?uri=github.com/<chủ>/...` của trang bên thứ ba). */
const GITHUB_HE_TRONG = new RegExp(
  `(?:github\\.com|githubusercontent\\.com)(?:\\/|%2f)+(?:(?:orgs|users|sponsors)(?:\\/|%2f)+)?${HE}(?![a-z0-9-])|${HE}\\.github\\.io`,
  'i',
);

export function chuaGithubCuaHe(chuoi: string): boolean {
  return GITHUB_HE_TRONG.test(chuoi);
}

/** Liên kết GitHub của hệ -> trang thay thế (Release -> Tải về, Issues -> Góp ý, Advisory -> thư bảo mật, tệp có trang); null = bỏ liên kết. */
export function doiLienKetGithub(url: string): string | null {
  let u: URL;
  try {
    u = new URL(url);
  } catch {
    return null;
  }
  // /<chủ>/<repo>/<phần còn lại>
  const phan = u.pathname.split('/').slice(3).join('/');
  if (/^releases(\/|$)/.test(phan)) return TRANG_TAI_VE;
  if (/^(issues|discussions)(\/|$)/.test(phan)) return TRANG_GOP_Y;
  if (/^security(\/|$)/.test(phan)) return `mailto:${THU_BAO_MAT}`;
  const tep = /^(?:blob|tree)\/[^/]+\/(.+)$/.exec(phan)?.[1];
  if (tep) return trangCuaTep(decodeURI(tep), u.hash.slice(1) || undefined);
  return null;
}

/** Liên kết ngoài = http(s) tới host khác trang này (so hostname, không so chuỗi đầu: "files.tsumind.com.evil.example" là ngoài). */
export function laNgoai(href: string): boolean {
  if (!/^https?:/i.test(href)) return false;
  try {
    return new URL(href).hostname.toLowerCase() !== new URL(SITE).hostname;
  } catch {
    return true;   // URL hỏng: coi là ngoài (thêm rel="noopener noreferrer")
  }
}

const thoat = (s: string) => s.replace(/&/g, '&amp;').replace(/"/g, '&quot;').replace(/</g, '&lt;');

/** Chuyển Markdown của repo sang HTML: sửa liên kết tương đối, thêm id cho tiêu đề, rel cho liên kết ngoài. */
export function renderMd(tepMd: string, opts: { boTieuDeDau?: boolean; md?: string; haCap?: number } = {}): { html: string; tieuDe: string } {
  let md = opts.md ?? docTep(tepMd);
  // Bỏ chú thích HTML (khối <!-- update ... --> của CHANGELOG, ghi chú nội bộ): không hiển thị, không cần gửi đi.
  md = md.replace(/<!--[\s\S]*?-->/g, '');
  const tieuDe = md.match(/^#\s+(.+)$/m)?.[1]?.trim() ?? '';
  if (opts.boTieuDeDau) md = md.replace(/^#\s+.+\n/m, '');
  const haCap = opts.haCap ?? 0;   // hạ cấp tiêu đề khi ghép tài liệu vào giữa trang
  const marked = new Marked({ gfm: true });
  // id trùng (CHANGELOG lặp "### Fixes" ở mỗi phiên bản) làm hỏng neo và vi phạm HTML: thêm hậu tố -1, -2 như GitHub.
  const daDung = new Map<string, number>();
  const idDuyNhat = (goc: string): string => {
    const lan = daDung.get(goc) ?? 0;
    daDung.set(goc, lan + 1);
    return lan === 0 ? goc : `${goc}-${lan}`;
  };
  marked.use({
    renderer: {
      heading({ tokens, depth }) {
        const text = this.parser.parseInline(tokens);
        const d = Math.min(depth + haCap, 6);
        return `<h${d} id="${idDuyNhat(slug(text))}">${text}</h${d}>\n`;
      },
      link({ href, title, tokens }) {
        let text = this.parser.parseInline(tokens);
        const dich = viTriLienKet(href, tepMd);
        // Chữ của liên kết tự động (<https://github.com/...>) là chính địa chỉ: thay bằng địa chỉ trang thay thế.
        if (laGithubCuaHe(text.replace(/&amp;/g, '&'))) {
          text = dich ? thoat(dich.startsWith('mailto:') ? dich.slice(7) : dich.startsWith('/') ? new URL(SITE).host + dich : dich) : '';
        }
        if (!dich) return text;
        const ngoai = laNgoai(dich) ? ' target="_blank" rel="noopener noreferrer"' : '';
        return `<a href="${thoat(dich)}"${title ? ` title="${thoat(title)}"` : ''}${ngoai}>${text}</a>`;
      },
      image({ href, title, text }) {
        const nguon = viTriLienKet(href, tepMd);
        if (!nguon || laGithubCuaHe(href)) return '';
        return `<img src="${thoat(nguon)}" alt="${thoat(text)}"${title ? ` title="${thoat(title)}"` : ''} loading="lazy">`;
      },
    },
  });
  const html = (marked.parse(md, { async: false }) as string)
    .replace(/<table>/g, '<div class="bang" tabindex="0" role="region" aria-label="Bảng, cuộn ngang được"><table>')
    .replace(/<\/table>/g, '</table></div>')
    // Khối mã có thể cuộn ngang: cho nhận focus để cuộn bằng bàn phím (WCAG 2.1.1, axe scrollable-region-focusable)
    .replace(/<pre>/g, '<pre tabindex="0">')
    // Danh sách việc "- [ ]" của GFM ra ô chọn không nhãn (axe: label). Trang chỉ đọc: thay bằng ký hiệu + chữ ẩn.
    .replace(/<input checked="" disabled="" type="checkbox">/g, '<span aria-hidden="true">☑</span><span class="an-di">Đã xong:</span>')
    .replace(/<input disabled="" type="checkbox">/g, '<span aria-hidden="true">☐</span><span class="an-di">Chưa làm:</span>');
  return { html, tieuDe };
}

/**
 * `soMuc` mục `## x.y.z` mới nhất của CHANGELOG, tính từ bản đã phát hành ghi trong `phien-ban.json`. Mục của bản sắp ra
 * vào `main` trước khi gắn thẻ (release.yml đọc nó ở thẻ), nên trang không được hiện nó khi chưa có gói để tải.
 */
export function changelogMoiNhat(soMuc: number): string {
  const cacMuc = docTep('CHANGELOG.md').split(/^(?=## \d)/m).slice(1);
  const { phienBan } = JSON.parse(docTep('website/public/phien-ban.json')) as { phienBan: string };
  const dau = cacMuc.findIndex((m) => m.split('\n', 1)[0]?.trim() === `## ${phienBan}`);
  if (dau < 0) throw new Error(`CHANGELOG.md không có mục "## ${phienBan}" của phien-ban.json`);
  return cacMuc.slice(dau, dau + soMuc).join('');
}

// ---------------------------------------------------------------------------------------------------------------
// Bản phát hành

export interface GoiTai { nenTang: string; ten: string; url: string; sha256: string; kichThuoc: number; loai: string }

/** Bộ cài Windows x64 (nút tải chính). */
export const laBoCaiWindows = (g: GoiTai) => g.nenTang === 'win-x64' && g.loai === 'Bộ cài';
export interface BanPhatHanh { tag: string; phienBan: string; ngay: string; url: string; goi: GoiTai[]; tepSums: { ten: string; url: string; sig?: string | undefined }[] }

/**
 * Nền tảng theo hậu tố tên tệp (build/build-installer.ps1, build/build-portable.ps1). Thứ tự = thứ tự hiển thị.
 * MẢNG DUY NHẤT nền tảng đang phát triển (PRODUCT_POLICY 5.1 điểm 4a, HD-0182): chỉ thêm phần tử khi nền tảng bắt đầu
 * được làm. Gói macOS/Linux của bản 2.4.1 vẫn ở Release nhưng không dẫn từ trang này.
 */
export const NEN_TANG: { ma: string; ten: string; mau: RegExp }[] = [
  // Từ 26.M.DDNN: khuôn tsufiles_<ver>_windows-x64-setup.exe (VERSIONING 2.2) + bộ tên cũ cho trình cập nhật 2.4.x.
  { ma: 'win-x64', ten: 'Windows 10/11 (x64)', mau: /(-win-(Setup\.exe|Portable\.zip)|_windows-x64-(setup\.exe|portable\.zip))$/ },
  { ma: 'win-arm64', ten: 'Windows 11 trên ARM (ARM64)', mau: /-win-arm64-(Setup\.exe|Portable\.zip)$/ },
];

/** Tệp khuôn mới (VERSIONING 2.2): `tsufiles_<phiên bản>_<os>-<arch>-<loại>.<đuôi>`. */
const KHUON_MOI = /^tsufiles_[^_]+_[a-z]+-[a-z0-9]+(-[a-z]+)?\.[a-z.]+$/;
/** Tệp kiểm gộp của khuôn mới. */
export const TEP_SUMS = 'SHA256SUMS.txt';

function loaiGoi(ten: string): string {
  if (/-setup\.exe$/i.test(ten)) return 'Bộ cài';
  if (/-portable\.zip$/i.test(ten)) return 'Bản di động (ZIP)';
  if (ten.endsWith('.dmg')) return 'Ảnh đĩa (DMG)';
  return 'Gói nén (tar.gz, có install.sh)';
}

let boNho: Promise<BanPhatHanh | null> | undefined;

/** Đường tải trên website cho một tệp đính kèm Release: public/_redirects chuyển 302 tới tệp đó (lớp máy). */
const taiQua = (the: string, ten: string): string => `/tai/${encodeURIComponent(the)}/${encodeURIComponent(ten)}`;

/**
 * Bản phát hành mới nhất, lấy lúc build từ GitHub (SHA-256 từ các tệp *SHA256SUMS.txt).
 * Trả null khi repo chưa có bản phát hành nào (API trả 404): trang vẫn build và chỉ tới trang phát hành.
 * Lỗi mạng/API khác: dừng build, đừng đưa lên trang một danh sách tải sai.
 */
export function banMoiNhat(): Promise<BanPhatHanh | null> {
  boNho ??= (async () => {
    const headers: Record<string, string> = { Accept: 'application/vnd.github+json', 'User-Agent': 'tsufiles-website' };
    if (process.env.GITHUB_TOKEN) headers.Authorization = `Bearer ${process.env.GITHUB_TOKEN}`;
    // GHLINK-MAY: API Release lúc build (danh sách gói + SHA-256), không hiển thị
    const res = await fetch(`https://api.github.com/repos/${REPO}/releases/latest`, { headers });
    if (res.status === 404) return null;
    if (!res.ok) throw new Error(`GitHub API ${res.status}`);
    const r = await res.json() as { tag_name: string; published_at: string; html_url: string; assets: { name: string; browser_download_url: string; size: number }[] };
    const bang = new Map<string, string>();
    const tepSums = r.assets.filter((a) => a.name.endsWith('SHA256SUMS.txt'));
    for (const s of tepSums) {
      const res2 = await fetch(s.browser_download_url);
      if (!res2.ok) throw new Error(`Tải ${s.name}: ${res2.status}`);
      for (const dong of (await res2.text()).split('\n')) {
        const m = dong.trim().match(/^([0-9a-fA-F]{64})\s+\*?(.+)$/);
        if (m?.[1] && m[2]) bang.set(m[2].trim(), m[1].toLowerCase());
      }
    }
    const goi: GoiTai[] = [];
    for (const nt of NEN_TANG) {
      const khop = r.assets.filter((x) => nt.mau.test(x.name));
      // Bản có cả hai bộ tên: chỉ hiện khuôn mới (bộ tên cũ cùng nội dung, chỉ để trình cập nhật 2.4.x đọc).
      const moi = khop.filter((x) => KHUON_MOI.test(x.name));
      for (const a of moi.length > 0 ? moi : khop) {
        // Nút tải dẫn /tai/<thẻ>/<tệp> trên website; public/_redirects chuyển tiếp tới tệp đính kèm Release (lớp máy, HD-0220).
        goi.push({ nenTang: nt.ma, ten: a.name, url: taiQua(r.tag_name, a.name), sha256: bang.get(a.name) ?? '', kichThuoc: a.size, loai: loaiGoi(a.name) });
      }
    }
    const sumsMoi = tepSums.filter((s) => s.name === TEP_SUMS);
    return {
      tag: r.tag_name,
      phienBan: r.tag_name.replace(/^v/, ''),
      ngay: r.published_at.slice(0, 10).split('-').reverse().join('/'),
      url: '/changelog/',
      goi,
      // Tệp SHA-256 + chữ ký .sig tải qua /tai/ như gói (HD-0220): người dùng tự kiểm được mà không vào trang Release.
      tepSums: (sumsMoi.length > 0 ? sumsMoi : tepSums).map((s) => ({
        ten: s.name,
        url: taiQua(r.tag_name, s.name),
        sig: r.assets.some((a) => a.name === `${s.name}.sig`) ? taiQua(r.tag_name, `${s.name}.sig`) : undefined,
      })),
    };
  })();
  return boNho;
}
