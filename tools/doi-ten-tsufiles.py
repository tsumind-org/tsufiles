#!/usr/bin/env python3
"""TsuFiles: đổi tên mã nguồn sang TsuFiles (ADR-0002 hard fork, ADR-0003 tên sản phẩm) - lặp lại an toàn.

Nhận cả tên upstream (`Filee.*`, `Filee*`) lẫn tên trung gian của P5a (`Tsudev.Files.*`, `TsudevFiles*`,
`tsudev-files.slnx`) và đổi thẳng sang `TsuFiles.*`, `TsuFiles*`, `TsuFiles.slnx`. Từ T3b-1 (bản 2.4.1) đổi cả biến
môi trường `FILEE_*` -> `TSUFILES_*` (không giữ tên cũ, ADR-0003). Các định danh lúc chạy khác (tệp chạy
Filee.exe/filee-cli, AppGuid, COM/Explorer, GNOME, bundle macOS) cần di trú cho bản đã cài, đổi tay ở các PR T3b.

Dùng:
  python3 -I tools/doi-ten-tsufiles.py            đổi tên cả repo (git mv + sửa nội dung)
  python3 -I tools/doi-ten-tsufiles.py --kiem     chỉ liệt kê chỗ còn tên cũ (thoát 1 nếu còn)
  python3 -I tools/doi-ten-tsufiles.py --tep A B  chỉ sửa nội dung các tệp chỉ định (bản vá lấy từ upstream)
"""

import pathlib
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent

# Dự án .NET: Filee.<X> / Tsudev.Files.<X> -> TsuFiles.<X>
PROJECTS = ("App", "Cli", "Core", "Engines", "Platform", "Setup")
NS = re.compile(r"\b(?:Filee|Tsudev\.Files)\.(" + "|".join(PROJECTS) + r")\b")

# Định danh C#/MSBuild mang tiền tố Filee (không phải định danh lúc chạy).
IDENTIFIERS = (
    "FileeJsonContext", "FileeUpdatePublicKey", "FileeRelease", "FileeExpectedPublisher", "FileeExpectedIssuer",
    "FileeExpectedSignerKeys", "FileeCheckExpectedPublisher", "FileeRepositoryUrl", "FileeFontCollectionTests",
    "FileeFontCollection", "FileeSetupPublish", "FileeNativeWayland", "FileeServicesProvider",
    "FileeRemoveNativeSymbols", "FileeRaiseTopmostTestWindow", "FileeMoveToActiveSpaceTestWindow",
    "FileeKeyWindowTestWindow", "FileeOnDemand", "FileeGlyphless", "FileeCmyk", "FileeTests",
)
_SUFFIXES = "|".join(sorted((i[len("Filee"):] for i in IDENTIFIERS), key=len, reverse=True))
IDENT = re.compile(r"\b(?:Filee|TsudevFiles)(" + _SUFFIXES + r")\b")

# Biến môi trường (T3b-1): FILEE_DATA_DIR -> TSUFILES_DATA_DIR, ...
ENV = re.compile(r"\b_?FILEE_(?=[A-Z0-9])")

SOLUTIONS_OLD, SOLUTION_NEW = ("Filee.slnx", "tsudev-files.slnx"), "TsuFiles.slnx"

# Lịch sử và tài liệu bản quyền giữ nguyên chữ cũ.
SKIP_PREFIXES = (".standards/", "logs/", "docs/adr/", "CHANGELOG.md", "LICENSE", "THIRD-PARTY-NOTICES.md",
                 "tools/doi-ten-tsufiles.py", ".standards-upstream", ".gitleaksignore",
                 # Nguyên văn có chủ đích (HD-0217): tuyên bố liên tục khoá sẽ được KÝ (chữ cũ là sự thật lịch sử) và bản
                 # chép từng ký tự mã trình cập nhật 2.4.x đã nằm trên máy người dùng.
                 "docs/key-continuity/tsufiles.json", "tests/TsuFiles.App.Tests/LegacyUpdaterCompatTests.cs")
TEXT_SUFFIXES = {".cs", ".csproj", ".props", ".targets", ".slnx", ".axaml", ".xaml", ".json", ".jsonc", ".xml", ".yml",
                 ".yaml", ".ps1", ".psm1", ".sh", ".py", ".md", ".txt", ".plist", ".resx", ".manifest", ".js", ".mjs",
                 ".ts", ".astro", ".toml", ".editorconfig", ".runsettings", ".c", ".h", ".rc", ".def", ".iss", ".cmd",
                 ".bat", ".desktop", ".css", ".html", ".svg", ".config", ".in", ".patch", ".diff", ""}


def git(*args: str) -> str:
    return subprocess.run(["git", *args], cwd=ROOT, check=True, capture_output=True, text=True).stdout


def tracked() -> list[str]:
    return [p for p in git("ls-files", "-z").split("\0") if p]


def eligible(path: str) -> bool:
    if path.startswith(SKIP_PREFIXES):
        return False
    p = pathlib.Path(path)
    return p.suffix.lower() in TEXT_SUFFIXES or p.name in (".editorconfig", ".gitattributes", "CODEOWNERS")


def solution(text: str) -> str:
    for old in SOLUTIONS_OLD:
        text = re.sub(r"(?<![\w.-])" + re.escape(old), SOLUTION_NEW, text)
    return text


def rewrite(text: str) -> str:
    text = NS.sub(lambda m: "TsuFiles." + m.group(1), text)
    text = IDENT.sub(lambda m: "TsuFiles" + m.group(1), text)
    text = ENV.sub(lambda m: m.group(0).replace("FILEE_", "TSUFILES_"), text)
    return solution(text)


def new_path(path: str) -> str:
    return IDENT.sub(lambda m: "TsuFiles" + m.group(1), solution(NS.sub(lambda m: "TsuFiles." + m.group(1), path)))


def fix_content(paths: list[str]) -> int:
    changed = 0
    for path in paths:
        f = ROOT / path
        if not f.is_file() or not eligible(path):
            continue
        raw = f.read_bytes()
        try:
            text = raw.decode("utf-8")
        except UnicodeDecodeError:
            continue
        new = rewrite(text)
        if new != text:
            f.write_bytes(new.encode("utf-8"))
            changed += 1
    return changed


def main() -> int:
    args = sys.argv[1:]
    if args[:1] == ["--kiem"]:
        left = [p for p in tracked() if eligible(p) and (ROOT / p).is_file()
                and (NS.search(p) or (rewrite(t := (ROOT / p).read_text("utf-8", errors="ignore")) != t))]
        for p in left:
            print(p)
        return 1 if left else 0
    if args[:1] == ["--tep"]:
        print(f"đã sửa {fix_content(args[1:])} tệp")
        return 0
    if args:
        # Cờ lạ (vd. --help) không được rơi xuống chế độ đổi tên toàn repo (git mv hàng loạt) - bẫy gặp 08/12/2026.
        print(__doc__)
        print(f"Cờ không hỗ trợ: {' '.join(args)} (có: --kiem, --tep <tệp...>, hoặc không cờ để đổi tên toàn repo)", file=sys.stderr)
        return 2

    moves = [(p, new_path(p)) for p in tracked() if new_path(p) != p]
    for old, new in moves:
        (ROOT / new).parent.mkdir(parents=True, exist_ok=True)
        git("mv", old, new)
    print(f"đã chuyển {len(moves)} tệp")
    print(f"đã sửa nội dung {fix_content(tracked())} tệp")
    return 0


if __name__ == "__main__":
    sys.exit(main())
