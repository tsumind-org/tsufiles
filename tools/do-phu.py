#!/usr/bin/env python3
"""Gộp các tệp cobertura của `dotnet test --collect "Code Coverage;Format=cobertura"` thành độ phủ dòng lệnh của mã sản phẩm.

Một assembly xuất hiện trong nhiều lượt test; dòng tính là đã phủ khi BẤT KỲ lượt nào chạy qua. Không tính dự án test và mã sinh (obj/).
Dùng: python3 -I tools/do-phu.py <thư mục kết quả> [--nguong 80]   (thoát 1 khi dưới ngưỡng, 2 khi thiếu số đo)
"""
import argparse
import glob
import os
import sys
import xml.etree.ElementTree as ET
from collections import defaultdict


def gop(tep):
    dong = defaultdict(dict)
    for t in tep:
        for goi in ET.parse(t).getroot().iter("package"):
            ten = goi.get("name", "").replace("\\", "/").rsplit("/", 1)[-1].lower()
            if ten.endswith((".dll", ".exe")):
                ten = ten[:-4]
            if not ten.startswith("tsufiles") or ".tests" in ten:
                continue
            for lop in goi.iter("class"):
                nguon = lop.get("filename", "").replace("\\", "/").lower()
                if "/obj/" in nguon:
                    continue
                for d in lop.findall("lines/line"):
                    khoa = (nguon, int(d.get("number")))
                    dong[ten][khoa] = dong[ten].get(khoa, False) or int(d.get("hits")) > 0
    return dong


def main():
    p = argparse.ArgumentParser()
    p.add_argument("thu_muc")
    p.add_argument("--nguong", type=float)
    p.add_argument("--can", action="append", default=[], help="assembly bắt buộc có số đo (lặp lại được)")
    a = p.parse_args()
    dong = gop(glob.glob(os.path.join(a.thu_muc, "**", "*.cobertura.xml"), recursive=True))
    chung = {}   # tệp nguồn liên kết vào hai assembly chỉ tính một lần ở dòng Tổng
    for v in dong.values():
        for khoa, phu in v.items():
            chung[khoa] = chung.get(khoa, False) or phu
    tong = len(chung)
    if not tong:
        print("Không có số đo độ phủ nào", file=sys.stderr)
        return 2
    thieu = [t for t in a.can if not dong.get(t.lower())]
    if thieu:
        print("Thiếu số đo của: " + ", ".join(thieu) + " - không tính tổng", file=sys.stderr)
        return 2
    print("| Assembly | Dòng | Đã phủ |\n| --- | ---: | ---: |")
    for ten, v in sorted(dong.items()):
        print(f"| {ten} | {len(v)} | {100 * sum(v.values()) / len(v):.1f}% |")
    phu = 100 * sum(chung.values()) / tong
    print(f"| **Tổng** | {tong} | **{phu:.1f}%** |")
    return 1 if a.nguong is not None and phu < a.nguong else 0


if __name__ == "__main__":
    sys.exit(main())
