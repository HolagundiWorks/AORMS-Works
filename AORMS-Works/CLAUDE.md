# AORMS-Works: notes for coding agents

Start with [README.md](README.md). AORMS-Works builds from this folder alone.

- **Stay inside `AORMS-Works/`.** No project, build, installer or script file here may point into `../MynaCAD`, `../MynaOPS` or `../MynaUI`, and
  those folders never point here (MynaWorks `tools/check-layout.sh` fails otherwise). A change wanted in both AORMS-Works and MynaCAD or MynaOps is
  made in each, with each one's tests ([docs/ENGINE-COPY.md](docs/ENGINE-COPY.md), "Bringing changes across").
- **One window.** The drawing is the Drafting page (`app/BBSApp/Services/ProjectDrafting.cs`, `Views/DraftingPreview.cs`,
  `Services/DraftingLauncher.cs`). AORMS-Works never starts or controls another program; a MynaCAD or MynaOps that holds the project (its lease) is
  respected and waited for.
- **The project file is shared.** `.acly` ([docs/ACLY-PROJECT-FILE.md](docs/ACLY-PROJECT-FILE.md)) is the same format MynaCAD and MynaOps open.
  New data goes in new `meta` keys or tables only; the configuration fixtures in `engine/crates/odp/tests/fixtures/config` and
  `app/Office.Shared.Tests/Fixtures/config` stay identical.
- **Engine rules** (`engine/`): no panics in non-test code (no `unwrap`, `expect`, `panic!`), `Result` errors, input-derived numbers treated as
  hostile, clean-room assets with a row in `engine/ATTRIBUTION.md`, and no AGPL code: the engine is MIT OR Apache-2.0.
- **Licences:** everything outside `engine/` and `app/O.Ui/` is AGPL-3.0-or-later or commercial ([LICENSING.md](LICENSING.md)).
- **Tests before claims.** Engine: `cargo test --workspace --exclude aad-host` in `engine/` (`aad-host` builds on Windows only). App:
  `dotnet test` of `Office.Shared.Tests`, `BBSApp.Logic.Tests` (needs `app/build/bbs_engine.*` from CMake) and `AQC.CadImport.Tests` in
  `app/`. The WinUI app builds only on Windows. Say what was run and what was not.
- **Document first, then implement**, and clean up temporary builds and files after testing.
