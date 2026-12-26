#!/usr/bin/env python3
r"""check-doc-tep-bi-mat.py - script trong repo không đọc thẳng tệp token `~/.config/tsumind/*.env` (ADR-0058, SECURITY_BASELINE.md mục 12.7).

Token lấy từ kho bằng `tsu-kv chay <bó> -- <lệnh>`. Cổng dò đường dẫn tệp token trong mã, workflow và script có dòng `#!` được git theo dõi, kể cả ghép bằng
`os.path.join`, `Path / ...` và biến thư mục của shell trong cùng tệp.
Bỏ qua: `.standards/`, chú thích, dòng chỉ in hướng dẫn, lệnh `tsu-kv so-sanh|nap|tao-tep-nhap`, tệp chìa mở kho `bws-*.env` (ngoại lệ 1 của ADR-0058).
Không thấy: đường dẫn ghép từ biến của Python/JS hay từ tệp khác. Cổng bắt lỗi vô ý, không phải rào chống cố tình lách.

Dòng nhắc tới tệp mà không đọc: ghi `TEP-TOKEN-NGOAI-LE: <lý do>` ở cuối dòng đó.
Miễn trừ tạm: tệp `.standards-tep-bi-mat-bo-qua` ở gốc repo, mỗi dòng `<đường dẫn> | <lý do> | <hạn YYYY-MM-DD>`, hạn tối đa 90 ngày kể từ hôm nay.
Khoá ký, khoá sao lưu (ngoại lệ 2, 3 của ADR-0058): `<đường dẫn> | khoa-ky: <lý do> | khong-han`.

Dùng: python3 -I check-doc-tep-bi-mat.py [--root THƯ_MỤC]      Mã thoát: 0 đạt, 1 còn vi phạm hoặc miễn trừ sai, 2 lỗi dùng.
"""
import sys; sys.dont_write_bytecode = True  # noqa: E702
import argparse
import datetime
import os
import re
import subprocess

BO_QUA = ".standards-tep-bi-mat-bo-qua"
DUOI = re.compile(r"(\.(sh|bash|zsh|py|mjs|cjs|js|ts|mts|ps1|rb|ya?ml|toml)|(^|/)(package\.json|Makefile|justfile))$")
TEN = r"(?P<tep>[^\s\"'`;|&)<>]*?\.env)(?![\w.])"
NOI = r"['\"`]\s*[,/]\s*['\"`]"  # os.path.join("a", "b"), Path("a") / "b"
MAU = [
    re.compile(r"\.config\}?[/\\]+(?:tsumind|tsudev)[/\\]+" + TEN),
    re.compile(r"\.config(?:" + NOI + r"|[/\\]+)(?:tsumind|tsudev)" + NOI + TEN),
]
GAN_THU_MUC = re.compile(r"\b([A-Za-z_]\w*)=[\"']?[^\s\"']*\.config\}?/+(?:tsumind|tsudev)/?[\"']?\s*(?:$|;|&&)")  # D="$HOME/.config/tsumind"
CHU_THICH = {"js": re.compile(r"^\s*(//|\*|/\*)"), "khac": re.compile(r"^\s*(#|<#|REM\b)")}
CUOI_DONG = re.compile(r"\s#\s.*$")
JS = re.compile(r"\.(mjs|cjs|js|ts|mts)$")
HUONG_DAN = re.compile(r"^\s*(echo|printf)\s+(\"[^\"`$]*(\$HOME[^\"`$]*)?\"|'[^']*')\s*(>&2)?\s*$")  # chỉ in lời hướng dẫn
QUA_KHO = re.compile(r"\btsu-kv(?:\.py)?\s[^;|&]{0,200}?\b(?:so-sanh|nap|tao-tep-nhap)\b[^;|&]*")  # chỉ cắt đúng lệnh này, phần còn lại của dòng vẫn dò
DAI_TOI_DA = 5000  # dòng dài hơn là mã đã nén, không dò
MIEN_DONG = re.compile(r"TEP-TOKEN-NGOAI-LE:\s*\S.{8,}")
CHIA_KHO = re.compile(r"(^|/)bws-[^/]*\.env$")
HAN_TOI_DA = 90


def doc_mien_tru(root, hom_nay):
    ok, loi = set(), []
    p = os.path.join(root, BO_QUA)
    if not os.path.isfile(p):
        return ok, loi
    with open(p, encoding="utf-8") as f:
        for n, dong in enumerate(f, 1):
            s = dong.strip()
            if not s or s.startswith("#"):
                continue
            o = [x.strip() for x in s.split("|")]
            try:
                duong, ly_do, han = o
                han = datetime.date.max if han == "khong-han" else datetime.date.fromisoformat(han)
            except ValueError:
                loi.append(f"{BO_QUA}:{n}: phải là `<đường dẫn> | <lý do> | <YYYY-MM-DD>`")
                continue
            if len(ly_do) < 10 or not ly_do.partition("khoa-ky:")[2 if ly_do.startswith("khoa-ky:") else 0].strip():
                loi.append(f"{BO_QUA}:{n}: thiếu lý do")
            elif han == datetime.date.max:
                if ly_do.startswith("khoa-ky:"):
                    ok.add(duong)
                else:
                    loi.append(f"{BO_QUA}:{n}: `khong-han` chỉ dành cho khoá ký, khoá sao lưu (lý do bắt đầu bằng `khoa-ky:`)")
            elif han < hom_nay:
                loi.append(f"{BO_QUA}:{n}: miễn trừ của {duong} đã hết hạn {han:%d/%m/%Y}")
            elif (han - hom_nay).days > HAN_TOI_DA:
                loi.append(f"{BO_QUA}:{n}: hạn quá {HAN_TOI_DA} ngày")
            else:
                ok.add(duong)
    return ok, loi


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=".")
    ap.add_argument("--hom-nay", type=datetime.date.fromisoformat, default=datetime.date.today(), help=argparse.SUPPRESS)
    a = ap.parse_args()
    r = subprocess.run(["git", "-C", a.root, "ls-files", "-z"], capture_output=True, text=True)
    if r.returncode != 0:
        print("không phải repo git")
        return 2
    mien, loi = doc_mien_tru(a.root, a.hom_nay)
    dem = 0
    for tep in r.stdout.split("\0"):
        p = os.path.join(a.root, tep)
        if not tep or tep.startswith(".standards/") or tep in mien or os.path.islink(p) or not os.path.isfile(p):
            continue
        if not DUOI.search(tep):
            if "." in os.path.basename(tep):
                continue
            with open(p, "rb") as f:
                if f.read(2) != b"#!":
                    continue
        with open(p, encoding="utf-8", errors="replace") as f:
            cac_dong = [d if len(d) <= DAI_TOI_DA else "" for d in f.read().splitlines()]
        js = bool(JS.search(tep))
        thu_muc = {m.group(1) for d in cac_dong if not js and ".config" in d for m in GAN_THU_MUC.finditer(d)}
        mau = MAU + ([re.compile(r"\$\{?(?:" + "|".join(sorted(thu_muc)) + r")\}?/+" + TEN)] if thu_muc else [])
        for n, dong in enumerate(cac_dong, 1):
            if CHU_THICH["js" if js else "khac"].match(dong) or HUONG_DAN.match(dong) or MIEN_DONG.search(dong):
                continue
            ma = QUA_KHO.sub("", dong if js else CUOI_DONG.sub("", dong))
            for ten in sorted({m.group("tep") for x in mau for m in x.finditer(ma)}):
                if not CHIA_KHO.search("/" + ten):
                    loi.append(f"{tep}:{n}: {ten}")
                    dem += 1
    if loi:
        print(f"{len(loi)} chỗ cần sửa ({dem} chỗ đọc thẳng tệp token) - đổi sang `tsu-kv chay <bó> -- <lệnh>`")
        print("\n".join(loi))
        return 1
    print("không script nào đọc thẳng tệp token" + (f" (miễn trừ {len(mien)} tệp)" if mien else ""))
    return 0


if __name__ == "__main__":
    sys.exit(main())
