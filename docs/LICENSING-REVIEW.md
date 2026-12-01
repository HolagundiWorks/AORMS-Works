# Licensing review: inventory for the integrated product

Status: **inventory, roadmap item 6 ("start licensing review during milestone 1 before moving source between repositories").** This page records
the licences as the repository declares them and the questions they raise for a combined AORMS-Works installer. It is not legal advice; the release
owner resolves the questions (plan, "Release ownership").

> **2026-11-30:** AORMS-Works is now built from its own folder, `AORMS-Works/`, with copies of the code it uses (decision O3 in IMPLEMENTATION.md). The
> licences below did not change and are kept in the copy: the whole is AGPL-3.0-or-later or commercial, `AORMS-Works/engine` MIT OR Apache-2.0,
> `AORMS-Works/app/O.Ui` MIT ([AORMS-Works/LICENSING.md](../AORMS-Works/LICENSING.md)). Question 5 (keeping the licences apart in the source layout) now also
> covers the engine copy (`tools/check-layout.sh`). The AORMS-Works installer no longer bundles MynaCAD's application.

## Components

| Component | Licence (as declared) | Where declared |
|---|---|---|
| MynaCAD (engine, `aad_host.dll`, `aad-cli`, CAD WinUI shell) | MIT OR Apache-2.0 | `MynaCAD/Cargo.toml` (`license`), `LICENSE-MIT`, `LICENSE-APACHE`, `NOTICE`, `ATTRIBUTION.md` |
| MynaCAD's Rust dependencies | 544 packages, all on MynaCAD's allow list; GPL, LGPL and AGPL never allowed | `MynaCAD/THIRD_PARTY_LICENSES.md`, checked by `cargo xtask licenses` (run 2026-11-29: passes, file unchanged) |
| MynaOps (shell `BBSApp`, `Office.Shared`, `AQC.CadImport`, `bbs_engine.dll`) | AGPL-3.0-or-later, or a commercial licence from Human Centric Works that lifts the AGPL obligations | `MynaOPS/LICENSE`, `MynaOPS/LICENSING.md`, SPDX headers |
| MynaUI (`O.Ui`, shared WinUI library) | MIT | `MynaUI/LICENSE` |
| MynaOps NuGet dependencies | Microsoft.WindowsAppSDK, Microsoft.Windows.SDK.BuildTools, Microsoft.Data.Sqlite, SQLitePCLRaw.bundle_e_sqlite3, CommunityToolkit.WinUI (DataGrid 7.1.2; Segmented, SettingsControls, Sizers 8.2), **QuestPDF 2025.7.1** | `BBSApp.csproj`, `O.Ui.csproj`; `MynaOPS/NOTICE` names QuestPDF with "Community terms may apply" |

## How they combine in AORMS-Works

The AORMS-Works window is the MynaOps shell (`BBSApp`, AGPL). It loads MynaCAD's `aad_host.dll` (MIT OR Apache-2.0) through its C ABI and uses
MynaUI (MIT). Permissively licensed parts can be distributed inside an AGPL program; the AGPL then governs the shell as distributed, with its
source obligations, unless the commercial licence applies.

The rule that matters for the source layout is the other direction: **MynaCAD must never contain or link AGPL code** (MynaCAD CLAUDE.md,
"Clean-room"; enforced for Rust dependencies by `cargo xtask licenses`), and MynaOps' CLAUDE.md forbids copying code between MynaOps and MynaCAD
(only the file contract is shared). In this repository both live side by side, so the risk is a move or copy of MynaOps code into `MynaCAD/`.

**This session's changes against those rules.** Every code change of the AORMS-Works work so far is under `MynaOPS/` (AGPL) or `docs/`. No file
under `MynaCAD/` was changed. The shell's `ProjectDrafting.cs` declares the host's C functions from their signatures in
`MynaCAD/crates/aad-host/src/ffi.rs` (calling an ABI); it does not copy MynaCAD's C# shell code.

## Questions for the release owner

1. **Licence of the AORMS-Works installer. Answered by the owner (2026-11-30): keep the same open source licences.** The combined application is
   AGPL-3.0-or-later, as MynaOps is, with MynaOps' commercial option on the same terms; MynaCAD stays MIT OR Apache-2.0 and MynaUI MIT
   ([LICENSING.md](../LICENSING.md)). What that asks of the installer (release work, plan Phase 5): ship the AGPL text and the MIT and Apache
   texts with the notices of all three components; offer the complete corresponding source of the AORMS-Works build that is shipped (for example a
   tag of this repository named in the About box and the installer); and keep the source offer for every release.
2. **QuestPDF.** Its Community licence depends on the licensee's annual revenue; above the threshold a paid licence is required. Which licence
   covers AORMS-Works' distribution and its users? (`MynaOPS/NOTICE` already flags it.)
3. **MynaCAD inside an AGPL product.** Settled with question 1: MynaCAD stays MIT OR Apache-2.0 on its own and inside AORMS-Works; shipping
   `aad_host.dll` needs its notices (`NOTICE`, `ATTRIBUTION.md`, `THIRD_PARTY_LICENSES.md`), and the standalone MynaCAD packages are unchanged.
4. **One notices file.** The installer needs the three components' notices together with the NuGet and Rust third-party lists; who generates it,
   and from which sources (`cargo xtask licenses` covers Rust only)?
5. **Repository rule.** Done: `tools/check-layout.sh` fails on an AGPL licence header under `MynaCAD/` or `MynaUI/` and on a MynaCAD or MynaUI
   project or crate referencing MynaOps; it runs in the repository CI (`.github/workflows/aorms-works-ci.yml`).

Still open: question 2 (QuestPDF) and question 4 (who generates the combined notices file).
