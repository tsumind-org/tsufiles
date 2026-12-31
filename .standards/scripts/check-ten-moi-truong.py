#!/usr/bin/env python3
"""Tên GitHub Environment trong workflow phải thuộc bộ chuẩn (ADR-0063, NAMING_CONVENTION.md mục 20.1).

  check-ten-moi-truong.py [--root DIR]    in từng chỗ lệch; mã 0 đạt, 1 có tên ngoài bộ, 2 không kiểm được

Chỉ đọc `.github/workflows/*.yml`. Tên viết bằng biểu thức `${{ ... }}` không suy ra được nên bỏ qua và báo số lượng.
"""
import argparse
import pathlib
import re
import sys

CHUAN = re.compile(r"^(release(-[a-z0-9]+)*|production|versions|staging|preview)$")
NGOAI_LE = {"github-pages", "bot", "apple", "packages"}  # ADR-0063 mục 2.1
KHOA = re.compile(r"^(\s*)environment:\s*(.*?)\s*$")
TEN = re.compile(r"^(\s*)name:\s*(.*?)\s*$")


def gia_tri(s: str) -> str:
    s = re.sub(r"(^|\s)#.*$", "", s).strip()
    m = re.fullmatch(r"\{.*?\bname:\s*([^,}]+).*\}", s)
    return (m.group(1) if m else s).strip().strip("'\"")


def ten_trong(noi_dung: str):
    """Sinh (số dòng, tên) cho mỗi `environment:` ở dạng chuỗi, dạng {name: x} hoặc dạng khối có `name:`."""
    dong = noi_dung.splitlines()
    for i, l in enumerate(dong):
        m = KHOA.match(l)
        if not m:
            continue
        ten = gia_tri(m.group(2))
        if ten:
            yield i + 1, ten
            continue
        for j in range(i + 1, len(dong)):
            if not dong[j].strip() or dong[j].lstrip().startswith("#"):
                continue
            if len(dong[j]) - len(dong[j].lstrip()) <= len(m.group(1)):
                break
            n = TEN.match(dong[j])
            if n:
                yield j + 1, gia_tri(n.group(2))
                break


def ky_tren_may(noi_dung: str):
    """Job giữ Environment ký mà `runs-on` có thể trỏ về máy chạy CI tự host (ADR-0064 mục 2.3)."""
    for khoi in re.split(r"(?m)^(?=  [A-Za-z0-9_-]+:\s*(?:#.*)?$)", noi_dung):
        sach = "\n".join(x for x in khoi.splitlines() if not x.lstrip().startswith("#"))
        ky = any(re.match(r"release(-|$)", t) or t == "packages" or "${{" in t for _, t in ten_trong(sach))
        noi = re.search(r"(?m)^\s*runs-on:[ \t]*(.*?)\s*$", sach)
        # Job ký chỉ được ghi tên máy GitHub thẳng: biểu thức, danh sách hay nhiều dòng đều không suy ra được nơi chạy.
        if ky and noi and not re.fullmatch(r"['\"]?(ubuntu|windows|macos)-[A-Za-z0-9.-]+['\"]?(\s+#.*)?", noi.group(1)):
            yield khoi.split(":", 1)[0].strip()


def main() -> int:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--root", default=".")
    goc = pathlib.Path(p.parse_args().root)
    lech, dung, bieu_thuc, tren_may = [], set(), 0, []
    try:
        for f in sorted((goc / ".github/workflows").glob("*.y*ml")):
            noi_dung = f.read_text(encoding="utf-8", errors="replace")
            tren_may += [f"{f.relative_to(goc)} job `{j}`" for j in ky_tren_may(noi_dung)]
            for so, ten in ten_trong(noi_dung):
                if "${{" in ten:
                    bieu_thuc += 1
                elif CHUAN.match(ten) or ten in NGOAI_LE:
                    dung.add(ten)
                else:
                    lech.append(f"{f.relative_to(goc)}:{so} `{ten}`")
    except OSError as e:
        print(f"không đọc được workflow: {e}")
        return 2
    them = f"; {bieu_thuc} tên là biểu thức, không kiểm" if bieu_thuc else ""
    if tren_may:
        print("job ký không được chạy trên máy tự host (ADR-0064): " + ", ".join(tren_may))
        return 1
    if lech:
        print("tên Environment ngoài bộ chuẩn: " + ", ".join(lech) + them)
        return 1
    print("tên Environment đúng bộ chuẩn: " + (", ".join(sorted(dung)) or "không dùng Environment nào") + them)
    return 0


if __name__ == "__main__":
    sys.exit(main())
