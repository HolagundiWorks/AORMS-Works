# The project file: `.acly`

Status: **implemented** (Windows checks: [WINDOWS-CHECKLIST.md](WINDOWS-CHECKLIST.md)).

An AORMS-Works project is one SQLite file with the extension **`.acly`**: the drawing, its take-off, the estimate and billing records, assets
and markup, with a revision log. New projects, Save as, working copies of imported drawings and backups are `.acly`.

## Rules

| Situation | What happens |
|---|---|
| New project (wizard or drafting project setup) | `<name>.acly` |
| A project path ends in anything but `.acly` | It is not a project file for opening, saving, leases, sessions or the drafting engine's managed mode |
| A DWG or DXF opened in Drafting | Its native working copy is `<name>.acly` (beside the drawing or in the cache folder) |
| Backups | `<name>.backups/<name> <UTC stamp> <reason>.acly` |
| A drawing's history sidecar | `<drawing>.history.acly` |
| File associations | `.acly` opens AORMS-Works (per user) |
| Leases | `.ops.lock` (estimating side) and `.cad.lock` (drafting side) beside the file; a second window waits for the holder |

New data goes in new `meta` keys or tables only, so a file written by a newer version still opens in an older one where it can.

`meta.format` is `acly`. Files written before 2026-12-01 carry the earlier format values (listed in AORMS-Hub `docs/LEGACY-NAMES.md`); they
are read as project files unchanged and keep their value. Builds from before that date do not open a file whose format is `acly`; none was
released.

## Files from earlier releases

Project files with the earlier extension (listed in AORMS-Hub `docs/LEGACY-NAMES.md`) are never opened as projects and never written. File >
Open brings one in by an explicit import:

1. The source must open as a project file (its `meta.format` is the project format or an earlier one and its version is one this program reads).
2. The target is `<same folder>/<same name>.acly`. If it exists, nothing is written and the user is told to open that file instead.
3. The copy is made with SQLite's `VACUUM INTO` to a temporary name beside the target, checked (it opens; same project ID; same row counts as
   the source), and renamed to the target, so the target is either absent or complete.
4. The copy keeps `meta.project_id`, the revision and every table. Then it is opened as usual.

Not imported: the source's backups and annotated-PDF folders (`<name>.backups`, `<name>.assets`); the import says where they are. Earlier
backups in a project's backups folder are still listed and can be restored into the `.acly`; an earlier history sidecar keeps being used.
The code is `aorms_project_file::legacy` (engine) and `Office.Shared/LegacyProjectImport.cs` with `OdpFile.LegacyExtension` (app); tests:
`aorms_project_file::legacy` and `AclyFileTests`.
