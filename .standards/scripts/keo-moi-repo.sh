#!/usr/bin/env bash
# keo-moi-repo.sh - cập nhật MỌI repo trong ~/projects từ GitHub mà không trộn, không ghi đè (ADR-0040 mục 2.7, ADR-0055 mục 2.2).
# Bố cục: ~/projects/<owner>/<repo>. Chỉ `fetch --prune` rồi tua nhanh (ff-only) nhánh chính. KHÔNG BAO GIỜ merge tạo commit, rebase, reset,
# stash, đẩy, xoá nhánh hay đụng nhánh khác nhánh chính; không chạy hook của repo, không ghi đè tệp git bỏ qua (.env...). Gặp ca không chắc thì để nguyên và báo.
#
#   keo-moi-repo.sh            kéo mọi repo; chỉ in repo cần xem và một dòng tổng
#   keo-moi-repo.sh --thu      chỉ fetch và cho biết sẽ làm gì, không đổi tệp nào
#   keo-moi-repo.sh --goc DIR  thư mục khác thay cho ~/projects
#
# Mã thoát: 0 mọi repo đã mới; 1 có repo để nguyên cần xem (hoặc --thu thấy repo sẽ kéo); 2 có repo không kiểm được, không thấy repo nào, dùng sai.
set -uo pipefail
export GIT_TERMINAL_PROMPT=0 LC_ALL=C
unset GIT_DIR GIT_WORK_TREE GIT_INDEX_FILE
GOC="$HOME/projects"; THU=0; SONG_SONG=6; GIO_HAN=60

# Hook của repo (husky, lefthook) không được chạy khi kéo hàng loạt; cấu hình riêng của repo không được đổi cách kéo.
g() { git -c core.hooksPath=/dev/null -c submodule.recurse=false -c fetch.pruneTags=false -c remote.origin.pruneTags=false "$@"; }

mot_repo() { # <đường dẫn> <tên> <thử>: in "<MÃ>\t<tên>\t<lý do>"; mã: MOI KEO SE_KEO XEM LOI
  local d="$1" ten="$2" thu="$3" chinh dang cham rieng noi sua dau sub=""
  bao() { printf '%s\t%s\t%s\n' "$1" "$ten" "$2"; }
  git -C "$d" rev-parse --git-dir >/dev/null 2>&1 || { bao LOI "git không mở được repo (hỏng, hoặc khác chủ sở hữu)"; return; }
  git -C "$d" remote get-url origin >/dev/null 2>&1 || { bao XEM "không có remote origin"; return; }
  # Refspec ghi rõ + refmap rỗng: refspec riêng của repo (vd. heads:heads) không dời hay xoá được nhánh cục bộ.
  timeout "$GIO_HAN" git -c core.hooksPath=/dev/null -c fetch.pruneTags=false -c remote.origin.pruneTags=false -C "$d" fetch --quiet --prune \
    --no-recurse-submodules --refmap= origin '+refs/heads/*:refs/remotes/origin/*' </dev/null >/dev/null 2>&1 || { bao LOI "không fetch được (mạng hoặc quyền)"; return; }
  # Hỏi thẳng máy chủ: refs/remotes/origin/HEAD cục bộ giữ tên cũ sau khi nhánh chính đổi tên.
  chinh="$(timeout "$GIO_HAN" git -C "$d" ls-remote --symref origin HEAD </dev/null 2>/dev/null)" || { bao LOI "không hỏi được nhánh chính"; return; }
  chinh="$(sed -n 's#^ref: refs/heads/\(.*\)\tHEAD$#\1#p' <<<"$chinh")"
  [ -n "$chinh" ] && git -C "$d" show-ref -q --verify "refs/remotes/origin/$chinh" || { bao XEM "không rõ nhánh chính"; return; }
  git -C "$d" show-ref -q --verify "refs/heads/$chinh" || { bao XEM "nhánh chính trên GitHub là $chinh, máy chưa có nhánh này"; return; }
  cham="$(git -C "$d" rev-list --count "refs/heads/$chinh..refs/remotes/origin/$chinh")" || { bao XEM "không so được $chinh"; return; }
  rieng="$(git -C "$d" rev-list --count "refs/remotes/origin/$chinh..refs/heads/$chinh")" || { bao XEM "không so được $chinh"; return; }
  if [ "$rieng" -gt 0 ]; then bao XEM "$chinh có $rieng commit riêng, chậm $cham: đưa sang nhánh riêng rồi đẩy"; return; fi
  [ "$cham" -gt 0 ] || { bao MOI ""; return; }
  for dau in rebase-merge rebase-apply MERGE_HEAD CHERRY_PICK_HEAD REVERT_HEAD BISECT_LOG; do
    [ ! -e "$(git -C "$d" rev-parse --path-format=absolute --git-path "$dau")" ] || { bao XEM "chậm $cham, đang dở thao tác git ($dau)"; return; }
  done
  dang="$(git -C "$d" symbolic-ref --quiet --short HEAD 2>/dev/null)"
  if [ "$dang" = "$chinh" ]; then
    # Tệp đang sửa dở: có thể có phiên đang làm, không đổi mã dưới tay họ. Tệp mới chưa theo dõi thì git tự từ chối khi trùng đường dẫn.
    sua="$(git -C "$d" status --porcelain --untracked-files=no --ignore-submodules=all)" || { bao XEM "không đọc được trạng thái"; return; }
    [ -z "$sua" ] || { bao XEM "chậm $cham, có $(wc -l <<<"$sua") tệp đang sửa dở: để nguyên"; return; }
    [ "$thu" = 0 ] || { bao SE_KEO "chậm $cham"; return; }
    if g -C "$d" merge --quiet --ff-only --no-squash --no-autostash --no-overwrite-ignore "refs/remotes/origin/$chinh" </dev/null >/dev/null 2>&1; then
      [ "$(git -C "$d" ls-files -s | grep -c '^160000 ')" = 0 ] || sub="; có submodule, tự chạy git submodule update"
      bao KEO "$cham commit$sub"
    else bao XEM "chậm $cham, git từ chối tua nhanh (tệp chưa theo dõi hoặc bị bỏ qua trùng đường dẫn?)"; fi
  else
    noi="$(git -C "$d" worktree list --porcelain | grep -Fxc "branch refs/heads/$chinh")"
    [ "$noi" = 0 ] || { bao XEM "chậm $cham, $chinh đang mở ở worktree khác"; return; }
    [ "$thu" = 0 ] || { bao SE_KEO "chậm $cham"; return; }
    # Đang ở nhánh khác: chỉ dời con trỏ của nhánh chính; `fetch .` không có dấu + nên git từ chối khi không tua nhanh được.
    if g -C "$d" fetch --quiet --no-tags --refmap= . "refs/remotes/origin/$chinh:refs/heads/$chinh" >/dev/null 2>&1; then bao KEO "$cham commit (đang ở nhánh khác)"
    else bao XEM "chậm $cham, git từ chối tua nhanh"; fi
  fi
}

if [ "${1:-}" = "--mot-repo" ]; then mot_repo "$2" "$3" "$4"; exit 0; fi
while [ $# -gt 0 ]; do
  case "$1" in
    --thu) THU=1 ;;
    --goc) [ $# -ge 2 ] || { echo "Thiếu thư mục sau --goc" >&2; exit 2; }; GOC="$2"; shift ;;
    -h|--help) sed -n '2,11p' "$0" | cut -c3-; exit 0 ;;
    *) echo "Tham số lạ: $1" >&2; exit 2 ;;
  esac; shift
done
[ -d "$GOC" ] || { echo "Không có thư mục $GOC" >&2; exit 2; }
GOC="$(cd "$GOC" && pwd)"

# Bỏ symlink (tên cũ trỏ về repo mới) để không làm hai lần một repo; .git là tệp (worktree) thì đếm và báo riêng.
so="$(find "$GOC" -mindepth 3 -maxdepth 3 -type d -name .git -printf x | wc -c)" || { echo "Không đọc hết được $GOC, coi là chưa kiểm." >&2; exit 2; }
[ "$so" -gt 0 ] || { echo "Không thấy repo nào ở $GOC/<owner>/<repo>." >&2; exit 2; }
tach="$(find "$GOC" -mindepth 3 -maxdepth 3 -type f -name .git -printf '%P\n')"
[ -z "$tach" ] || echo "Bỏ qua (.git là tệp, worktree hoặc thư mục git tách rời): $(sed 's#/\.git$##' <<<"$tach" | paste -sd' ')"
kq="$(find "$GOC" -mindepth 3 -maxdepth 3 -type d -name .git -printf '%h\0' | sort -z |
  xargs -0 -r -P "$SONG_SONG" -I{} bash -c 'bash "$1" --mot-repo "$2" "${2#"$3"/}" "$4"' _ "$0" {} "$GOC" "$THU" | sort)"
dem() { grep -c "^$1"$'\t' <<<"$kq"; }
grep -vE $'^MOI\t' <<<"$kq" | grep . | tr '\t' ' '
moi=$(dem MOI); keo=$(dem KEO); se=$(dem SE_KEO); xem=$(dem XEM); loi=$(dem LOI)
echo "$so repo: $moi đã mới, $keo vừa kéo, $se sẽ kéo, $xem để nguyên cần xem, $loi không kiểm được."
[ $((moi + keo + se + xem + loi)) = "$so" ] || { echo "Có repo không cho kết quả, coi là chưa kiểm." >&2; exit 2; }
[ "$loi" = 0 ] || exit 2
[ $((xem + se)) = 0 ] && [ -z "$tach" ] || exit 1
