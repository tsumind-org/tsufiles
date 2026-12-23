#!/usr/bin/env python3
"""Sinh manifest winget của TsuFiles từ packaging/package.json (PACKAGING.md mục 3, Phase CN2d).

Bộ cài Setup.exe, cài theo người dùng (Scope: user), im lặng bằng tham số kiểu Inno Setup. KHÔNG truyền /CURRENTUSER:
máy đã cài theo máy (/ALLUSERS) phải được Setup giữ phạm vi cũ (PreviousInstall.ScopeFor), không sinh mục cài thứ hai.

Dùng:
  python3 -I tools/winget-manifest.py --tag v26.12.1001 --sums <tệp SHA256SUMS> --ra <thư mục>
      ghi <thư mục>/manifests/<chữ đầu>/<nhà phát hành>/<tên>/<phiên bản>/ (3 tệp: version, installer, locale vi-VN)
  python3 -I tools/winget-manifest.py --kiem
      tự kiểm với dữ liệu giả (không mạng, không ghi ra ngoài thư mục tạm), thoát 0 khi đạt

Chỉ thư viện chuẩn. SHA-256 lấy từ SHA256SUMS của bản phát hành (PACKAGING.md mục 4 điểm 2), không chép tay.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PACKAGE = ROOT / "packaging" / "package.json"
MANIFEST_VERSION = "1.12.0"
SCHEMA = "https://aka.ms/winget-manifest.{kind}.1.12.0.schema.json"
DEFAULT_LOCALE = "vi-VN"  # ADR-0021 bộ quy ước: sản phẩm chỉ tiếng Việt
# Giá trị ReturnResponse winget 1.12 cho phép (schema installer).
RETURN_RESPONSES = {
    "packageInUse", "packageInUseByApplication", "installInProgress", "fileInUse", "missingDependency", "diskFull",
    "insufficientMemory", "invalidParameter", "noNetwork", "contactSupport", "rebootRequiredToFinish",
    "rebootRequiredForInstall", "rebootInitiated", "cancelledByUser", "alreadyInstalled", "downgrade", "blockedByPolicy",
    "systemNotSupported", "custom",
}


class Loi(Exception):
    pass


def q(value: str) -> str:
    """Chuỗi YAML trong ngoặc kép (JSON là tập con của YAML), an toàn với ký tự đặc biệt."""
    return json.dumps(value, ensure_ascii=False)


def doc_sums(text: str) -> dict[str, str]:
    """SHA256SUMS dạng `<64 hex>  <tên tệp>` (dấu * nhị phân tuỳ chọn)."""
    out: dict[str, str] = {}
    for line in text.splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        m = re.fullmatch(r"([0-9a-fA-F]{64})\s+\*?(\S.*)", line)
        if not m:
            raise Loi(f"SHA256SUMS: dòng không đúng dạng: {line[:80]}")
        out[m.group(2)] = m.group(1).upper()
    return out


def sinh(pk: dict, tag: str, sums: dict[str, str]) -> tuple[str, dict[str, str]]:
    """Trả (đường thư mục tương đối, {tên tệp: nội dung})."""
    ident = pk.get("winget", "")
    if not re.fullmatch(r"[A-Za-z0-9-]+\.[A-Za-z0-9.-]+", ident):
        raise Loi(f"package.json: mã winget không hợp lệ: {ident!r}")
    rel = pk["release"]
    # Nhóm có tên kiểu .NET/JS (?<ten>...) sang Python (?P<ten>...); không đụng lookbehind (?<= / (?<!.
    if not re.fullmatch(re.sub(r"\(\?<(?=[A-Za-z_])", "(?P<", rel["tagRegex"]), tag):
        raise Loi(f"thẻ {tag!r} không khớp release.tagRegex")
    # Setup ghi DisplayVersion = nguyên thẻ bỏ "v" (release.yml truyền GITHUB_REF_NAME.TrimStart('v'), vd. 26.12.1001).
    tag_version = tag[1:] if tag.startswith("v") else tag

    asset = pk["assets"]["windows-x64-installer"]
    wg = asset.get("winget")
    if not wg:
        raise Loi("package.json: assets.windows-x64-installer thiếu khối winget")
    file_name = asset["file"].replace("{tagVersion}", tag_version)
    sha = sums.get(file_name)
    if not sha:
        raise Loi(f"SHA256SUMS không có {file_name}")
    url = f"https://github.com/{rel['repo']}/releases/download/{tag}/{file_name}"
    # Trường hiển thị trên winget trỏ website (PRODUCT_POLICY 3.10 điểm 2, ADR-0036, HD-0220); InstallerUrl ở trên là lớp máy.
    license_url = f"{pk['homepage'].rstrip('/')}/license/#giay-phep-mit"
    notes_url = f"{pk['homepage'].rstrip('/')}/changelog/"
    publisher, name = ident.split(".", 1)
    loc = pk["description"]["vi"]
    hdr = "# Sinh tự động từ packaging/package.json bởi tools/winget-manifest.py - không sửa tay.\n"

    def head(kind: str) -> str:
        return f"{hdr}# yaml-language-server: $schema={SCHEMA.format(kind=kind)}\n\n"

    files: dict[str, str] = {}
    files[f"{ident}.yaml"] = head("version") + (
        f"PackageIdentifier: {ident}\n"
        f"PackageVersion: {q(tag_version)}\n"
        f"DefaultLocale: {DEFAULT_LOCALE}\n"
        f"ManifestType: version\n"
        f"ManifestVersion: {MANIFEST_VERSION}\n"
    )
    sw = wg["switches"]
    codes = ""
    for c in wg.get("returnCodes", []):
        if not isinstance(c.get("code"), int) or c.get("response") not in RETURN_RESPONSES:
            raise Loi(f"package.json: returnCodes không hợp lệ: {c!r}")
        codes += f"- InstallerReturnCode: {c['code']}\n  ReturnResponse: {c['response']}\n"
    files[f"{ident}.installer.yaml"] = head("installer") + (
        f"PackageIdentifier: {ident}\n"
        f"PackageVersion: {q(tag_version)}\n"
        f"InstallerType: exe\n"
        f"Scope: {q(wg['scope'])}\n"
        f"InstallModes:\n- interactive\n- silent\n- silentWithProgress\n"
        f"InstallerSwitches:\n"
        f"  Silent: {q(sw['silent'])}\n"
        f"  SilentWithProgress: {q(sw['silentWithProgress'])}\n"
        f"UpgradeBehavior: install\n"
        + (f"ExpectedReturnCodes:\n{codes}" if codes else "")
        + f"ProductCode: {q(wg['productCode'])}\n"
        f"AppsAndFeaturesEntries:\n"
        f"- DisplayName: {q(wg['displayName'])}\n"
        f"  Publisher: {q(wg['publisher'])}\n"
        f"  DisplayVersion: {q(tag_version)}\n"
        f"  ProductCode: {q(wg['productCode'])}\n"
        f"Installers:\n"
        f"- Architecture: x64\n"
        f"  InstallerUrl: {q(url)}\n"
        f"  InstallerSha256: {sha}\n"
        f"ManifestType: installer\n"
        f"ManifestVersion: {MANIFEST_VERSION}\n"
    )
    files[f"{ident}.locale.{DEFAULT_LOCALE}.yaml"] = head("defaultLocale") + (
        f"PackageIdentifier: {ident}\n"
        f"PackageVersion: {q(tag_version)}\n"
        f"PackageLocale: {DEFAULT_LOCALE}\n"
        f"Publisher: {q(wg['publisher'])}\n"
        f"PublisherUrl: https://tsumind.com\n"
        f"PackageName: {q(wg['displayName'])}\n"
        f"PackageUrl: {q(pk['homepage'])}\n"
        f"License: {q(pk['license'])}\n"
        f"LicenseUrl: {q(license_url)}\n"
        f"ShortDescription: {q(loc)}\n"
        f"ReleaseNotesUrl: {q(notes_url)}\n"
        f"ManifestType: defaultLocale\n"
        f"ManifestVersion: {MANIFEST_VERSION}\n"
    )
    folder = f"manifests/{publisher[0].lower()}/{publisher}/{name.replace('.', '/')}/{tag_version}"
    return folder, files


def ghi(out: Path, folder: str, files: dict[str, str]) -> Path:
    d = out / folder
    d.mkdir(parents=True, exist_ok=True)
    for n, c in files.items():
        (d / n).write_text(c, encoding="utf-8", newline="\n")
    return d


def tu_kiem() -> int:
    pk = json.loads(PACKAGE.read_text(encoding="utf-8"))
    tag = "v27.1.0102"
    name = pk["assets"]["windows-x64-installer"]["file"].replace("{tagVersion}", tag[1:])
    sha = "ab" * 32
    folder, files = sinh(pk, tag, doc_sums(f"{'cd' * 32}  khac.zip\n{sha} *{name}\n"))
    loi = []
    inst = files[f"{pk['winget']}.installer.yaml"]
    for can in (
        'Scope: "user"', "InstallerType: exe", f"InstallerSha256: {sha.upper()}", 'DisplayVersion: "27.1.0102"',
        '"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART"', f"/releases/download/{tag}/{name}",
    ):
        if can not in inst:
            loi.append(f"installer thiếu: {can}")
    if "/CURRENTUSER" in inst or "/ALLUSERS" in inst:
        loi.append("installer không được ép phạm vi (/CURRENTUSER, /ALLUSERS)")
    if not folder.endswith("/27.1.0102") or len(files) != 3:
        loi.append(f"thư mục/tệp sai: {folder} {sorted(files)}")
    for bad_tag, bad_sums in (("27.1.0102", f"{sha}  {name}"), ("v2.4.2-vn.1", f"{sha}  {name}"), (tag, f"{sha}  khac.exe"), (tag, "khong-phai-sha  x")):
        try:
            sinh(pk, bad_tag, doc_sums(bad_sums))
            loi.append(f"phải từ chối: {bad_tag} / {bad_sums[:20]}")
        except Loi:
            pass
    with tempfile.TemporaryDirectory() as t:
        d = ghi(Path(t), folder, files)
        if sorted(p.name for p in d.iterdir()) != sorted(files):
            loi.append("ghi tệp sai")
    for x in loi:
        print("LỖI:", x, file=sys.stderr)
    print("winget-manifest --kiem:", "ĐẠT" if not loi else f"{len(loi)} lỗi")
    return 1 if loi else 0


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--tag")
    ap.add_argument("--sums", type=Path)
    ap.add_argument("--ra", type=Path)
    ap.add_argument("--kiem", action="store_true")
    a = ap.parse_args()
    try:
        if a.kiem:
            return tu_kiem()
        if not (a.tag and a.sums and a.ra):
            ap.error("cần --tag, --sums và --ra (hoặc --kiem)")
        pk = json.loads(PACKAGE.read_text(encoding="utf-8"))
        folder, files = sinh(pk, a.tag, doc_sums(a.sums.read_text(encoding="utf-8")))
        print(ghi(a.ra, folder, files))
        return 0
    except Loi as e:
        print("LỖI:", e, file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
