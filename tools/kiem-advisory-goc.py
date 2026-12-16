#!/usr/bin/env python3
"""So advisory đã công bố + bản phát hành mới nhất của dự án gốc với docs/upstream-advisories.json (ADR-0002 mục 4).

Dùng: python3 -I tools/kiem-advisory-goc.py <advisories.json> <ban-moi-nhat> [--danh-sach docs/upstream-advisories.json]
  <advisories.json>: kết quả `gh api /repos/<gốc>/security-advisories?state=published`
  <ban-moi-nhat>: thẻ bản phát hành mới nhất của dự án gốc (vd. v2.6.0)
In bản Markdown những gì cần xem; thoát 0 khi không có gì mới, 10 khi có advisory mới hoặc bản gốc mới (1 là mã Python tự thoát khi lỗi), 2 khi dữ liệu hỏng.
Chỉ đọc tệp, không gọi mạng, không ghi gì.
"""
import argparse
import json
import re
import sys


def main() -> int:
    p = argparse.ArgumentParser()
    p.add_argument("advisories")
    p.add_argument("ban_moi_nhat")
    p.add_argument("--danh-sach", default="docs/upstream-advisories.json")
    a = p.parse_args()
    try:
        with open(a.advisories, encoding="utf-8") as f:
            cong_bo = json.load(f)
        with open(a.danh_sach, encoding="utf-8") as f:
            danh_sach = json.load(f)
        da_xu_ly = {x["ghsa"] for x in danh_sach["advisories"]}
        moi = [x for x in cong_bo if x["ghsa_id"] not in da_xu_ly]
    except (OSError, ValueError, KeyError, TypeError) as e:
        print(f"Dữ liệu hỏng: {type(e).__name__}: {e}")
        return 2
    if not isinstance(cong_bo, list):
        print("Dữ liệu hỏng: kết quả API không phải danh sách")
        return 2

    dong = []
    for x in sorted(moi, key=lambda x: x.get("published_at") or ""):
        url = str(x.get("html_url", "")).replace("\n", " ")
        muc = str(x.get("severity", "?")).replace("\n", " ")
        # Tóm tắt do người ngoài viết: chỉ để đọc, rút gọn một dòng, bỏ ký tự Markdown dễ gây hiểu lầm.
        tom_tat = " ".join(str(x.get("summary", "")).split())[:160].replace("`", "'").replace("|", "/").replace("@", "@\u200b").replace("#", "#\u200b")
        dong.append(f"- `{x['ghsa_id']}` mức **{muc}** ({x.get('published_at', '?')}): {tom_tat} - {url}")
    ban_cu = danh_sach.get("ban_goc_da_ra", "")
    ban_moi = a.ban_moi_nhat.strip()
    if not re.fullmatch(r"v?[0-9A-Za-z.+-]{1,40}", ban_moi):
        print("Dữ liệu hỏng: tên bản phát hành không đúng khuôn")
        return 2
    if ban_moi != ban_cu:
        dong.append(f"- Bản gốc mới `{ban_moi}` (đã rà tới `{ban_cu}`): đọc CHANGELOG + commit có tính bảo mật (fix/harden/limit/budget) "
                    "chạm mã TsuFiles còn giữ.")
    if not dong:
        print("Không có advisory hay bản gốc mới.")
        return 0
    print("\n".join(dong))
    return 10


if __name__ == "__main__":
    sys.exit(main())
