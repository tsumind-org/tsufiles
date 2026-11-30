#!/bin/sh
set -eu

# TsuFiles: thông báo theo ngôn ngữ hệ thống (PRODUCT_POLICY mục 1, giống dòng lệnh): TSUFILES_LANG=vi|en thắng; không
# thì LC_ALL/LC_MESSAGES/LANG là tiếng Việt => tiếng Việt, ngoài ra tiếng Anh. say "<vi>" "<en>".
tsufiles_lang() {
    case "$(printf '%s' "${TSUFILES_LANG:-}" | tr '[:upper:]' '[:lower:]')" in
        vi|vi-vn|vietnamese) printf 'vi'; return ;;
        en|en-us|english) printf 'en'; return ;;
    esac
    case "${LC_ALL:-${LC_MESSAGES:-${LANG:-}}}" in
        vi|vi[-_.@]*) printf 'vi' ;;
        *) printf 'en' ;;
    esac
}
say() {
    [ "$(tsufiles_lang)" = vi ] || shift
    printf '%s\n' "$1"
}

data_dir=${XDG_DATA_HOME:-"$HOME/.local/share"}
install_dir="$data_dir/filee/application"
desktop_file="$data_dir/applications/com.tsumind.tsufiles.desktop"
gnome_extension_id="tsufiles-donut@tsumind.com"
python3 - "$data_dir" "$install_dir" "$(tsufiles_lang)" <<'PY'
import pathlib
import sys

# TsuFiles: ngôn ngữ do tsufiles_lang chọn (vi | en).
EN = sys.argv[3] != 'vi'

root, target = map(pathlib.Path, sys.argv[1:3])
expected = root.resolve() / 'filee' / 'application'
if target.is_symlink() or target.resolve() != expected:
    raise SystemExit('Refusing to remove an installation outside its expected directory.' if EN else 'Từ chối gỡ: bản cài nằm ngoài thư mục dự kiến.')
if (target / '.filee-package').read_text(encoding='utf-8').strip() != 'com.filee.app':
    raise SystemExit('The directory is not an installation created by TsuFiles.' if EN else 'Thư mục này không phải bản cài do TsuFiles tạo.')
PY
# TsuFiles: an installation of 2.4.0-vn.* has Filee only.
if [ -x "$install_dir/TsuFiles" ]; then "$install_dir/TsuFiles" --uninstall-cleanup; else "$install_dir/Filee" --uninstall-cleanup; fi
# Earlier versions named the extension differently: 2.4.1-vn.* (before TM7 B8) and 2.4.0-vn.*.
for extension_id in "$gnome_extension_id" tsufiles-donut@tsudev.com filee-donut@filee.sh; do # TMNC-EXCEPTION: UUID cũ (B8)
    extension_dir="$data_dir/gnome-shell/extensions/$extension_id"
    if [ -f "$extension_dir/.filee-package" ] && [ "$(cat "$extension_dir/.filee-package")" = 'com.filee.app' ]; then
        if command -v gnome-extensions >/dev/null 2>&1; then
            gnome-extensions disable "$extension_id" >/dev/null 2>&1 || true
        fi
        rm -rf -- "$extension_dir"
    fi
done
if [ -L "$HOME/.local/bin/tsufiles" ] && [ "$(readlink "$HOME/.local/bin/tsufiles")" = "$install_dir/tsufiles-cli" ]; then
    rm -- "$HOME/.local/bin/tsufiles"
fi
# TsuFiles 2.4.0-vn.*: the command was "filee".
if [ -L "$HOME/.local/bin/filee" ] && [ "$(readlink "$HOME/.local/bin/filee")" = "$install_dir/filee-cli" ]; then
    rm -- "$HOME/.local/bin/filee"
fi
# Earlier versions named the launcher com.tsudev.tsufiles.desktop (2.4.1-vn.*) and com.filee.app.desktop (2.4.0-vn.*). # TMNC-EXCEPTION: B8
for launcher in "$desktop_file" "$data_dir/applications/com.tsudev.tsufiles.desktop" "$data_dir/applications/com.filee.app.desktop"; do # TMNC-EXCEPTION: B8
    if [ -f "$launcher" ] && grep -q '^X-Filee-Managed=true$' "$launcher"; then
        rm -- "$launcher"
    fi
done
rm -rf -- "$install_dir"
say 'Đã gỡ TsuFiles. Cài đặt và các tệp đã chuyển đổi của bạn vẫn được giữ.' 'TsuFiles was removed. Your settings and conversion results were kept.'
