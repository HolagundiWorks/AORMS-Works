# Project file writers and ownership

> **2026-11-30:** this work now lives in [`AORMS-Works/`](../AORMS-Works/README.md): the shell code named here as MynaOps' (`BBSApp`, `Office.Shared`)
> is in `AORMS-Works/app`, the engine crates in `AORMS-Works/engine`. MynaOps no longer has a Drafting tab (IMPLEMENTATION.md, decision O3).

Status: **inventory, Phase 2 task 2.1; gap 1 fixed by task 2.2, gap 2 by 2.4, gap 4 by 2.3.** Traced from source at AORMS-Works 7d4e65f. No code was changed for this page. Owner decisions are marked
**Decision**. Line references are to that revision.

## The file

A project is one SQLite `.acly` in WAL mode. Two implementations write it: `aad-odp` (MynaCAD, Rust, `crates/odp`) and `OdpFile` (MynaOps, .NET,
`BBSDesktop/Office.Shared/OdpFile*.cs`). Both use `BEGIN IMMEDIATE`, raise `meta.revision` by one per commit, append `change` rows and write
`meta.sync.last`. A second writer waits up to five seconds for the lock. Local keys (`session.*`, `native.*`, `config.applied.cad`,
`config.proposal`) are written without a revision.

## Writers by table

| Data | Table or key | Writer today | Path | Transaction |
|---|---|---|---|---|
| Drawing interchange bytes, native parts, structural details | `drawing`, native tables, `detail`, `native.saved` | MynaCAD save | `crates/engine/src/nativefile.rs` `write_project` (109) | One `Edit`, one revision. Rolling backup first when the drawing changes (`backup::keep_copy`) |
| Import of a DWG/DXF into a working project | `drawing`, local import keys | MynaCAD open/reimport | `nativefile.rs` (331, 369 `create_bulk`, 515 backup before reimport) | One edit; reimport backs up first |
| Take-off headers and rows, annotated PDF assets | `takeoff_header`, `takeoff_row`, `asset` | MynaCAD `takeoff.record` | `crates/engine/src/cmd/takeoffrec.rs` `OdpSink` (300) | Buffered, written in one revision on `save` |
| Version history | `history` | MynaCAD `history.*` | `crates/odp/src/history.rs` (626) | Own write |
| Project configuration | `config.*` | Both. MynaOps on Save (`ConfigPublisher.Publish`), adoption (`ProjectAdoption.Adopt`) and New project (`NewProject`); MynaCAD wizard/config commands (`crates/odp/src/config_io.rs`) | see paths | One revision per publish |
| Config applied/proposal | `config.applied.cad`, `config.proposal` | MynaCAD | `cmd/projconfig.rs` (146, 742) | Local key, no revision |
| Ops project document (estimate, bills, tasks, quantities, POs, rates) | `project_doc` | MynaOps Save | `BBSApp/Services/ProjectFiles.cs` `Save` (51) via `OdpFile.SetProjectDoc` | One revision |
| Session holder heartbeat | `session.holder` | MynaOps every 30 s | `Office.Shared/ProjectSession.cs` | Local key |
| Whole-file replace | file | MynaOps Compact, Backup, Restore (`Office.Shared/ProjectDatabase.cs` 232, 303, 335); MynaCAD backup restore (`crates/engine/src/backup.rs` 158) | `File.Move` / rename of a temp copy | Requires the database offline |
| Recovery snapshots | `%LOCALAPPDATA%\OSAS\recovery\…` | MynaCAD autosave | `crates/aad-host/src/autosave.rs` | Never touches the `.acly` |

### Files outside the `.acly` that a project uses

| Data | Location | Writer |
|---|---|---|
| Annotated drawing PDFs stored by MynaOps | `<project>.assets/annotated/` beside the project file, or the app data folder | `BBSApp/Services/StoredAnnotatedDrawing.cs` (57) |
| Project logos | `%LOCALAPPDATA%` `project-logos/`; the path is stored in the project document | `BBSApp/Services/ProjectInfo.cs` (137) |
| CAD backups | `<name>.backups/` beside the file | `crates/engine/src/backup.rs` |
| Ops backups | `ProjectDatabase.BackupFolder` | `Office.Shared/ProjectDatabase.cs` |

## Proposed owners in the single-window shell

| Data | Owner | Notes |
|---|---|---|
| Drawing, native parts, details, import records, history | Drafting view (`aad_host`) | Written by the Rust engine in its own transaction |
| Take-off and its assets | Drafting view (`takeoff.record`) | The shell is notified of the committed revision (Phase 4) |
| `config.*` | Shell | Today both apps write it; in the shell only the session publishes it |
| `project_doc` | Operations pages, committed by the shell | |
| `session.*`, whole-file replace, Save As | Shell | |

**Decision:** whether the drafting engine's commit and the operations commit must be one SQLite transaction. They use separate connections in
separate runtimes today. The plan's fallback is a validated working copy replaced atomically. Recommendation: keep two transactions and make
each part independently durable and identifiable (the revision and `sync.last.app` already say who wrote what), and reserve the working-copy
route for Save As. Evidence for or against comes from task 2.6.

## Gaps against the implementation plan

1. **Ops Save was two revisions. Fixed for existing files (task 2.2).** `SaveProjectAsync` (`BBSApp/MainWindow.Project.cs`) wrote `project_doc`,
   cleared the dirty flag, then published `config.*` in a second revision; a failure in the second left the new document with the old
   configuration while the window showed the project as saved. It now calls `OpsProject.SaveProject` → `Office.Shared/ProjectSave.Commit`, which
   writes both inside `OdpFile.Batch` (one `BEGIN IMMEDIATE` transaction, one revision, configuration read under the write lock). The dirty flag
   clears only after the commit. **Behavior change:** an invalid level list used to save the document and report "Configuration not written"; now
   nothing is saved and the user sees "Save failed: Nothing was saved: …". **Still two steps:** the first save of a file MynaOps creates (document,
   then adoption with its backup). A failure there leaves an unadopted file, which the open path already handles.
2. **No Save As in MynaOps. Fixed (task 2.4).** File > Save as (`Office.Shared/ProjectSaveAs.cs`) copies the whole file with `VACUUM INTO`,
   writes the project record and configuration into the copy in one revision, checks it (same project ID, every table but `meta`, `change` and
   `project_doc` row for row, the record, SQLite integrity), and only then renames it to the chosen name; an existing target is backed up first.
   The window switches to the new file only after that. The project ID is kept (owner decision). Refused while MynaCAD has the project open.
3. **Annotated PDFs live beside the file. Kept there (owner decision, 2026-11-29); task 2.5 moves them with the project.** MynaOps' verified
   copies stay in `<name>.assets/annotated/`; the `.acly` format does not change and a copy of the `.acly` alone still loses them. Before a project
   has a file they are kept in the app data folder; the first save now moves them beside the new file, and Save As (2.4) will move them to
   `<newname>.assets/annotated/`. The move is copy, verify, save, then delete the old copies (`Office.Shared/AnnotatedFolder.cs`).
4. **No save serialization in MynaOps. Fixed (task 2.3).** Save is invoked from the File menu, the Home page, Sync now and before launching
   MynaCAD. Every call now goes through `ProjectStore.Saves` (`Office.Shared/ProjectSaveCoordinator.cs`): one save body at a time; a request made
   while a save runs waits, and is answered by that save when it already read every edit made before the request. `ProjectStore.IsDirty` is
   backed by the coordinator's edit generation, so a save clears only the edits it read. A failure names its part (`SavePart`: document,
   configuration, file, adoption) with a user-facing message. **Not routed through it:** the document write inside `OpenCreatedAsync` (a project
   being created, before any other save can be requested).
5. **No MynaOps autosave.** Unsaved operations edits are lost on a crash. CAD has snapshots that never touch the file. **Decision:** whether the
   shell adds an equivalent for the project document. Not in the plan; listed so it is not assumed.
6. **`config.*` has two writers.** MynaOps publishes on Save and MynaCAD writes from its project configuration commands. In one process the shell
   should be the only publisher.

7. **A first save to an existing file wrote into it. Fixed (owner decision 2026-11-29: replace with a backup).** When a project without a
   `.acly` is saved (Save, or Save as of such a project) to a file that already exists, a fresh project file is written under a temporary name
   beside it, the existing file is kept as a `before-replace` backup in its `.backups` folder, and the new file is renamed over it. Refused while
   the existing file is open in another program. `Office.Shared/ProjectFirstSave.cs`.

## Failure injection results (task 2.6)

| Failure | What the file holds afterwards |
|---|---|
| MynaOps killed inside its save transaction | The last good project: revision, record, drawing, take-off and assets unchanged; the next save succeeds at once |
| Drawing write committed, then MynaOps killed inside its save | The new drawing (its revision only) and the record as last saved; the unsaved record is not partly in the file |
| Killed inside Save as, after the copy is written | The original and the chosen name unchanged; the dead process's temporary copy is removed by the next Save as of that name |
| Killed inside a first save over an existing file | The existing file whole; no backup made yet |
| Killed just before the rename over a file a killed writer left with its log | The old file whole, including what was only in its log (the log is folded in before it is removed) |
| Disk full (SQLite page limit) during a save | Nothing written; "the disk is full"; a retry with space succeeds |

## Competing writers (task 2.7)

MynaCAD never writes `project_doc`, so a changed record means another MynaOps (standalone, older, or on another computer) or a tool that edits
the file directly. Each save compares the record in the file with the one this window read or last wrote (`ProjectDocBase`, SHA-256) inside its
write lock and writes nothing on a difference until the user chooses. `config.*` is still merged rather than compared: MynaCAD writes it too, and
the merge keeps what MynaOps does not edit. With **Overwrite**, the record is replaced without comparing again, so a write that lands while the dialog
is open is replaced too; Save as a new file never touches the original.

## What was run

- `cargo test -p aad-odp` (Linux): all tests pass, including `four_writers_and_a_reader_on_one_file`.
- `dotnet test Office.Shared.Tests` (Linux, .NET 8): 249 passed, 16 failed. The failures are Windows-only tests (named mutexes in `AiHost`,
  Windows path hashing in `ProjectLease`, `powershell.exe`, launcher paths, a CRLF fixture). `OdpFileTests`, `ProjectSessionTests`,
  `ConfigPublishTests` and `ProjectAdoptionTests` pass.
- `dotnet test AQC.CadImport.Tests` (Linux): 110 passed.

Not run: anything in `BBSApp`, `aad-host` on Windows, or a live save from either application.
