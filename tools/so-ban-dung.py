#!/usr/bin/env python3
"""So hai bản dựng cùng commit theo băm từng tệp (C1 `build_repeatable`, .github/workflows/dung-lap-lai.yml).

Dùng: so-ban-dung.py <lần 1.txt> <lần 2.txt>    mỗi dòng: "<sha256>  <đường dẫn>"
Thoát 0 khi hai danh sách giống hệt, 1 khi có tệp khác hoặc thiếu, 2 khi danh sách hỏng.
"""

import re
import sys

DONG = re.compile(r"([0-9a-f]{64})  (\S.*)")


def doc(duong_dan):
    tep = {}
    with open(duong_dan, encoding="utf-8-sig") as f:
        for so, dong in enumerate(f, 1):
            khop = DONG.fullmatch(dong.rstrip("\r\n"))
            if not khop or khop[2] in tep:
                raise ValueError(f"{duong_dan} dòng {so} hỏng hoặc lặp")
            tep[khop[2]] = khop[1]
    if not tep:
        raise ValueError(f"{duong_dan} không có tệp nào")
    return tep


def main(doi_so):
    if len(doi_so) != 2:
        print(__doc__)
        return 2
    try:
        mot, hai = map(doc, doi_so)
    except (OSError, ValueError) as loi:
        print(f"LỖI: {loi}")
        return 2
    tat_ca = sorted(mot.keys() | hai.keys())
    khac = [t for t in tat_ca if mot.get(t) != hai.get(t)]
    print(f"Giống từng byte: {len(tat_ca) - len(khac)}/{len(tat_ca)} tệp\n")
    for t in khac:
        print(f"- {'KHÁC' if t in mot and t in hai else 'CHỈ CÓ Ở MỘT LẦN'}: `{t}`")
    return 1 if khac else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
