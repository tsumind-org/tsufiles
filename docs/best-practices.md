# OpenSSF Best Practices - prepared answers for TsuFiles

Answers for the **passing** level of the [OpenSSF Best Practices badge](https://www.bestpractices.dev). The
maintainer registers the project at <https://www.bestpractices.dev/en/projects/new> (sign in with GitHub, repository
`https://github.com/tsumind-org/tsufiles`) and copies the answers below; each one links to the evidence. Prepared
14/11/2026 (ticket `logs/handover/20261113-03`); keep it in step with the repository when a fact changes.

**Granted: passing, 100% (15/11/2026), project id `16719`** - <https://www.bestpractices.dev/projects/16719>. Badge
shown in `README.md`. Re-checked 03/12/2026 (ticket HH1): `homepage_url` moved from the old domain to `https://files.tsumind.com`,
every evidence file still exists, still passing 100% (silver 13%). One suggested criterion was Unmet until 17/12/2026: `dynamic_analysis_unsafe` (the C
Explorer menu extension now runs under AddressSanitizer in CI). Edit the entry whenever a fact below changes.

The exact answers submitted (status + justification per criterion) are in
[`best-practices.json`](best-practices.json); resubmit with the shared tool `~/projects/logs/tools/bestpractices/bp.cjs`
(`fill 16719 <file> --submit`) after changing it.

## Basics

| Criterion | Answer | Evidence |
| --- | --- | --- |
| `description_good` | Met | README.md first paragraph: offline file converter for 260+ formats |
| `interact` | Met | Issues, Discussions and security advisories linked from README.md |
| `contribution` | Met | [CONTRIBUTING.md](../CONTRIBUTING.md) |
| `contribution_requirements` | Met | CONTRIBUTING.md "Code style", "Tests", "Pull requests"; PR template |
| `floss_license` | Met | MIT, [LICENSE](../LICENSE) (keeps the original copyright notice, as MIT requires) |
| `floss_license_osi` | Met | MIT is OSI-approved |
| `license_location` | Met | `LICENSE` at the repository root |
| `documentation_basics` | Met | README.md, <https://files.tsumind.com/huong-dan/>, `docs/` |
| `documentation_interface` | Met | Command line reference <https://files.tsumind.com/dong-lenh/>, `tsufiles help` |
| `sites_https` | Met | github.com and files.tsumind.com are HTTPS only |
| `discussion` | Met | GitHub Issues + Discussions (searchable, URL-addressable, no proprietary client) |
| `english` | Met | Code comments in English; issues and security reports accepted in English (product text is Vietnamese only, ADR-0021) |
| `maintained` | Met | Releases 2.4.0-vn.1 (11/11/2026), 2.4.1-vn.1 (14/11/2026); Dependabot PRs merged |

## Change control

| Criterion | Answer | Evidence |
| --- | --- | --- |
| `repo_public` | Met | <https://github.com/tsumind-org/tsufiles> |
| `repo_track` | Met | Git |
| `repo_interim` | Met | Every change lands through a pull request on `main` |
| `repo_distributed` | Met | Git |
| `version_unique` | Met | Tags `v<upstream>-vn.<n>`, e.g. `v2.4.1-vn.1` |
| `version_semver` | Met (suggested) | Upstream SemVer plus a `-vn.<n>` fork revision |
| `version_tags` | Met | Every release has a git tag |
| `release_notes` | Met | [CHANGELOG.md](../CHANGELOG.md) and GitHub release notes (English summary from 2.4.1-vn.1) |
| `release_notes_vulns` | Met | CHANGELOG lists security fixes; none with a CVE so far |

## Reporting

| Criterion | Answer | Evidence |
| --- | --- | --- |
| `report_process` | Met | Issue templates in `.github/ISSUE_TEMPLATE/` |
| `report_tracker` | Met | GitHub Issues |
| `report_responses` | Met | Maintainer answers issues; repository is young (first public release 11/11/2026) |
| `enhancement_responses` | Met | Feature request template, labels `enhancement`, `help wanted` |
| `report_archive` | Met | GitHub Issues are public and archived |
| `vulnerability_report_process` | Met | [SECURITY.md](../SECURITY.md) |
| `vulnerability_report_private` | Met | GitHub private vulnerability reporting is enabled |
| `vulnerability_report_response` | Met | SECURITY.md: acknowledge in 3 working days, first assessment in 7 days |

## Quality

| Criterion | Answer | Evidence |
| --- | --- | --- |
| `build` | Met | `dotnet build TsuFiles.slnx` (.NET SDK pinned by `global.json`) |
| `build_common_tools` | Met | .NET SDK, PowerShell for packaging |
| `build_floss_tools` | Met | .NET SDK and Avalonia are MIT-licensed |
| `test` | Met | xUnit suites `tests/TsuFiles.{Core,Cli,App,Engines,Platform,Setup}.Tests`, run with `dotnet test` |
| `test_invocation` | Met | `dotnet test` (standard for .NET) |
| `test_most` | Met | Converters, updater, signature checks, CLI, headless UI rendering, installer |
| `test_continuous_integration` | Met | `.github/workflows/ci.yml` on every push and pull request (Windows, Linux, macOS) |
| `test_policy` | Met | CONTRIBUTING.md "Pull requests": "make your change with tests" |
| `tests_are_added` | Met | Recent PRs add tests with each change (e.g. #57-#62, #68) |
| `tests_documented_added` | Met | PR template checklist and CONTRIBUTING.md |
| `warnings` | Met | Nullable reference types, .NET analyzers, `dotnet format --verify-no-changes` in CI |
| `warnings_fixed` | Met | CI fails on formatting/analyzer findings |
| `warnings_strict` | Met | `--severity warn` in the format gate |

## Security

| Criterion | Answer | Evidence |
| --- | --- | --- |
| `know_secure_design` | Met | [docs/vi/KIEN-TRUC-BAO-MAT.md](vi/KIEN-TRUC-BAO-MAT.md) (threat model, defence layers) |
| `know_common_errors` | Met | Same document: path traversal/zip slip, untrusted file parsing, update chain |
| `crypto_published` | Met | ECDSA P-256 + SHA-256 (.NET `System.Security.Cryptography`) |
| `crypto_call` | Met | No home-grown cryptography; platform APIs only |
| `crypto_floss` | Met | .NET runtime cryptography |
| `crypto_keylength` | Met | P-256 (128-bit security) |
| `crypto_working` | Met | No MD5/SHA-1 for security decisions |
| `crypto_weaknesses` | Met | Same as above |
| `crypto_pfs` | N/A | No custom network protocol; HTTPS via the OS/.NET stack |
| `crypto_password_storage` | N/A | No user accounts or passwords |
| `crypto_random` | Met | `RandomNumberGenerator` where randomness matters |
| `delivery_mitm` | Met | Releases over HTTPS; the updater checks SHA-256 and an ECDSA signature of `SHA256SUMS` |
| `delivery_unsigned` | Met | Hashes are never fetched over plain HTTP; signed SHA256SUMS, build provenance attestations |
| `vulnerabilities_fixed_60_days` | Met | No known unpatched vulnerability |
| `vulnerabilities_critical_fixed` | Met | Same |
| `no_leaked_credentials` | Met | gitleaks in CI, GitHub secret scanning + push protection; signing key kept offline (`docs/vi/PHAT-HANH.md`) |

## Analysis

| Criterion | Answer | Evidence |
| --- | --- | --- |
| `static_analysis` | Met | CodeQL `security-extended` on every push/PR (`.github/workflows/security.yml`), OpenSSF Scorecard (`scorecard.yml`) |
| `static_analysis_common_vulnerabilities` | Met | CodeQL security-extended queries |
| `static_analysis_fixed` | Met | Alerts triaged; false positives documented in `logs/STATE.md` |
| `static_analysis_often` | Met | Every push and pull request, plus weekly |
| `dynamic_analysis` | Met (suggested) | Weekly fuzzing of the in-house parsers (`.github/workflows/fuzz.yml`) |
| `dynamic_analysis_unsafe` | Met (suggested) | The C Explorer menu extension runs under AddressSanitizer on every CI build (`build/test-explorer-menu-asan.ps1`, `tests/TsuFiles.ExplorerMenu.Asan`, job `build-core`) |
| `dynamic_analysis_enable_assertions` | Met | Test builds run with assertions and `--blame-crash` |
| `dynamic_analysis_fixed` | Met | Fuzz findings become regression tests |

## Silver level (drafted 16/12/2026, not submitted yet)

Answers are in [`best-practices.json`](best-practices.json). Silver is **not reachable yet**; these required criteria are open:

| Criterion | State | What is missing |
| --- | --- | --- |
| `access_continuity` | Unmet | A second person with access to the GitHub organization, the domain and the signing keys (owner decision) |
| `build_repeatable` | not answered | Measured 17/12/2026 (commit 42aed936, `-p:ContinuousIntegrationBuild=true`, win-x64 R2R): two builds in the SAME folder are identical byte for byte (294/294 files); in two different folders only `TsuFiles.dll` (53 bytes: the PDB path the Avalonia XAML compiler writes back, `PathMap` does not reach it) and `TsuFiles.pdb` differ. `DebugType=embedded` does not help either (17/12). Answer: Met only with the build folder named in `docs/vi/PHAT-HANH.md` (rebuild section); CI sets `ContinuousIntegrationBuild` via `GITHUB_ACTIONS` |

`test_statement_coverage80` is met: 83.1% on 16/12/2026 (Windows CI, all .NET code; the small C Explorer menu module is not measured).

`build_preserve_debug` and `hardening` are not answered either. Answered Unmet on purpose, all suggested or "should" criteria: `dco`,
`bus_factor`, `crypto_algorithm_agility`, `crypto_used_network`, `version_tags_signed`.
