#!/usr/bin/env bash
# deploy-website.sh - triển khai website TsuFiles (Worker "tsufiles", tệp tĩnh) bằng token trong kho, không dựa vào phiên
# `wrangler login` chung trên máy (có thể đang ở tài khoản Cloudflare khác).
#
# Đường chính là job "Deploy production" trong .github/workflows/website.yml khi gộp vào main (tầng 0 của ADR-0003 bộ quy
# ước, token CI KHÁC token máy). Script này là đường dự phòng khi CI hỏng.
#
#   tools/deploy-website.sh --kiem   # chỉ kiểm token đủ quyền (lệnh chỉ đọc)
#   tools/deploy-website.sh          # kiểm + build + wrangler deploy + đo mọi host
#
# Token: bó `cloudflare-tsumind-workers` trong kho (Workers Scripts Edit + Workers Routes Edit, Zone Read trên tsumind.com,
# tsudev.com), script tự gọi `tsu-kv` (ADR-0058, phiếu HD-0286). Website là Worker có tên miền riêng nên bó nhóm `pages`
# KHÔNG đủ. Script KHÔNG in giá trị token (SECURITY_BASELINE 12.1). account_id ghim ở website/wrangler.jsonc: token tài
# khoản khác bị từ chối.
set -euo pipefail
SCRIPT=$(realpath "$0")
# Theo vị trí script, không theo thư mục đang đứng: đứng ở repo khác cùng tài khoản thì không triển khai nhầm website của nó.
cd "$(dirname "$SCRIPT")/.."

CHI_KIEM=0
for a in "$@"; do
  case "$a" in
    --kiem) CHI_KIEM=1 ;;
    *) echo "Tham số lạ: $a" >&2; exit 2 ;;
  esac
done

# Chưa có token trong môi trường thì chạy lại chính script qua kho; không đọc tệp token trên máy.
if [[ -z "${CLOUDFLARE_API_TOKEN:-}" ]]; then
  command -v tsu-kv >/dev/null || { echo "Thiếu tsu-kv: cài theo scripts/kv/README.md của bộ quy ước." >&2; exit 1; }
  [[ -z "${TSU_DA_QUA_KHO:-}" ]] || { echo "Bó cloudflare-tsumind-workers trong kho thiếu CLOUDFLARE_API_TOKEN - dừng." >&2; exit 1; }
  exec env TSU_DA_QUA_KHO=1 tsu-kv --tai-khoan may-agent-ghi chay cloudflare-tsumind-workers -- "$SCRIPT" "$@"
fi
[[ -n "${CLOUDFLARE_ACCOUNT_ID:-}" ]] || { echo "Có CLOUDFLARE_API_TOKEN nhưng thiếu CLOUDFLARE_ACCOUNT_ID - dừng." >&2; exit 1; }

GHIM=$(sed -n 's/^[[:space:]]*"account_id":[[:space:]]*"\([0-9a-f]*\)".*/\1/p' website/wrangler.jsonc | head -1)
[[ -n "$GHIM" && "$CLOUDFLARE_ACCOUNT_ID" == "$GHIM" ]] \
  || { echo "Token thuộc tài khoản khác account_id ghim trong website/wrangler.jsonc - dừng." >&2; exit 1; }
echo "Token: từ kho hoặc môi trường (tài khoản khớp wrangler.jsonc)."

HOSTS=$(sed -n 's/.*"pattern":[[:space:]]*"\([^"]*\)".*/\1/p' website/wrangler.jsonc)

cd website
# Kiểm từng quyền bằng lệnh CHỈ ĐỌC; thiếu quyền nào báo đúng quyền đó.
THIEU=0
kiem() { # $1 = tên quyền, còn lại = lệnh
  local ten="$1"; shift
  if "$@" >/dev/null 2>&1; then echo "  ĐẠT  $ten"; else echo "  THIẾU $ten" >&2; THIEU=1; fi
}
# Header đi qua stdin để token không nằm trong tham số lệnh.
api() { printf 'Authorization: Bearer %s' "$CLOUDFLARE_API_TOKEN" | curl -sf --max-time 20 -H @- "https://api.cloudflare.com/client/v4$1"; }
kiem "Workers Scripts (Edit/Read)" npx wrangler deployments list
for h in $HOSTS; do
  zone="${h#*.}"
  kiem "Zone $zone (Zone Read; Workers Routes Edit chỉ lộ khi triển khai)" bash -c "$(declare -f api); api '/zones?name=$zone' | grep -q '\"id\"'"
done
[[ "$THIEU" == 0 ]] || { echo "Token thiếu quyền (cần Workers Scripts Edit + Workers Routes Edit trên tsudev.com, tsumind.com)." >&2; exit 1; }
[[ "$CHI_KIEM" == 1 ]] && exit 0

npm run deploy

# Kiểm sau deploy: host chính phải trả 200, host cũ được phép 301/308 về đúng host chính (custom domain mới có thể cần vài
# phút để cấp chứng chỉ).
CHINH=files.tsumind.com
LOI=0
for h in $HOSTS; do
  ma=000; dich=""; dat=0
  for lan in 1 2 3 4 5 6 7 8 9 10; do
    read -r ma dich < <(curl -s -o /dev/null -w '%{http_code} %{redirect_url}\n' --max-time 15 "https://$h/") || true
    if [[ "$ma" == 200 ]] || [[ "$h" != "$CHINH" && "$ma" =~ ^30[18]$ && "$dich" == "https://$CHINH/" ]]; then dat=1; break; fi
    [[ "$lan" == 10 ]] || sleep 30
  done
  echo "  https://$h/ -> $ma${dich:+ $dich}"
  [[ "$dat" == 1 ]] || LOI=1
done
exit "$LOI"
