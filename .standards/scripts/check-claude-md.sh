#!/usr/bin/env bash
# check-claude-md.sh - cổng 5w (ADR-0061, KN-0099): repo có AGENTS.md thì phải có CLAUDE.md nhập nó.
# Vì sao: Claude Code chỉ tự đọc AGENTS.md khi không có CLAUDE.md nào ở thư mục làm việc hoặc phía trên. Máy có ~/projects/CLAUDE.md
# thì repo chỉ có AGENTS.md bị bỏ qua, không có cảnh báo.
# Chạy: bash scripts/check-claude-md.sh [--root DIR]. Mã thoát: 0 đạt, 1 có lỗi, 2 gọi sai, 3 chỉ LƯU Ý (AGENTS.md dài).
set -u
root=.
case "${1:-}" in
  "") ;;
  --root) root="${2:?thiếu thư mục}" ;;
  *) echo "đối số lạ: $1 (dùng --root DIR)" >&2; exit 2 ;;
esac
cd "$root" || exit 2
[ -f AGENTS.md ] || { echo "repo không có AGENTS.md ở gốc"; exit 0; }

mau="mẫu: templates/CLAUDE.downstream.md của bộ quy ước"
loi=()
if [ -L CLAUDE.md ]; then
  loi+=("CLAUDE.md là symlink: dùng tệp thật có dòng đứng riêng @AGENTS.md, vì bản clone trên Windows có thể không giữ symlink ($mau)")
elif [ ! -f CLAUDE.md ]; then
  loi+=("có AGENTS.md mà thiếu CLAUDE.md ở gốc repo ($mau)")
else
  # Bỏ CR và BOM để không báo sai. Dòng nhập trong khối mã hay chú thích HTML không tính; khối mã chỉ đóng bằng hàng rào cùng ký tự, đủ dài.
  if ! tr -d '\r' < CLAUDE.md | sed $'1s/^\xEF\xBB\xBF//' | awk '
    { t=$0; gsub(/^[ \t]+|[ \t]+$/, "", t) }
    k { if (length(t) >= n && t ~ ("^" c "+$")) k=0; next }
    cm { if (t ~ /-->/) cm=0; next }
    t ~ /^(```|~~~)/ { c=substr(t,1,1); n=0; while (substr(t,n+1,1) == c) n++; k=1; next }
    t ~ /^<!--/ { if (t !~ /-->/) cm=1; next }
    /^@(\.\/)?AGENTS\.md[ \t]*$/ { thay=1 }
    END { exit !thay }'; then
    loi+=("CLAUDE.md không có dòng đứng riêng @AGENTS.md (đầu dòng, ngoài khối mã và chú thích) để nạp AGENTS.md ($mau)")
  fi
  # Trùng = phần lớn dòng dài của AGENTS.md chép lại trong CLAUDE.md; so nguyên tệp thì sót bản chép chỉ khác tiêu đề.
  read -r chung tong < <(tr -d '\r' < AGENTS.md | awk 'NR==FNR{a[$0]; next} length($0)>=40{t++; if ($0 in a) c++} END{print c+0, t+0}' <(tr -d '\r' < CLAUDE.md) -)
  if [ "$tong" -ge 5 ] && [ $((chung * 2)) -ge "$tong" ]; then
    loi+=("CLAUDE.md chép lại AGENTS.md ($chung/$tong dòng dài trùng); giữ nội dung ở AGENTS.md, CLAUDE.md chỉ nhập")
  fi
  if git rev-parse --git-dir >/dev/null 2>&1 && ! git ls-files --error-unmatch CLAUDE.md >/dev/null 2>&1; then
    loi+=("CLAUDE.md chưa được thêm vào git")
  fi
fi
if [ "${#loi[@]}" -gt 0 ]; then printf '%s\n' "${loi[@]}"; exit 1; fi
dong=$(wc -l < AGENTS.md)
if [ "$dong" -gt 200 ]; then
  echo "AGENTS.md dài $dong dòng (nên dưới 200): chuyển phần của một vùng mã sang .claude/rules/*.md có paths:"
  exit 3
fi
echo "CLAUDE.md nhập AGENTS.md ($dong dòng)"
