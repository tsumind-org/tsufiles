#!/usr/bin/env bash
# deploy-website.sh - triển khai website TsuFiles (Worker "tsufiles", tệp tĩnh) bằng tệp token do NGƯỜI CHẠY chỉ định,
# không dựa vào phiên `wrangler login` chung trên máy (có thể đang ở tài khoản Cloudflare khác).
#
# Token theo ADR-0003 bộ quy ước (SECURITY_BASELINE 12.6, phiếu TK1-ADR3 02/12/2026):
#   - Tầng 0 (đích): job "Deploy production" trong .github/workflows/website.yml khi gộp vào main, secret của Environment
#     `production` (token CI KHÁC token máy).
#   - Tầng 1 (máy agent, mặc định): ~/.config/tsumind/cloudflare-tsumind-workers.env - Account API token nhóm `workers`
#     (Workers Scripts Edit + Workers Routes Edit, Zone Read trên tsumind.com, tsudev.com). Website là Worker có tên miền
#     riêng nên token nhóm `pages` (chỉ Pages Edit) KHÔNG đủ.
#   - Tầng 2: không có - Workers/route không cô lập được theo dự án, repo không ở tài khoản khách, website không giữ dữ
#     liệu cá nhân.
#   - CẤM ~/.config/tsumind/cloudflare.env (token hạ tầng của tsumind-infra: DNS, WAF...) - script từ chối.
#
#   tools/deploy-website.sh --kiem                       # chỉ kiểm token tầng 1 đủ quyền (lệnh chỉ đọc)
#   tools/deploy-website.sh                              # kiểm + build + wrangler deploy + curl mọi host
#   TSUFILES_CF_ENV=<tệp token> tools/deploy-website.sh  # chỉ định tệp khác (vẫn phải đúng account_id ghim)
#
# Tệp token: KEY=VALUE, quyền 600, có CLOUDFLARE_API_TOKEN + CLOUDFLARE_ACCOUNT_ID. Script KHÔNG in giá trị token
# (SECURITY_BASELINE 12.1). account_id ghim ở website/wrangler.jsonc - token tài khoản khác bị từ chối.
set -euo pipefail
cd "$(git rev-parse --show-toplevel)"

CHI_KIEM=0
for a in "$@"; do
  case "$a" in
    --kiem) CHI_KIEM=1 ;;
    *) echo "Tham số lạ: $a" >&2; exit 2 ;;
  esac
done

TANG1="$HOME/.config/tsumind/cloudflare-tsumind-workers.env"
TEP="${TSUFILES_CF_ENV:-$TANG1}"
case "$(basename "$(readlink -f "$TEP")")" in
  cloudflare.env) echo "Từ chối $TEP: token hạ tầng của tsumind-infra, không dùng để deploy (ADR-0003)." >&2; exit 1 ;;
esac
[[ -f "$TEP" ]] \
  || { echo "Không có $TEP. Cần token tầng 1 nhóm workers (chủ dự án tạo theo ADR-0003, xem logs/STATE.md)." >&2; exit 1; }
quyen=$(stat -c %a "$TEP")
[[ "$quyen" == 600 ]] || { echo "Tệp token $TEP có quyền $quyen, cần 600 (chmod 600)." >&2; exit 1; }
set -a; # shellcheck disable=SC1090
. "$TEP"; set +a
[[ -n "${CLOUDFLARE_API_TOKEN:-}" && -n "${CLOUDFLARE_ACCOUNT_ID:-}" ]] \
  || { echo "$TEP thiếu CLOUDFLARE_API_TOKEN/CLOUDFLARE_ACCOUNT_ID." >&2; exit 1; }

GHIM=$(sed -n 's/^[[:space:]]*"account_id":[[:space:]]*"\([0-9a-f]*\)".*/\1/p' website/wrangler.jsonc | head -1)
[[ -n "$GHIM" && "$CLOUDFLARE_ACCOUNT_ID" == "$GHIM" ]] \
  || { echo "Token thuộc tài khoản khác account_id ghim trong website/wrangler.jsonc - dừng." >&2; exit 1; }
echo "Token: $TEP (tài khoản khớp wrangler.jsonc)."

HOSTS=$(sed -n 's/.*"pattern":[[:space:]]*"\([^"]*\)".*/\1/p' website/wrangler.jsonc)

cd website
# Kiểm từng quyền bằng lệnh CHỈ ĐỌC; thiếu quyền nào báo đúng quyền đó.
THIEU=0
kiem() { # $1 = tên quyền, còn lại = lệnh
  local ten="$1"; shift
  if "$@" >/dev/null 2>&1; then echo "  ĐẠT  $ten"; else echo "  THIẾU $ten" >&2; THIEU=1; fi
}
api() { curl -sf --max-time 20 -H "Authorization: Bearer $CLOUDFLARE_API_TOKEN" "https://api.cloudflare.com/client/v4$1"; }
kiem "Workers Scripts (Edit/Read)" npx wrangler deployments list
for h in $HOSTS; do
  zone="${h#*.}"
  kiem "Zone $zone (Zone Read + Workers Routes Edit)" bash -c "$(declare -f api); api '/zones?name=$zone' | grep -q '\"id\"'"
done
[[ "$THIEU" == 0 ]] || { echo "Token thiếu quyền (cần Workers Scripts Edit + Workers Routes Edit trên tsudev.com, tsumind.com)." >&2; exit 1; }
[[ "$CHI_KIEM" == 1 ]] && exit 0

npm run deploy

# Kiểm sau deploy: mọi host phải trả 200 (custom domain mới có thể cần vài phút để cấp chứng chỉ).
LOI=0
for h in $HOSTS; do
  ma=000
  for _ in 1 2 3 4 5 6 7 8 9 10; do
    ma=$(curl -sI -o /dev/null -w '%{http_code}' --max-time 15 "https://$h/" || true)
    [[ "$ma" == 200 ]] && break
    sleep 30
  done
  echo "  https://$h/ -> $ma"
  [[ "$ma" == 200 ]] || LOI=1
done
exit "$LOI"
