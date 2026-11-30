#!/bin/sh
set -eu

# TsuFiles Linux standalone installer.
# Supports first-time installation and in-place upgrade (--upgrade).
# Preserves downloaded conversion engines (~/.local/share/TsuFiles/engines) and user settings (~/.config/TsuFiles; 2.4.0-vn.*: Filee, moved by the app).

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

upgrade=0

for arg do
    case "$arg" in
        --upgrade|-u)
            upgrade=1
            ;;
        --help|-h)
            say "Cách dùng: $0 [--upgrade|-u]" "Usage: $0 [--upgrade|-u]"
            exit 0
            ;;
        *)
            say "Tùy chọn không hợp lệ: $arg" "Unknown option: $arg" >&2
            say "Cách dùng: $0 [--upgrade|-u]" "Usage: $0 [--upgrade|-u]" >&2
            exit 1
            ;;
    esac
done

source_dir=$(CDPATH='' cd -- "$(dirname -- "$0")" && pwd -P)
data_dir=${XDG_DATA_HOME:-"$HOME/.local/share"}
install_dir="$data_dir/filee/application"
bin_dir="$HOME/.local/bin"
desktop_file="$data_dir/applications/com.tsumind.tsufiles.desktop"
# Launchers of earlier versions, named after their app id: 2.4.1-vn.* (com.tsudev.tsufiles, before TM7 B8) and # TMNC-EXCEPTION: B8
# 2.4.0-vn.* (Filee's com.filee.app). Removed when they carry our X-Filee-Managed mark.
legacy_desktop_files="com.tsudev.tsufiles.desktop com.filee.app.desktop" # TMNC-EXCEPTION: tệp của bản cũ (B8)
gnome_extension_id="tsufiles-donut@tsumind.com"
gnome_extension_dir="$data_dir/gnome-shell/extensions/$gnome_extension_id"
# Extensions of earlier versions, newest first: 2.4.1-vn.* (tsufiles-donut@tsudev.com, before TM7 B8) and 2.4.0-vn.*
# (the upstream's filee-donut@filee.sh). An upgrade replaces the one it finds with ours and keeps it on or off.
legacy_gnome_extension_ids="tsufiles-donut@tsudev.com filee-donut@filee.sh" # TMNC-EXCEPTION: UUID của bản cũ (B8)
is_gnome=false
if printf '%s' "${XDG_CURRENT_DESKTOP:-}" | tr ':' '\n' | grep -qi '^GNOME$'; then
    is_gnome=true
fi

# The GNOME Shell extension folder is ours when it is a real folder whose .filee-package marker says com.filee.app.
gnome_extension_is_ours() {
    [ -d "$gnome_extension_dir" ] && [ ! -L "$gnome_extension_dir" ] \
        && [ -f "$gnome_extension_dir/.filee-package" ] && [ ! -L "$gnome_extension_dir/.filee-package" ] \
        && [ "$(tr -d '\r\n' < "$gnome_extension_dir/.filee-package" 2>/dev/null || true)" = 'com.filee.app' ]
}

# Puts the extension bundled with the installed app in place, replacing only a folder that carries our marker. The
# new copy is staged first, so a failed copy leaves the previous extension as it was.
copy_gnome_extension() {
    work=$(mktemp -d "$data_dir/filee/.gnome-extension.XXXXXX") || return 1
    if ! cp -R "$install_dir/gnome/$gnome_extension_id" "$work/new" \
        || ! printf '%s\n' 'com.filee.app' > "$work/new/.filee-package" \
        || ! mkdir -p "$(dirname -- "$gnome_extension_dir")"; then
        rm -rf "$work"
        return 1
    fi
    if [ -e "$gnome_extension_dir" ] || [ -L "$gnome_extension_dir" ]; then
        if ! gnome_extension_is_ours || ! mv "$gnome_extension_dir" "$work/old"; then
            rm -rf "$work"
            return 1
        fi
    fi
    if ! mv "$work/new" "$gnome_extension_dir"; then
        if [ -d "$work/old" ]; then
            mv "$work/old" "$gnome_extension_dir" || true
        fi
        rm -rf "$work"
        return 1
    fi
    rm -rf "$work"
}

# Asks GNOME Shell to enable the extension. Only a first install does this; an upgrade leaves the user's choice alone
# (an upgrade from 2.4.0-vn.* carries the old extension's choice over to the renamed one). With "remove", takes the old
# extension's id out of the list instead.
enable_gnome_extension() {
    command -v gsettings >/dev/null 2>&1 || return 0
    enabled=$(gsettings get org.gnome.shell enabled-extensions 2>/dev/null || true)
    [ -n "$enabled" ] || return 0
    updated=$(python3 - "$enabled" "${1:-$gnome_extension_id}" "${2:-add}" <<'PY'
import ast
import sys

try:
    extensions = ast.literal_eval(sys.argv[1].removeprefix("@as "))
except (SyntaxError, ValueError):
    raise SystemExit(0)
if not isinstance(extensions, list) or not all(isinstance(item, str) for item in extensions):
    raise SystemExit(0)
if sys.argv[3] == "remove":
    extensions = [item for item in extensions if item != sys.argv[2]]
elif sys.argv[2] not in extensions:
    extensions.append(sys.argv[2])
print("[" + ", ".join("'" + item.replace("'", "\\'") + "'" for item in extensions) + "]")
PY
    ) || return 0
    if [ -n "$updated" ]; then
        gsettings set org.gnome.shell enabled-extensions "$updated" >/dev/null 2>&1 || true
    fi
}

# True when an extension folder of an earlier TsuFiles is in place: a real folder with our marker.
legacy_gnome_extension_is_ours() {
    [ -d "$1" ] && [ ! -L "$1" ] && [ -f "$1/.filee-package" ] \
        && [ "$(tr -d '\r\n' < "$1/.filee-package" 2>/dev/null || true)" = 'com.filee.app' ]
}

# Validate required tools and incoming payload files before doing anything.
command -v python3 >/dev/null 2>&1 || {
    say "Cần Python 3 để cài TsuFiles." "Python 3 is required to install TsuFiles." >&2
    exit 1
}


if [ ! -f "$source_dir/TsuFiles" ] || [ ! -x "$source_dir/TsuFiles" ]; then
    say "Gói cài không hợp lệ: thiếu $source_dir/TsuFiles hoặc tệp không chạy được." "Payload validation failed: $source_dir/TsuFiles is missing or not executable." >&2
    exit 1
fi

if [ ! -f "$source_dir/tsufiles-cli" ] || [ ! -x "$source_dir/tsufiles-cli" ]; then
    say "Gói cài không hợp lệ: thiếu $source_dir/tsufiles-cli hoặc tệp không chạy được." "Payload validation failed: $source_dir/tsufiles-cli is missing or not executable." >&2
    exit 1
fi

# A first install on GNOME replaces an extension folder only when it carries our marker.
if [ "$upgrade" -eq 0 ] && [ "$is_gnome" = true ] && [ -d "$source_dir/gnome/$gnome_extension_id" ] \
    && { [ -e "$gnome_extension_dir" ] || [ -L "$gnome_extension_dir" ]; } && ! gnome_extension_is_ours; then
    say "Đã có một extension GNOME không do TsuFiles cài tại $gnome_extension_dir. Hãy xóa hoặc đổi tên nó trước khi cài TsuFiles." "A GNOME extension that TsuFiles didn't install exists at $gnome_extension_dir. Remove or rename it before installing TsuFiles."
    exit 1
fi

if [ "$upgrade" -eq 0 ]; then
    # First-time installation: refuse to overwrite an existing installation or files.
    if [ -e "$install_dir" ] || [ -L "$install_dir" ]; then
        say "Đã có bản cài tại $install_dir. Hãy chạy uninstall.sh của bản đó trước." "An installation already exists at $install_dir. Run its uninstall.sh first."
        exit 1
    fi
    if [ -e "$bin_dir/tsufiles" ] || [ -L "$bin_dir/tsufiles" ]; then
        say "$bin_dir/tsufiles đã tồn tại. Hãy xóa hoặc đổi tên nó trước khi cài TsuFiles." "$bin_dir/tsufiles already exists. Remove or rename it before installing TsuFiles."
        exit 1
    fi
    if [ -e "$desktop_file" ] || [ -L "$desktop_file" ]; then
        say "$desktop_file đã tồn tại. Hãy xóa hoặc đổi tên nó trước khi cài TsuFiles." "$desktop_file already exists. Remove or rename it before installing TsuFiles."
        exit 1
    fi

    mkdir -p "$data_dir/filee" "$bin_dir" "$data_dir/applications"
    cp -R "$source_dir" "$install_dir"
    printf '%s\n' 'com.filee.app' > "$install_dir/.filee-package"
    rm -f "$install_dir/.filee-upgrade-token"
    ln -s "$install_dir/tsufiles-cli" "$bin_dir/tsufiles"
else
    # Upgrade existing installation: verify it is genuine and safely swap in place.
    if [ ! -d "$install_dir" ] || [ -L "$install_dir" ]; then
        say "Không tìm thấy bản cài nào tại $install_dir để nâng cấp." "No existing installation found at $install_dir to upgrade." >&2
        exit 1
    fi

    marker_file="$install_dir/.filee-package"
    if [ ! -f "$marker_file" ]; then
        say "Không nâng cấp được: $install_dir thiếu tệp đánh dấu .filee-package." "Cannot upgrade: $install_dir is missing the .filee-package marker." >&2
        exit 1
    fi

    marker=$(tr -d '\r\n' < "$marker_file" 2>/dev/null || true)
    if [ "$marker" != "com.filee.app" ]; then
        say "Không nâng cấp được: $install_dir không do TsuFiles cài." "Cannot upgrade: $install_dir was not installed by TsuFiles." >&2
        exit 1
    fi

    # Tell running instance to save and exit cleanly before touching files.
    # TsuFiles: 2.4.0-vn.* runs as Filee (from 2.4.1 Filee is a launcher that starts TsuFiles).
    running_app="$install_dir/TsuFiles"
    [ -x "$running_app" ] || running_app="$install_dir/Filee"
    if [ -x "$running_app" ]; then
        if ! "$running_app" --quit; then
            say "Không đóng được TsuFiles đang chạy. Hãy thoát TsuFiles rồi thử lại." "Could not gracefully shut down the running TsuFiles instance. Please exit TsuFiles and try again." >&2
            exit 1
        fi
    fi

    # Generate a unique transaction ID for this upgrade session using PID and random bytes.
    # This prevents collisions with any concurrent installer or pre-existing backup artifacts.
    token_rand=$(od -vN 8 -An -tx1 /dev/urandom 2>/dev/null | tr -d ' \n' || true)
    tx_id="$$-${token_rand:-$(date +%s)}"
    staging_dir="$data_dir/filee/.staging-$tx_id"
    backup_dir="$data_dir/filee/.backup-$tx_id"
    failed_dir="$data_dir/filee/.failed-$tx_id"
    upgrade_token="filee-upgrade-$tx_id"
    activated=0

    # Ensure transaction paths are completely distinct and do not collide with pre-existing files.
    if [ -e "$staging_dir" ] || [ -e "$backup_dir" ] || [ -e "$failed_dir" ]; then
        say "Phát hiện xung đột đường dẫn tạm tại $data_dir/filee. Hãy thử lại." "Transaction path conflict detected at $data_dir/filee. Please retry." >&2
        exit 1
    fi

    mkdir -p "$data_dir/filee" "$bin_dir" "$data_dir/applications"
    mkdir "$staging_dir"

    # Copy incoming payload into staging (preserves source_dir without moving/deleting it).
    cp -R "$source_dir/." "$staging_dir/"
    printf '%s\n' 'com.filee.app' > "$staging_dir/.filee-package"
    printf '%s\n' "$upgrade_token" > "$staging_dir/.filee-upgrade-token"
    chmod +x "$staging_dir/TsuFiles" "$staging_dir/tsufiles-cli"
    # The launcher the 2.4.0-vn.1 updater starts after this script (ADR-0003 section 5).
    if [ -f "$staging_dir/Filee" ]; then chmod +x "$staging_dir/Filee"; fi

    # Validate the staged files before moving the existing installation aside.
    if [ ! -x "$staging_dir/TsuFiles" ] || [ ! -x "$staging_dir/tsufiles-cli" ]; then
        rm -rf "$staging_dir"
        say "Bản chuẩn bị nâng cấp không hợp lệ." "Staged payload validation failed." >&2
        exit 1
    fi

    # Rollback trap: handles catchable signals and script aborts.
    # Ensures $backup_dir is restored if anything fails during replacement.
    rollback_and_cleanup() {
        exit_code=$?
        if [ -d "$backup_dir" ]; then
            # If new files were activated into $install_dir, verify that $install_dir
            # actually contains this run's upgrade token before moving it aside.
            # This prevents another process or symlink swap from causing cleanup
            # to remove anything other than this process's failed payload.
            if [ "$activated" -eq 1 ] && [ -d "$install_dir" ] && [ ! -L "$install_dir" ]; then
                token_file="$install_dir/.filee-upgrade-token"
                if [ -f "$token_file" ] && [ ! -L "$token_file" ]; then
                    token=$(tr -d '\r\n' < "$token_file" 2>/dev/null || true)
                    if [ "$token" = "$upgrade_token" ]; then
                        # Token verified: safely move the failed payload aside to quarantine.
                        # Ensure $failed_dir does not already exist so mv performs a clean rename,
                        # and never fall back to recursive deletion if quarantine move fails.
                        if [ ! -e "$failed_dir" ] && mv "$install_dir" "$failed_dir" 2>/dev/null; then
                            # Re-verify token inside quarantined directory before deletion (TOCTOU mitigation).
                            # If ownership, symlink checks, or token match fail, keep $failed_dir intact.
                            q_token_file="$failed_dir/.filee-upgrade-token"
                            if [ -d "$failed_dir" ] && [ ! -L "$failed_dir" ] && [ -f "$q_token_file" ] && [ ! -L "$q_token_file" ]; then
                                q_token=$(tr -d '\r\n' < "$q_token_file" 2>/dev/null || true)
                                if [ "$q_token" = "$upgrade_token" ]; then
                                    rm -rf "$failed_dir" 2>/dev/null || true
                                fi
                            fi
                        fi
                    fi
                fi
            fi

            if [ ! -d "$install_dir" ] && mv "$backup_dir" "$install_dir" 2>/dev/null; then
                say "Nâng cấp thất bại. Đã khôi phục bản TsuFiles trước đó." "Update failed. Restored the previous TsuFiles installation." >&2
                if [ -d "$failed_dir" ]; then
                    say "Các tệp của lần nâng cấp lỗi được cách ly và giữ lại tại: $failed_dir" "Quarantined failed update files preserved at: $failed_dir" >&2
                fi
            else
                say "NGHIÊM TRỌNG: Nâng cấp thất bại và không tự khôi phục được." "CRITICAL: Update failed and automatic rollback could not complete." >&2
                say "Bản cài trước của bạn vẫn được giữ tại: $backup_dir" "Your previous installation is preserved at: $backup_dir" >&2
                if [ -d "$install_dir" ]; then
                    say "Có một thư mục dở dang hoặc không hợp lệ tại: $install_dir" "A partial or invalid directory exists at: $install_dir" >&2
                    say "Để tự khôi phục, hãy kiểm tra rồi xóa hoặc đổi tên '$install_dir', sau đó chạy:" "To restore manually, inspect and remove or rename '$install_dir', then run:" >&2
                    printf '%s\n' "  mv '$backup_dir' '$install_dir'" >&2
                else
                    say "Để tự khôi phục, chạy: mv '$backup_dir' '$install_dir'" "To restore manually, run: mv '$backup_dir' '$install_dir'" >&2
                fi
                if [ -d "$failed_dir" ]; then
                    say "Các tệp của lần nâng cấp lỗi được cách ly và giữ lại tại: $failed_dir" "Quarantined failed update files preserved at: $failed_dir" >&2
                fi
            fi
        fi
        rm -rf "$staging_dir" 2>/dev/null || true
        exit "$exit_code"
    }
    trap rollback_and_cleanup EXIT INT TERM HUP

    # Note on atomicity and crash recovery:
    # Individual filesystem renames (rename syscall) are atomic in POSIX.
    # However, replacing a non-empty directory on Linux requires two renames:
    #   1. mv "$install_dir" "$backup_dir"
    #   2. mv "$staging_dir" "$install_dir"
    # The two-step sequence as a whole is not a single atomic transaction.
    # There is a brief window between step 1 and step 2 where $install_dir does
    # not exist. Catchable signals (SIGINT, SIGTERM, SIGHUP) and script errors
    # are handled by the rollback trap above, which immediately restores $backup_dir.
    # If uncatchable termination (SIGKILL) or sudden hardware power loss occurs
    # during this brief window, automatic traps cannot run; the previous installation
    # remains safe in $backup_dir and can be restored manually.

    # Move active installation to backup.
    mv "$install_dir" "$backup_dir"

    # Activate new installation from staging.
    if ! mv "$staging_dir" "$install_dir"; then
        exit 1
    fi
    activated=1

    # Post-swap validation: ensure new installation is active and healthy.
    if [ ! -x "$install_dir/TsuFiles" ] || [ ! -x "$install_dir/tsufiles-cli" ] || [ ! -f "$install_dir/.filee-package" ]; then
        say "Bản vừa thay thế không vượt qua kiểm tra. Đang khôi phục..." "Activated installation failed post-swap validation. Rolling back..." >&2
        exit 1
    fi

    # Success: disarm the rollback trap before removing the old version backup.
    trap - EXIT INT TERM HUP
    rm -rf "$backup_dir"
    rm -f "$install_dir/.filee-upgrade-token"

    # Refresh launcher symlink (using -f to overwrite existing link atomically).
    ln -sf "$install_dir/tsufiles-cli" "$bin_dir/tsufiles"
    # TsuFiles 2.4.1 (ADR-0003): the command is "tsufiles" now, with no "filee" alias. Remove the old link, only when
    # it is ours (it pointed at this installation's filee-cli, which the upgrade just replaced).
    if [ -L "$bin_dir/filee" ] && [ "$(readlink "$bin_dir/filee")" = "$install_dir/filee-cli" ]; then
        rm -f -- "$bin_dir/filee"
    fi
fi

# GNOME Shell extension. A first install puts it in place on GNOME and asks GNOME to enable it. An upgrade refreshes
# a copy that TsuFiles installed, and on GNOME adds a missing one without enabling it (the Triggers page says how).
gnome_extension_note=''
legacy_gnome_enabled=false
legacy_gnome_replaced=false
for legacy_gnome_extension_id in $legacy_gnome_extension_ids; do
    legacy_gnome_extension_dir="$data_dir/gnome-shell/extensions/$legacy_gnome_extension_id"
    if [ -d "$install_dir/gnome/$gnome_extension_id" ] && legacy_gnome_extension_is_ours "$legacy_gnome_extension_dir"; then
        if command -v gsettings >/dev/null 2>&1 \
            && gsettings get org.gnome.shell enabled-extensions 2>/dev/null | grep -qF "'$legacy_gnome_extension_id'"; then
            legacy_gnome_enabled=true
        fi
        if command -v gnome-extensions >/dev/null 2>&1; then
            gnome-extensions disable "$legacy_gnome_extension_id" >/dev/null 2>&1 || true
        fi
        enable_gnome_extension "$legacy_gnome_extension_id" remove
        rm -rf -- "$legacy_gnome_extension_dir"
        legacy_gnome_replaced=true
    fi
done
if [ -d "$install_dir/gnome/$gnome_extension_id" ]; then
    if gnome_extension_is_ours; then
        gnome_extension_note=updated
    elif { [ "$is_gnome" = true ] || [ "$legacy_gnome_replaced" = true ]; } \
        && [ ! -e "$gnome_extension_dir" ] && [ ! -L "$gnome_extension_dir" ]; then
        gnome_extension_note=added
    elif [ "$is_gnome" = true ]; then
        say "Giữ nguyên $gnome_extension_dir: thư mục này không do TsuFiles cài." "Left $gnome_extension_dir as it is: TsuFiles didn't install it." >&2
    fi
    if [ -n "$gnome_extension_note" ]; then
        if copy_gnome_extension; then
            if { [ "$upgrade" -eq 0 ] && [ "$is_gnome" = true ]; } || [ "$legacy_gnome_enabled" = true ]; then
                enable_gnome_extension
            fi
        else
            gnome_extension_note=''
            say "Không cài được extension GNOME tại $gnome_extension_dir." "Could not install the GNOME extension at $gnome_extension_dir." >&2
        fi
    fi
fi

# Update desktop launcher.
for legacy_desktop_file in $legacy_desktop_files; do
    legacy_desktop_file="$data_dir/applications/$legacy_desktop_file"
    if [ -f "$legacy_desktop_file" ] && [ ! -L "$legacy_desktop_file" ] \
        && grep -q '^X-Filee-Managed=true$' "$legacy_desktop_file"; then
        rm -f -- "$legacy_desktop_file"
    fi
done
python3 - "$install_dir" "$desktop_file" <<'PY'
import pathlib
import sys

app, desktop = map(pathlib.Path, sys.argv[1:])
def quoted_exec(value):
    value = value.replace('%', '%%')
    for character in ('\\', '"', '`', '$'):
        value = value.replace(character, '\\' + character)
    return '"' + value.replace('\\', '\\\\').replace('\n', '\\n').replace('\r', '\\r') + '"'

def desktop_value(value):
    return str(value).replace('\\', '\\\\').replace('\n', '\\n').replace('\r', '\\r')

desktop.write_text(
    # TsuFiles: tên hiển thị trong trình đơn ứng dụng.
    '[Desktop Entry]\nType=Application\nName=TsuFiles\n'
    'Comment=Convert files with TsuFiles\nComment[vi]=Chuyển đổi tệp bằng TsuFiles\n'
    f'Exec={quoted_exec(str(app / "TsuFiles"))} --convert %F\n'
    f'Icon={desktop_value(app / "tsufiles.png")}\n'
    'Terminal=false\nCategories=Utility;\nStartupWMClass=TsuFiles\nX-Filee-Managed=true\n', encoding='utf-8')
PY

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database "$data_dir/applications" 2>/dev/null || true
fi

if [ "$upgrade" -eq 1 ]; then
    say "Đã nâng cấp TsuFiles tại $install_dir." "Upgraded TsuFiles at $install_dir."
else
    say "Đã cài TsuFiles tại $install_dir" "Installed TsuFiles at $install_dir"
    say "Dòng lệnh: $bin_dir/tsufiles (thêm $bin_dir vào PATH nếu cần)." "CLI: $bin_dir/tsufiles (add $bin_dir to PATH if needed)."
fi

if [ -n "$gnome_extension_note" ] && [ "$upgrade" -eq 0 ] && [ "$is_gnome" = true ]; then
    say 'GNOME Wayland: hãy bật "TsuFiles donut at the cursor" trong Extensions.' \
        'GNOME Wayland: enable "TsuFiles donut at the cursor" in Extensions.'
    say 'Đăng xuất rồi đăng nhập lại nếu chưa thấy extension. Sau đó giữ Ctrl và kéo một tệp trong Files.' \
        'Sign out and sign in if the extension is not listed yet. Then hold Ctrl and drag a file in Files.'
    say 'Không cần quyền quản trị hay nhóm input. Xem GNOME-WAYLAND.md.' \
        'No administrator access or input group is required. See GNOME-WAYLAND.md.'
elif [ "$gnome_extension_note" = added ]; then
    say 'GNOME Wayland: đã thêm extension "TsuFiles donut at the cursor". Hãy đăng xuất, đăng nhập lại rồi bật nó trong Extensions.' 'GNOME Wayland: added the "TsuFiles donut at the cursor" extension. Sign out and sign in, then enable it in Extensions.'
elif [ "$gnome_extension_note" = updated ]; then
    say 'GNOME: đã cập nhật extension "TsuFiles donut at the cursor". Hãy đăng xuất, đăng nhập lại để GNOME Shell nạp bản mới.' 'GNOME: updated the "TsuFiles donut at the cursor" extension. Sign out and sign in so GNOME Shell loads it.'
fi
