<p align="center"><img src="assets/brand/tsufiles-mark-512.png" alt="" width="128" height="128"></p>

# TsuFiles

[![Latest release](https://img.shields.io/github/v/release/tsumind-org/tsufiles?label=release)](https://github.com/tsumind-org/tsufiles/releases/latest)
[![CI](https://github.com/tsumind-org/tsufiles/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/tsumind-org/tsufiles/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
[![OpenSSF Scorecard](https://api.securityscorecards.dev/projects/github.com/tsumind-org/tsufiles/badge)](https://scorecard.dev/viewer/?uri=github.com/tsumind-org/tsufiles)
[![OpenSSF Best Practices](https://www.bestpractices.dev/projects/16719/badge)](https://www.bestpractices.dev/projects/16719)

**An offline, free and open-source file converter - fully translated into Vietnamese and security-hardened.**

A [TsuMIND](https://tsumind.com) product. Vietnamese version: [README.md](README.md). Website: <https://files.tsumind.com>.

Drag a file and drop it on a format in the "donut" ring that opens under the pointer - that's it. More than 260
formats: images, PDF, Word, Excel, PowerPoint, video, audio, e-books, archives, CAD, maps, 3D... Everything
runs **on your computer**: no file is uploaded anywhere, and Microsoft Office is not needed.

<p align="center"><img src="assets/screenshots/tsufiles-toolbar-en.png" alt="TsuFiles in the Night Owl theme: the donut toolbar editor, where each file type gets its own ring of formats" width="760"></p>

## Install

| System | Command |
| --- | --- |
| Windows (Scoop) | `scoop bucket add tsumind https://github.com/tsumind-org/scoop-bucket; scoop install tsudev/tsudev-files` |
| Debian, Ubuntu, Fedora | `curl -fsSL https://tsumind.com/install.sh \| sh -s -- tsudev-files` |

The one-line installer only adds the signed TsuMIND repository (APT/DNF, key fingerprint
`3883 10F4 7FA8 224D 76C0 A9C7 9745 B6AF 3EA3 3C74`) and lets the package manager verify and install
the package; read it first at <https://tsumind.com/install.sh>. Manual downloads (Windows Setup/Portable, Linux tar.gz)
 are on [GitHub Releases](https://github.com/tsumind-org/tsufiles/releases/latest) with signed `SHA256SUMS`
and build provenance: `gh attestation verify <file> -R tsumind-org/tsufiles` (releases up to 2.4.1-vn.1 were attested
before the organization rename: use `-R tsudev-org/tsufiles`).

**Only Windows releases continue.** Linux development is paused ([ADR-0008](docs/adr/0008-tam-dung-linux.md)) and
macOS is paused until Q1 2027 ([ADR-0005](docs/adr/0005-tam-dung-phat-hanh-macos.md)): the last release for both is
[2.4.1-vn.1](https://github.com/tsumind-org/tsufiles/releases/tag/v2.4.1-vn.1), which keeps working but gets no new
versions; the Debian/Ubuntu/Fedora command above installs that 2.4.1 release.

## Links

- Download: <https://files.tsumind.com/tai-ve/> (or [GitHub Releases](https://github.com/tsumind-org/tsufiles/releases/latest))
- Bugs and ideas: <https://github.com/tsumind-org/tsufiles/issues>
- Security vulnerabilities: see [SECURITY.md](SECURITY.md) (do NOT open a public issue)
- Support the project: <https://files.tsumind.com/ung-ho/>

## Highlights

| Area | TsuFiles |
| --- | --- |
| Language | The first run **follows the operating system's language** (Vietnamese on a Vietnamese system, English otherwise - the only two languages) for the app, the installer and the CLI; change it in Settings, pick "System default" to follow the OS again |
| `tsufiles` command line | Vietnamese on a Vietnamese system, English otherwise; `TSUFILES_LANG=vi` / `en` to choose; stable JSON keys for scripts |
| Updates | Only releases of `tsumind-org/tsufiles` signed with **its own ECDSA P-256 key**; anything else is refused |
| Identity | Owl logo, Night Owl theme ([ADR-0003](docs/adr/0003-ten-san-pham-tsufiles.md)) |
| GitHub Actions | **Pinned by commit SHA** |
| Security gates | CodeQL (security-extended), gitleaks, NuGet vulnerability audit, SBOM and build provenance, Dependabot |

Security architecture (Vietnamese): [docs/vi/KIEN-TRUC-BAO-MAT.md](docs/vi/KIEN-TRUC-BAO-MAT.md).

## Development

Requirements: .NET SDK 10 (`global.json`) and Git. Builds on Windows, Linux and WSL; the Windows installer builds only
on Windows ([docs/vi/PHAT-HANH.md](docs/vi/PHAT-HANH.md)). More in [CONTRIBUTING.md](CONTRIBUTING.md).

```bash
dotnet build TsuFiles.slnx
dotnet test tests/TsuFiles.Core.Tests    # and tests/TsuFiles.*.Tests
python3 -I tools/check_i18n_vi.py        # Vietnamese translation check
dotnet run --project src/TsuFiles.Cli -- help
```

Working conventions (for people and AI agents): read [AGENTS.md](AGENTS.md) first.

## Support

TsuFiles is free and will stay free. Every official way to support it is published only at
**<https://files.tsumind.com/ung-ho/>**; the app's "Sponsor" button and GitHub's "Sponsor" button both lead there.
Sponsors are listed here, on that page and on the app's About page.

<!-- sponsors: src/TsuFiles.App/Assets/Sponsors/sponsors.json -->

## License and credits

MIT - see [LICENSE](LICENSE). Third-party components: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
