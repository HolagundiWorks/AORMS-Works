# Licensing

MynaWorks keeps the open source licences its components already have. Nothing is relicensed.

| What | Licence | Licence text |
|---|---|---|
| **MynaWorks**, the combined application (the MynaOps shell with the drafting workspace, the CAD host and the shared UI library inside it), and this repository's own files outside the component folders (`docs/`, `tools/`, `prototype/`, `.github/`) | **AGPL-3.0-or-later**, the licence of the MynaOps shell it is built on. MynaOps' optional commercial licence from Human Centric Works applies to MynaWorks on the same terms ([MynaOPS/LICENSING.md](MynaOPS/LICENSING.md)) | [MynaOPS/LICENSE](MynaOPS/LICENSE) |
| [MynaOPS](MynaOPS) (shell, `Office.Shared`, `AQC.CadImport`, `bbs_engine`) | AGPL-3.0-or-later, or the commercial licence | [MynaOPS/LICENSE](MynaOPS/LICENSE), [MynaOPS/LICENSING.md](MynaOPS/LICENSING.md) |
| [MynaCAD](MynaCAD) (engine, `aad_host.dll`, `aad-cli`, CAD shell) | MIT OR Apache-2.0 | [MynaCAD/LICENSE-MIT](MynaCAD/LICENSE-MIT), [MynaCAD/LICENSE-APACHE](MynaCAD/LICENSE-APACHE), [MynaCAD/NOTICE](MynaCAD/NOTICE) |
| [MynaUI](MynaUI) (`O.Ui`) | MIT | [MynaUI/LICENSE](MynaUI/LICENSE) |

MynaCAD and MynaUI stay permissively licensed on their own and are used inside MynaWorks under those licences. MynaCAD never contains or links
AGPL code, and no MynaCAD or MynaUI project references MynaOps (`tools/check-layout.sh`). Third-party licences: `MynaCAD/THIRD_PARTY_LICENSES.md`
for Rust, `MynaOPS/NOTICE` for MynaOps' dependencies. The review behind this page and its open questions: [docs/LICENSING-REVIEW.md](docs/LICENSING-REVIEW.md).
