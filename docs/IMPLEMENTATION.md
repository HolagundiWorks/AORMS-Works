# MynaWorks implementation work breakdown

This page breaks the [roadmap](../ROADMAP.md) and the implementation plan (`docs/MynaWorks Implementation Plan.docx`) into tasks that each end in
a check someone can run. It records where each task can be built and tested. It does not change the order, owners or exit evidence in the
roadmap.

## Where work can be verified

| Surface | Linux container (cloud session) | Windows x64 machine |
|---|---|---|
| MynaCAD Rust crates (`aad-odp`, `aad-engine`, `aad-io`, …) | Builds and tests (`cargo test -p aad-odp` passed, 2026-11-29) | Yes |
| `aad_host.dll`, swap chain, Win32 child window | No | Yes |
| `Office.Shared` (.osp, session, lease, config, adoption) | `dotnet test Office.Shared.Tests`: 249 of 265 pass; the 16 failures are Windows-only (named mutexes, `C:\` path hashing, `powershell.exe`, CRLF fixture) | Yes |
| `AQC.CadImport` (take-off import, matching) | `dotnet test AQC.CadImport.Tests`: 110 of 110 pass | Yes |
| `BBSApp` WinUI shell, `O.Ui`, `bbs_engine.dll` | No | Yes |

The Linux results above were run on .NET SDK 8 and Rust 1.97 on 2026-11-29. Phase 2 storage work in `Office.Shared` and `aad-odp`, and the
Phase 4 matching rules in `AQC.CadImport`, can be developed and tested without Windows. Everything that touches a window, a DLL or the shell's
dispatcher requires a Windows run before its task is marked done.

## Phase 1: drafting host (in progress)

| # | Task | Status | Check |
|---|---|---|---|
| 1.1 | Isolated viewport probe (`prototype/`) | Compiles; missing-library path checked | Run the probe with a trusted `aad_host.dll`; record DLL revision, Windows build, scale |
| 1.2 | Scratch drafting preview in the Ops shell (`BBSApp/Views/DraftingPreview.cs`) | Builds on .NET SDK 8.0.428; not run with a live DLL | Draw, switch to Home and back, resize, close; at 100% and 150% |
| 1.3 | Baseline builds of both shells on one machine; record revisions and toolchains | Pending | Build log and version table committed to this page |
| 1.4 | Choose one Windows App SDK version (CAD 1.6.250205002, Ops 1.6.250108002) | Pending, after 1.3 | Both shells build and run on the chosen version |
| 1.5 | Graphics-failure path: keep the project usable, show the error in Drafting, allow Retry | Not started | Force `aad_host_embed` failure; Retry succeeds after the cause is removed |
| 1.6 | Handle and memory counts across 50 show/hide and 20 create/destroy cycles | Not started | No sustained growth in GDI/USER handles or private bytes |

`DraftingPreview` currently disposes the host on any error, so there is no retry. Task 1.5 replaces that with a retained error state and a Retry
button. The preview uses its own scratch drawing; binding it to the open project belongs to Phase 3 after the session work in Phase 2.

## Phase 2: one session saves the project

The first deliverable is the writer inventory: [WRITE-OWNERSHIP.md](WRITE-OWNERSHIP.md). It lists every code path that writes the `.osp` or a file
the project depends on, and the gaps against the plan. The tasks below follow from it.

| # | Task | Where | Check (runs on Linux unless noted) |
|---|---|---|---|
| 2.1 | Writer inventory and owner per table | docs | Reviewed by the storage owner |
| 2.2 | **Done for existing files.** Ops save is one revision: `project_doc` and `config.*` in one `BEGIN IMMEDIATE` transaction (`OdpFile.Batch`, `ProjectSave.Commit`); the dirty flag clears only after the commit | `Office.Shared/OdpFile.cs`, `ProjectSave.cs`, `BBSApp/Services/OpsProject.cs`, `BBSApp/MainWindow.Project.cs` | `ProjectSaveTests` (6 tests, Linux, pass). `BBSApp` not compiled: the WinUI XAML compiler only runs on Windows. Needs a Windows build and a manual Save with an invalid level list |
| 2.3 | **Done.** `ProjectSaveCoordinator` in `Office.Shared`: serializes saves of the open project, owns the dirty state as an edit generation (a save clears only the edits it read), coalesces a request already covered by the running save, and reports which part failed (`SavePart`, `ProjectSaveException`) | `Office.Shared/ProjectSaveCoordinator.cs`, `ProjectSave.cs`; `BBSApp/Services/ProjectStore.cs`, `MainWindow.Project.cs` | `ProjectSaveCoordinatorTests` (7) and 4 more `ProjectSaveTests` pass on Linux. `BBSApp` not compiled (Windows-only XAML compiler). Windows check: press Save twice quickly on a new project (one file picker), and Save while MynaCAD writes the file |
| 2.4 | **Done.** Save As for Ops (`Office.Shared/ProjectSaveAs.cs`, File > Save as): refuse while MynaCAD holds the project; copy with `VACUUM INTO` to a temporary name beside the target; write the document and configuration into the copy (one revision); validate (opens, same project ID, same row counts, document, integrity check); back up and replace an existing target; then switch the session and move the annotated PDFs. Project ID is kept (owner decision 2026-11-29) | `Office.Shared`, `BBSApp` | `ProjectSaveAsTests` (8, including both MynaCAD-written fixtures) and one more coordinator test pass on Linux. `BBSApp` not compiled. Windows check: Save as with MynaCAD closed and open, over an existing file, then reopen the new file and compare drawing, take-off and estimate |
| 2.5 | **Done for the first save; Save As waits on 2.4.** Annotated PDFs stay in `<name>.assets/annotated/` beside the project file (owner decision, 2026-11-29: no format change). `AnnotatedFolder` (`Office.Shared`) moves them with the project: copy and verify SHA-256, save, then remove the old copies; a failed save removes the new copies. Used by the first save now (PDFs fetched before a project had a file are moved from the app data folder beside it) and by Save As (2.4) later | `Office.Shared/AnnotatedFolder.cs`; `BBSApp/Services/StoredAnnotatedDrawing.cs`, `MainWindow.Project.cs` | `AnnotatedFolderTests` (7) pass on Linux: move, verify, roll back, skip a missing or changed PDF, never remove a file outside the folder being left, name collisions. `BBSApp` not compiled. Windows check: fetch an annotated drawing in a project with no file, save it, open the PDF from the Take-off page. A bare copy of the `.osp` still loses the PDFs (accepted) |
| 2.6 | **Done on Linux.** Failure injection (`Office.Shared.Tests/FailureInjectionTests.cs`, child process `Office.Shared.CrashChild`). A real process is killed: inside a MynaOps save transaction; after a committed drawing write and inside the MynaOps save that follows; inside Save as after the copy is written; inside a first save over an existing file; and just before the rename over a file that a killed writer left with its log. Disk full is simulated with SQLite's page limit and retried. After each, the file is reopened and compared (revision, project ID, project record, drawing SHA-256, take-off rows, assets, integrity check) | `Office.Shared` (`ProjectFilePlace`), `Office.Shared.Tests`, new `Office.Shared.CrashChild` | 7 tests pass on Linux. Found and fixed: replacing a file deleted its log before the rename, so a kill in between lost what the log held; the log is now folded in first (the test fails without the fix). Not covered: MynaCAD's own commit (`aad-odp`) killed mid-write (its drawing write is stood in for by `OdpFile.SetDrawing`, the same SQLite transaction shape); a read-only file (not reproducible as root on Linux); the Windows run |
| 2.7 | Contention: a legacy standalone MynaCAD or MynaOps writes while the shell holds the project | Windows | The shell reports the competing revision before it overwrites (uses `change` and `sync.last`) |

Decided 2026-11-29: Save As keeps `meta.project_id` (a moved project, not a copy).

## Phase 3: workspaces in one window

Starts after the Phase 1 and Phase 2 gates. First tasks, for scheduling only:

1. Inventory every Ops page and CAD command that a workspace must expose; record it here as a table before moving any page.
2. Bind the drafting view to the session's project path through `aad_host_set_managed` / `aad_host_open_managed_start` instead of a scratch drawing.
3. Keyboard routing: Escape to `aad_host_cancel` while the canvas has focus, Ctrl+S to the shell save from any workspace.
4. Undo ownership per workspace, labelled as drawing or estimate.

## Phase 4: wall to estimate

The acceptance numbers are fixed by the plan: 4 × 3 × 0.20 m gives 2.40 m³; at 5,000 per m³ the line is 12,000; length 5 m gives 3.00 m³ and
15,000; a repeated import keeps one line. The import side (`AQC.CadImport`, `OspTakeoff`) can get a fixture test on Linux before the GUI exists:
build an `.osp` with one wall take-off row, import it twice, and assert one row with the expected quantity. The pricing side depends on
`bbs_engine.dll` and needs Windows.

## Phases 5 and 6

Module migration and release qualification are scheduled after the first user milestone. Licensing review starts now (roadmap item 6): MynaOps
is AGPL-3.0-or-later and MynaCAD is Apache-2.0 or MIT with clean-room rules; the integrated installer and any source moves wait on that review.

## Next steps

1. Storage owner reviews [WRITE-OWNERSHIP.md](WRITE-OWNERSHIP.md) and decides the Save As project ID policy.
2. Build `BBSApp` on Windows to compile-check task 2.2, then Save once normally and once with two levels of the same name.
3. Task 2.4 (Save As) needs the project ID decision first; Then 2.7 (contention with a legacy writer, Windows), and the Windows run of 2.2 to 2.6.
4. Run 1.2 and 1.3 on a Windows machine and record the results on this page.
