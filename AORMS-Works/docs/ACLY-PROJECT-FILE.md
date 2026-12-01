# The project file: `.acly`

Status: **decided by the owner on 2026-11-30; implemented** (the stages and what was run are at the end; the Windows checks are in MynaWorks `docs/WINDOWS-CHECKLIST.md`).

AORMS-Works (part of the AORMS Suite) is the application in this folder. Its project file is the SQLite project file
that MynaCAD and MynaOps already share, under a new extension: **`.acly`**. The three programs keep reading and writing the same file format. The owner chose:

- **`.acly` is the only extension of a project file**, for AORMS-Works and for the standalone MynaCAD and MynaOps alike. New projects, Save as,
  working copies of imported drawings and backups are `.acly`.
- **An `.osp` is not opened as a project.** It is brought in by an explicit import that writes a `.acly` copy beside it and then opens the copy.
  The `.osp` is never written.
- **Only the extension changes.** The contents are unchanged: the tables, the `meta.format` value (`osp`, the format id both programs check),
  `meta.version`, the revision log and `sync.last`. A `.acly` is byte for byte what an `.osp` of the same project was, so the import is a copy.

## Rules

| Situation | What happens |
|---|---|
| New project (MynaOps wizard, MynaCAD project setup) | `<name>.acly` |
| A project path ends in anything but `.acly` | It is not a project file for opening, saving, leases, sessions or MynaCAD's managed mode |
| File > Open of an `.osp` (MynaOps, MynaCAD) | The import below; the user is told the `.acly` that was written |
| A DWG or DXF opened in MynaCAD | Its native working copy is `<name>.acly` (beside the drawing or in the cache folder, as before for `.osp`) |
| Backups | `<name>.backups/<name> <UTC stamp> <reason>.acly`. Old `.osp` backups in the folder are still listed and can be restored into the `.acly` (a restore copies their contents; they are never opened as the project) |
| A drawing's history sidecar | `<drawing>.history.acly` |
| File associations | `.acly` opens MynaOps (per user, as `.osp` did); `.osp` is no longer associated |

## Import of an `.osp`

1. The source must open as a project file (its `meta.format` is the project format and its version is one this program reads).
2. The target is `<same folder>/<same name>.acly`. If it exists, nothing is written and the user is told to open that file instead (it is the
   result of an earlier import, or another project with the same name).
3. The copy is made with SQLite's `VACUUM INTO` to a temporary name beside the target, checked (it opens; same project ID; same row counts as
   the source), and renamed to the target, so the target is either absent or complete.
4. The copy keeps `meta.project_id`, the revision and every table. Then it is opened as usual.

Not imported: the `.osp`'s backups folder and annotated-PDF folder (`<name>.backups`, `<name>.assets`); the import says where they are.

## Stages

| Stage | Scope | State |
|---|---|---|
| 1 | The AORMS-Works name in this repository's documents, the CI workflow (`aorms-works-ci.yml`), the probe (`AormsWorks.ViewportProbe`), the build property `AormsWorksCadHost`, the shell's window title, product and MSIX display names and the installer (`AORMS-Works-Setup-<v>.exe`; `AORMS-Works-Operations-Setup-<v>.exe` without MynaCAD). Kept: the repository and folder names, assembly and executable names (`O-CoreOp.exe`), the app-data folder, the installer AppId and install folder and the MSIX package identity, so installed MynaOps upgrade | Done |
| 2 | `.acly` in MynaOps: `OdpFile.Extension` (`LegacyExtension` `.osp`), `ProjectFiles`, `Branding`, the pickers (Open also lists `.osp` to import it), the command line (an `.osp` argument goes to the import), backups (`.acly`; older `.osp` backups listed and restorable), the import (`Office.Shared/LegacyProjectImport.cs`; the shell asks first and offers an existing `.acly` instead), the installer (`.acly` → `AORMS-Works.Project`; the `.osp` and `OSAS.Project` keys removed) and the MSIX association; the test fixtures renamed to `.acly` | Done. `AclyFileTests` (7) pass on Linux, among them: the `.osp` byte for byte unchanged and no SQLite files left beside it (read as immutable when it has no log), changes still only in its log imported, an existing `.acly` offered with nothing written. `Office.Shared.Tests` 313 passed, the 16 Windows-only failures as before; `BBSApp.Logic.Tests` 17/17; `AQC.CadImport.Tests` 110/110. The shell's import dialog not run (Windows) |
| 3 | `.acly` in MynaCAD: `aad_odp::legacy` (the extensions and `import_legacy`, the same rules as MynaOps' import), `cmd::file::is_container` (`.acly`) and `is_legacy_container`, `nativefile::open_for_edit` (an `.osp` is imported, then the `.acly` opens), working copies `<name>.acly` (an `.osp` working copy an earlier version left, beside the source or in the cache, is carried over with its edits), backups `.acly` (older `.osp` backups listed and restorable), the history sidecar `.history.acly` (an existing `.history.osp` keeps being used), `aad-cli`, messages; the WinUI shell's managed-mode check, pickers and hand-over (an `.osp` is handed to MynaOps, which imports it); the test fixtures renamed | Done. On Linux: `cargo test -p aad-odp -p aad-engine -p aad-cli` 1,037 passed, one failed (`project_floors::a_damaged_or_hostile_project_file_is_refused`, a Windows path test that fails the same way without these changes); new tests in `aad_odp::legacy` (7, among them the `.osp` byte for byte unchanged with no SQLite files left, changes only in its log imported, an existing `.acly` not overwritten), the sidecar rule, and `native_open` (an `.osp` working copy carried over with its saved edit; an `.osp` project imported once, then "open it instead"). `cargo fmt` clean; `cargo clippy -D warnings` clean on the three crates except one lint in `cmd/views.rs` that predates this work (newer clippy). Not run: `aad-host` (does not compile on Linux before or after these changes: a Windows-only field), the WinUI shell, `cargo xtask ci` |
| 4 | The canonical documents of both components, their `CLAUDE.md` guides and the wikis: `.osp` replaced by `.acly` where it names the project file; kept where it names the file from before the .acly format. Historical records (changelogs, handoffs, the migration notes, measured results) are left as written; the two `MIGRATION-OSP.md` pages start with a pointer here | Done |
