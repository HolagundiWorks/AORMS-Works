# Licensing

Each product keeps the open source licence it already has. Nothing is relicensed.

| What | Licence | Licence text |
|---|---|---|
| [AORMS-Works](AORMS-Works) as a whole (it contains the MynaOps operations code) | **AGPL-3.0-or-later**, or Human Centric Works' commercial licence on the same terms as MynaOps' | [AORMS-Works/LICENSE](AORMS-Works/LICENSE), [AORMS-Works/LICENSING.md](AORMS-Works/LICENSING.md) |
| [AORMS-Works/engine](AORMS-Works/engine) (the drafting engine copy, `aad_host.dll`) | MIT OR Apache-2.0, as in MynaCAD | [AORMS-Works/engine/LICENSE-MIT](AORMS-Works/engine/LICENSE-MIT), [AORMS-Works/engine/LICENSE-APACHE](AORMS-Works/engine/LICENSE-APACHE) |
| [AORMS-Works/app/O.Ui](AORMS-Works/app/O.Ui) | MIT, as in MynaUI | [AORMS-Works/app/O.Ui/LICENSE](AORMS-Works/app/O.Ui/LICENSE) |
| [MynaOPS](MynaOPS) (shell, `Office.Shared`, `AQC.CadImport`, `bbs_engine`) | AGPL-3.0-or-later, or the commercial licence | [MynaOPS/LICENSE](MynaOPS/LICENSE), [MynaOPS/LICENSING.md](MynaOPS/LICENSING.md) |
| [MynaCAD](MynaCAD) (engine, `aad_host.dll`, `aad-cli`, CAD shell) | MIT OR Apache-2.0 | [MynaCAD/LICENSE-MIT](MynaCAD/LICENSE-MIT), [MynaCAD/LICENSE-APACHE](MynaCAD/LICENSE-APACHE), [MynaCAD/NOTICE](MynaCAD/NOTICE) |
| [MynaUI](MynaUI) (`O.Ui`) | MIT | [MynaUI/LICENSE](MynaUI/LICENSE) |
| This repository's own files outside those folders (`docs/`, `tools/`, `prototype/`, `.github/`) | AGPL-3.0-or-later | [MynaOPS/LICENSE](MynaOPS/LICENSE) |

MynaCAD, MynaUI and the AORMS-Works engine copy never contain or link AGPL code, and no MynaCAD or MynaUI project references MynaOps
(`tools/check-layout.sh`). Third-party licences: `THIRD_PARTY_LICENSES.md` in MynaCAD and `AORMS-Works/engine` for Rust, `NOTICE` in MynaOPS and
AORMS-Works for the .NET dependencies. The review behind this page and its open questions: [docs/LICENSING-REVIEW.md](docs/LICENSING-REVIEW.md).
