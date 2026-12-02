#!/usr/bin/env bash
# TsuFiles: phát hiện PR mở mà GitHub Actions KHÔNG chạy (sự kiện pull_request bị rơi khi GitHub sự cố Webhooks/Actions)
# và kích lại sau khi GitHub đã khôi phục. Quy trình đầy đủ: docs/vi/SU-CO-CI.md.
#
# Cách dùng:
#   tools/kich-lai-ci.sh            # chỉ báo (mặc định, không đổi gì)
#   tools/kich-lai-ci.sh --lam      # đóng rồi mở lại PR thiếu run để GitHub phát lại sự kiện
#   tools/kich-lai-ci.sh --lam 194  # chỉ PR 194
#
# An toàn:
#   - GitHub còn sự cố (githubstatus.com: Actions/Webhooks/Git Operations/Pull Requests không "operational") => chỉ báo,
#     thoát mã 2, KHÔNG đóng/mở PR nào (kích lại lúc đó vô ích và tạo nhiễu).
#   - Chỉ xét PR của tài khoản agent (GH_USER, mặc định tsudev-tsudev - tác giả hiển thị tsumind-tsudev) và PR đã đứng
#     yên quá CHO_PHUT phút (mặc định 10) mà commit đầu không có run/check nào.
#   - Không bao giờ gộp, không --admin, không đổi ruleset (quy tắc ADR-0005 + Zero Secret Exposure: token chỉ qua biến).
#
# Mã thoát: 0 = không có PR kẹt (hoặc đã kích lại xong), 1 = lỗi dùng/công cụ, 2 = GitHub đang sự cố,
#           3 = đã kích lại nhưng sau 3 phút vẫn chưa có run (xem docs/vi/SU-CO-CI.md mục 2 bước 3).
set -euo pipefail

REPO="${REPO:-tsumind-org/tsufiles}"
GH_USER="${GH_USER:-tsudev-tsudev}"
CHO_PHUT="${CHO_PHUT:-10}"
LAM=0
CHI_PR=""
for a in "$@"; do
  case "$a" in
    --lam) LAM=1 ;;
    -h|--help) sed -n '2,20p' "$0"; exit 0 ;;
    ''|*[!0-9]*) echo "LỖI: tham số lạ: $a" >&2; exit 1 ;;
    *) CHI_PR="$a" ;;
  esac
done

for c in gh curl python3; do
  command -v "$c" >/dev/null || { echo "LỖI: thiếu $c" >&2; exit 1; }
done
GH_TOKEN="$(gh auth token --user "$GH_USER")"
export GH_TOKEN

# 1. Trạng thái GitHub (không cần token).
trang_thai="$(curl -fsS --max-time 15 https://www.githubstatus.com/api/v2/summary.json | python3 -I -c '
import json, sys
d = json.load(sys.stdin)
quan_trong = {"Actions", "Webhooks", "Git Operations", "Pull Requests", "API Requests"}
loi = ["%s=%s" % (c["name"], c["status"]) for c in d["components"] if c["name"] in quan_trong and c["status"] != "operational"]
su_co = [i["name"] for i in d.get("incidents", []) if i.get("status") != "resolved"]
print("; ".join(loi + ["sự cố: " + s for s in su_co]))
' || echo "không đọc được githubstatus.com")"
if [[ -n "$trang_thai" ]]; then
  echo "GitHub đang sự cố: $trang_thai"
  echo "=> Không kích lại. Ghi một dòng vào logs/STATE.md, làm việc khác, chạy lại script khi GitHub hết sự cố."
  exit 2
fi
echo "GitHub: mọi thành phần liên quan đều operational."

# 2. PR mở của tài khoản agent mà commit đầu không có run/check nào.
# Lấy MỌI PR mở rồi lọc theo tên tác giả (không dùng --author @me: lọc đó đi qua chỉ mục tìm kiếm, chậm/thiếu đúng lúc
# GitHub sự cố). Chỉ đếm run của GitHub Actions: check của ứng dụng ngoài (GitGuardian...) vẫn có khi Actions sập.
toi=$(gh api user -q .login)
mapfile -t prs < <(gh api "repos/$REPO/pulls?state=open&per_page=100" \
  -q ".[] | select(.user.login == \"$toi\") | [.number, .head.sha, .updated_at] | @tsv")
bay_gio=$(date -u +%s)
ket=()
for dong in "${prs[@]}"; do
  IFS=$'\t' read -r so sha cap_nhat <<<"$dong"
  [[ -n "$CHI_PR" && "$so" != "$CHI_PR" ]] && continue
  tuoi=$(( (bay_gio - $(date -u -d "$cap_nhat" +%s)) / 60 ))
  runs=$(gh api "repos/$REPO/actions/runs?head_sha=$sha&per_page=1" -q '.total_count')
  checks=$(gh api "repos/$REPO/commits/$sha/check-runs?per_page=1" -q '.total_count')
  if [[ "$runs" == 0 ]]; then
    if (( tuoi >= CHO_PHUT )); then
      echo "KẸT  #$so (${sha:0:8}): 0 run Actions ($checks check ứng dụng ngoài) sau $tuoi phút"
      ket+=("$so:$sha")
    else
      echo "chờ  #$so (${sha:0:8}): chưa có run, mới $tuoi phút (< $CHO_PHUT)"
    fi
  else
    echo "ổn   #$so (${sha:0:8}): $runs run, $checks check"
  fi
done

if (( ${#ket[@]} == 0 )); then
  echo "Không có PR kẹt."
  exit 0
fi
if (( LAM == 0 )); then
  echo "=> Chạy lại với --lam để đóng rồi mở lại các PR kẹt (GitHub phát lại sự kiện pull_request)."
  exit 0
fi

# 3. Kích lại: đóng + mở lại (không đổi mã, không tạo commit, không chạy lại CI của PR khác).
for muc in "${ket[@]}"; do
  so="${muc%%:*}"
  gh pr close "$so" -R "$REPO" --comment "Kích lại CI: sự kiện pull_request bị rơi khi GitHub sự cố (tools/kich-lai-ci.sh, docs/vi/SU-CO-CI.md)." >/dev/null
  gh pr reopen "$so" -R "$REPO" >/dev/null
  echo "đã đóng + mở lại #$so"
done

# 4. Kiểm chứng: trong 3 phút phải thấy run cho commit đầu.
con_ket=0
for muc in "${ket[@]}"; do
  so="${muc%%:*}"; sha="${muc#*:}"
  thay=0
  for _ in 1 2 3 4 5 6; do
    sleep 30
    if [[ "$(gh api "repos/$REPO/actions/runs?head_sha=$sha&per_page=1" -q '.total_count')" != 0 ]]; then thay=1; break; fi
  done
  if (( thay )); then
    echo "ĐẠT  #$so: đã có run."
  else
    echo "VẪN KẸT #$so sau 3 phút - xem docs/vi/SU-CO-CI.md mục 2 bước 3 (commit rỗng, rồi báo chủ dự án)."
    con_ket=1
  fi
done
(( con_ket )) && exit 3
exit 0
