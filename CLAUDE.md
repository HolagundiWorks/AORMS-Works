# AORMS-Works: notes for coding agents

Start with [README.md](README.md). Ecosystem rules (names, boundaries, design) are in AORMS-Hub `docs/ecosystem/`; this file narrows them.

- **Names.** Only AORMS Suite names. Engines are AORMS Geometry, Drawing, CAD, Render, Exchange, Text, Colour, Takeoff, Graph, Project File,
  CAD Host, Auditor and the AI runtime and tools (crates `aorms-*`); .NET projects `AormsWorks`, `AormsWorks.Takeoff`, `Office.Shared`,
  `Office.Ai`, `Aorms.Ui`. Earlier values that existing files still carry are read only through `engine/crates/odp/src/legacy.rs`,
  `engine/crates/param/src/schema.rs` (`LEGACY_WALL_TYPE`), `engine/crates/io/src/levels_file.rs` (`LEGACY_PREFIX`), `engine/crates/engine/src/cmd/legacy.rs` (earlier command names), `app/Office.Shared/LegacyFiles.cs` (with `SuiteWire.Env` for the earlier
  environment variable names), `LegacyProjectImport.cs` with `OdpFile.LegacyExtension`, `BridgeFile.LegacyFormat` and `LegacySourcePrefix`
  and the header fallback in `engine/crates/doc/src/header.rs`, and are listed in AORMS-Hub `docs/LEGACY-NAMES.md`; nothing writes them. Comments and
  documents say "the earlier extension" rather than naming it.
- **One window.** The drawing is the Drafting page (`app/AormsWorks/Services/ProjectDrafting.cs`, `Views/DraftingPreview.cs`,
  `Services/DraftingLauncher.cs`). AORMS-Works never starts or controls another program; a window that holds the project's lease is respected
  and waited for.
- **The project file.** `.acly` ([docs/ACLY-PROJECT-FILE.md](docs/ACLY-PROJECT-FILE.md)). New data goes in new `meta` keys or tables only; the
  configuration fixtures in `engine/crates/odp/tests/fixtures/config` and `app/Office.Shared.Tests/Fixtures/config` stay identical, and the
  standard tab patterns in `Office.Shared/NewProject.cs` match `engine/crates/engine/src/cmd/sheetstd.rs`.
- **Engine rules** (`engine/`): no panics in non-test code (no `unwrap`, `expect`, `panic!`), `Result` errors, input-derived numbers treated as
  hostile, clean-room assets with a row in `engine/ATTRIBUTION.md`, and no AGPL code: the engine is MIT OR Apache-2.0.
- **Licences:** everything outside `engine/` and the external AORMS-UI project is AGPL-3.0-or-later or commercial ([LICENSING.md](LICENSING.md)).
- **Tests before claims.** Engine: `cargo test --workspace --exclude aorms-cad-host` in `engine/` (`aorms-cad-host` builds on Windows only).
  App: `dotnet test` of `Office.Shared.Tests` (11 tests need Windows), `AormsWorks.Logic.Tests` (needs `app/build/bbs_engine.*` from CMake) and
  `AormsWorks.Takeoff.Tests` in `app/`. The WinUI app builds only on Windows. Say what was run and what was not.
- **Document first, then implement**, and clean up temporary builds and files after testing.
