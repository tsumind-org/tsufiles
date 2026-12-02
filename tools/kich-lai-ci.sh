#!/usr/bin/env bash
# TsuFiles: phát hiện PR mở mà GitHub Actions KHÔNG chạy (sự kiện pull_request bị rơi khi GitHub sự cố Webhooks/Actions)
# rồi kích lại. Quy trình đầy đủ: docs/vi/SU-CO-CI.md.
#
# Cách dùng:
#   tools/kich-lai-ci.sh            # chỉ báo (mặc định, không đổi gì)
#   tools/kich-lai-ci.sh --lam      # kích lại mọi PR kẹt
#   tools/kich-lai-ci.sh --lam 194  # chỉ PR 194
#
# Cách kích lại (--lam):
#   - GitHub ổn: đóng rồi mở lại PR => sự kiện pull_request phát lại (run mang ngữ cảnh PR).
#   - GitHub còn sự cố Webhooks/Actions: chạy tay các workflow tạo check bắt buộc còn thiếu (CHECKS, mặc định ci.yml +
#     security.yml) bằng `gh workflow run --ref <nhánh>`: đi qua API, không qua hàng đợi webhook, run gắn SHA đầu nhánh
#     nên ruleset tính (tsulink KN3, 03/12/2026). Cần workflow của nhánh có `workflow_dispatch:`.
#
# An toàn: chỉ xét PR của tài khoản agent (GH_USER, mặc định tsudev-tsudev) đứng yên quá CHO_PHUT phút (mặc định 10)
# mà commit đầu 0 run Actions. Không bao giờ gộp, không --admin, không đổi ruleset; token chỉ qua biến.
#
# Mã thoát: 0 = không có PR kẹt (hoặc đã kích lại xong), 1 = lỗi dùng/công cụ, 2 = GitHub đang sự cố (chế độ chỉ báo),
#           3 = đã kích lại nhưng sau 3 phút vẫn chưa có run (xem docs/vi/SU-CO-CI.md mục 2 bước 3).
set -euo pipefail

REPO="${REPO:-tsumind-org/tsufiles}"
GH_USER="${GH_USER:-tsudev-tsudev}"
CHO_PHUT="${CHO_PHUT:-10}"
# workflow=tên check đánh dấu workflow đó đã chạy cho commit (job đầu, có ngay khi run bắt đầu). Kiểm qua check-runs
# theo tên vì bộ lọc head_sha của API runs trễ đúng lúc GitHub sự cố. "build" của ci.yml chỉ có sau các job nó cần, nên
# dùng "changes". Ruleset bắt buộc: "build" (ci.yml), "Quét lộ bí mật (gitleaks)" (security.yml).
CHECKS="${CHECKS:-ci.yml=changes;security.yml=Quét lộ bí mật (gitleaks)}"
co_check() { # $1 sha, $2 tên check => in số check-run cùng tên
  gh api -X GET "repos/$REPO/commits/$1/check-runs" -f check_name="$2" -q '.total_count' 2>/dev/null || echo 0
}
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
su_co=0
if [[ -n "$trang_thai" ]]; then
  su_co=1
  echo "GitHub đang sự cố: $trang_thai"
  if (( LAM == 0 )); then
    echo "=> Ghi một dòng vào logs/STATE.md. --lam sẽ chạy tay workflow (gh workflow run) thay cho đóng/mở lại PR."
  fi
else
  echo "GitHub: mọi thành phần liên quan đều operational."
fi

# 2. PR mở của tài khoản agent mà commit đầu không có run/check nào.
# Lấy MỌI PR mở rồi lọc theo tên tác giả (không dùng --author @me: lọc đó đi qua chỉ mục tìm kiếm, chậm/thiếu đúng lúc
# GitHub sự cố). Chỉ đếm run của GitHub Actions: check của ứng dụng ngoài (GitGuardian...) vẫn có khi Actions sập.
toi=$(gh api user -q .login)
mapfile -t prs < <(gh api "repos/$REPO/pulls?state=open&per_page=100" \
  -q ".[] | select(.user.login == \"$toi\") | [.number, .head.sha, .updated_at, .head.ref] | @tsv")
bay_gio=$(date -u +%s)
ket=()
for dong in "${prs[@]}"; do
  IFS=$'\t' read -r so sha cap_nhat nhanh <<<"$dong"
  [[ -n "$CHI_PR" && "$so" != "$CHI_PR" ]] && continue
  tuoi=$(( (bay_gio - $(date -u -d "$cap_nhat" +%s)) / 60 ))
  # Kẹt khi BẤT KỲ workflow tạo check bắt buộc nào chưa có run cho commit đầu (một workflow chạy tay được, workflow kia
  # chưa có workflow_dispatch thì PR vẫn thiếu check).
  thieu=""
  IFS=';' read -ra cap <<<"$CHECKS"
  for c in "${cap[@]}"; do
    [[ "$(co_check "$sha" "${c#*=}")" == 0 ]] && thieu+="${c%%=*} "
  done
  checks=$(gh api "repos/$REPO/commits/$sha/check-runs?per_page=1" -q '.total_count')
  if [[ -n "$thieu" ]]; then
    if (( tuoi >= CHO_PHUT )); then
      echo "KẸT  #$so (${sha:0:8}): chưa có run của ${thieu% } ($checks check) sau $tuoi phút"
      ket+=("$so:$sha:$nhanh")
    else
      echo "chờ  #$so (${sha:0:8}): chưa có run của ${thieu% }, mới $tuoi phút (< $CHO_PHUT)"
    fi
  else
    echo "ổn   #$so (${sha:0:8}): đủ workflow bắt buộc, $checks check"
  fi
done

if (( ${#ket[@]} == 0 )); then
  echo "Không có PR kẹt."
  exit 0
fi
if (( LAM == 0 )); then
  echo "=> Chạy lại với --lam để kích lại các PR kẹt."
  (( su_co )) && exit 2
  exit 0
fi

# 3. Kích lại (không đổi mã, không tạo commit, không chạy lại CI của PR khác).
for muc in "${ket[@]}"; do
  IFS=: read -r so sha nhanh <<<"$muc"
  if (( su_co )); then
    IFS=';' read -ra cap <<<"$CHECKS"
    for c in "${cap[@]}"; do
      wf="${c%%=*}"
      [[ "$(co_check "$sha" "${c#*=}")" != 0 ]] && continue
      if gh workflow run "$wf" -R "$REPO" --ref "$nhanh" >/dev/null 2>&1; then
        echo "đã chạy tay $wf cho #$so (nhánh $nhanh)"
      else
        echo "KHÔNG chạy tay được $wf cho #$so: workflow của nhánh thiếu workflow_dispatch hoặc API lỗi"
      fi
    done
  else
    gh pr close "$so" -R "$REPO" --comment "Kích lại CI: sự kiện pull_request bị rơi khi GitHub sự cố (tools/kich-lai-ci.sh, docs/vi/SU-CO-CI.md)." >/dev/null
    gh pr reopen "$so" -R "$REPO" >/dev/null
    echo "đã đóng + mở lại #$so"
  fi
done

# 4. Kiểm chứng: trong 3 phút phải thấy run cho commit đầu.
con_ket=0
for muc in "${ket[@]}"; do
  IFS=: read -r so sha _ <<<"$muc"
  thay=0
  for _ in 1 2 3 4 5 6; do
    sleep 30
    du=1
    IFS=';' read -ra cap <<<"$CHECKS"
    for c in "${cap[@]}"; do
      [[ "$(co_check "$sha" "${c#*=}")" == 0 ]] && du=0
    done
    if (( du )); then thay=1; break; fi
  done
  if (( thay )); then
    echo "ĐẠT  #$so: mọi workflow bắt buộc đã có run."
  else
    echo "VẪN KẸT #$so sau 3 phút - xem docs/vi/SU-CO-CI.md mục 2 bước 3 (commit rỗng, rồi báo chủ dự án)."
    con_ket=1
  fi
done
(( con_ket )) && exit 3
exit 0
