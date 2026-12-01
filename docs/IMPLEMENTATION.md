# AORMS-Works implementation work breakdown

> **Names (2026-12-01).** The combined application was named ACLAYS on 2026-11-30 and is **AORMS-Works** of the AORMS Suite since
> 2026-12-01; the entries below use the current name, including those written before the rename.

> **Since 2026-11-30 AORMS-Works is its own application in [`AORMS-Works/`](../AORMS-Works/README.md)** (owner decision O3 below). The work recorded on this
> page was done in `MynaOPS/BBSDesktop` and `MynaCAD` and is carried in that folder: `AORMS-Works/app` holds the shell, `Office.Shared` and the
> tests (paths below such as `BBSApp/...` and `Office.Shared/...` are under it), `AORMS-Works/engine` the engine crates. MynaOps went back to being
> MynaOps (no Drafting tab); its save and file work is kept.

This page breaks the [roadmap](../ROADMAP.md) and the implementation plan (`docs/MynaWorks Implementation Plan.docx`) into tasks that each end in
a check someone can run. It records where each task can be built and tested. It does not change the order, owners or exit evidence in the
roadmap.

## Where work can be verified

| Surface | Linux container (cloud session) | Windows x64 machine |
|---|---|---|
| MynaCAD Rust crates (`aad-odp`, `aad-engine`, `aad-io`, …) | Builds and tests (`cargo test -p aad-odp` passed, 2026-11-29) | Yes |
| `aad_host.dll`, swap chain, Win32 child window | No | Yes |
| `Office.Shared` (.acly, session, lease, config, adoption) | `dotnet test Office.Shared.Tests`: 249 of 265 pass; the 16 failures are Windows-only (named mutexes, `C:\` path hashing, `powershell.exe`, CRLF fixture) | Yes |
| `AQC.CadImport` (take-off import, matching) | `dotnet test AQC.CadImport.Tests`: 110 of 110 pass | Yes |
| `BBSApp` import, quantities and estimate logic (`BBSApp.Logic.Tests`, the files linked for net8.0) | `dotnet test BBSApp.Logic.Tests`: 11 of 11 pass | Yes |
| `bbs_engine` (C++ engine for bar bending and steel) | Builds with CMake and g++ (`cmake -S BBSDesktop -B BBSDesktop/build && cmake --build BBSDesktop/build`); its test program `bbs_tests` reports 0 failures (2026-11-29). .NET loads the Linux build when it is named `bbs_engine.dll` | Yes (MSVC) |
| `BBSApp` WinUI shell, `O.Ui`, `bbs_engine.dll` | Not buildable (the XAML compiler is a Windows program). A partial C# check is possible: compile `BBSApp/**/*.cs` and `O.Ui/**/*.cs` against the Windows App SDK reference assemblies with `EnableWindowsTargeting` and no XAML; only the XAML-generated names fail (2026-11-29: 1005 such errors, none in the files changed for 2.2 to 2.7; a planted error in `MainWindow.Project.cs` was reported) | Yes |

The repository's CI (`.github/workflows/aorms-works-ci.yml`) runs the Windows part on a hosted Windows x64 runner: the CAD host build, the three
.NET test projects and the MynaOps shell build with the host beside it, plus the source-layout check (`tools/check-layout.sh`) on Linux.
First run (2026-11-29, run 46324292606): **neither job started.** Both, the Linux one included, completed in two seconds with no runner and no log,
which points at the account's Actions billing or spending limit, or Actions being restricted for the repository, not at the workflow. Confirmed on 2026-11-30
(runs 46373940796 to 46375237627): every job carries the annotation "The job was not started because recent account payments have failed or
your spending limit needs to be increased. Please check the 'Billing & plans' section in your settings." Until that
is resolved the Windows part stays a manual run ([WINDOWS-CHECKLIST.md](WINDOWS-CHECKLIST.md)).

The Linux results above were run on .NET SDK 8 and Rust 1.97 on 2026-11-29. Phase 2 storage work in `Office.Shared` and `aad-odp`, and the
Phase 4 matching rules in `AQC.CadImport`, can be developed and tested without Windows. Everything that touches a window, a DLL or the shell's
dispatcher requires a Windows run before its task is marked done.

## Decisions taken by recommendation

On 2026-11-29 the owner asked for work to continue with the recommended choice wherever a decision was open. These are those choices; each can be
revised, and the page or code that carries it is named.

| # | Question | Choice taken | Why | Where |
|---|---|---|---|---|
| R1 | Running bills, correspondence and organisation pages (unreachable) | **Retired, as already decided:** MynaOps' CHANGELOG records that the Office, Accounts and HR & resources tabs were removed because MynaHub handles them (running bills and approvals live in MynaHub, fed by MynaOps' CSV export, MynaOPS docs/SUITE.md). They are not brought back; the plan's "running bills and back office" phase item is MynaHub's | The owner decided it earlier | none (the page files remain; deleting them is a later clean-up) |
| R2 | MynaCAD's 35 File commands | Recorded command by command in [WORKSPACE-INVENTORY.md](WORKSPACE-INVENTORY.md): project-level ones become the shell's, drawing outputs stay in Drafting | The shell owns the project (plan, "Shell and module responsibilities") | Inventory |
| R3 | Tools, Notes, Calc, Pomodoro windows | Stay separate windows owned by the main window | No behaviour lost; panels can come later | none |
| R4 | A key for the Drafting tab; F1 outside Drafting | **Ctrl+0** for Drafting (Ctrl+1 to Ctrl+7 keep their tabs; nothing happens when the Drafting tab is absent); F1 does nothing outside Drafting, as today | Keeps existing habits | `MainWindow.xaml.cs` `Window_KeyDown` |
| R5 | Control channel for the drawing in the window | Not offered yet; agents keep `aad-cli mcp` headless | The plan asks for a consent flow and schema first | none |
| R6 | Sample members in new projects | A project the wizard creates, or a MynaCAD file opened without a MynaOps record, starts with **no sample members**; the samples stay only in the start state before any project is open | An estimate should hold only what was measured (the plan's "expect one priced line") | `ProjectStore.Reset(withSamples)`, `OpsProject.SeedStoreFromConfig`, `ProjectFiles.OpenInto` |
| O1 | Licence of AORMS-Works | **Owner's answer (2026-11-30): keep the same open source licences.** The combined application is AGPL-3.0-or-later as MynaOps is, with MynaOps' commercial option; MynaCAD MIT OR Apache-2.0; MynaUI MIT | Owner decision, not a recommendation | `LICENSING.md`, `docs/LICENSING-REVIEW.md` |
| O3 | AORMS-Works independent of MynaCAD and MynaOps | **Owner's answer (2026-11-30): its own application in its own folder.** `AORMS-Works/` holds a copy of the engine crates (`engine/`, [ENGINE-COPY](../AORMS-Works/docs/ENGINE-COPY.md)), the operations app, `O.Ui` and the installer, and builds from there alone. The drawing opens only on its own Drafting page; the launcher of a separate MynaCAD is removed. Own identity: `AORMS-Works.exe`, AppId, install and settings folders, pipe and AI host names. MynaCAD and MynaOps stay separate products; MynaOps lost the Drafting tab. Shared on purpose: the `.acly` format and the leases | Owner decision, not a recommendation | `AORMS-Works/README.md`, `tools/check-layout.sh` |

## Phase 1: drafting host (in progress)

| # | Task | Status | Check |
|---|---|---|---|
| 1.1 | Isolated viewport probe (`prototype/`) | Compiles; missing-library path checked | Run the probe with a trusted `aad_host.dll`; record DLL revision, Windows build, scale |
| 1.2 | Scratch drafting preview in the Ops shell (`BBSApp/Views/DraftingPreview.cs`) | Builds on .NET SDK 8.0.428; not run with a live DLL | Draw, switch to Home and back, resize, close; at 100% and 150% |
| 1.3 | Baseline builds of both shells on one machine; record revisions and toolchains | Pending | Build log and version table committed to this page |
| 1.4 | Choose one Windows App SDK version (CAD 1.6.250205002, Ops 1.6.250108002) | **Settled for AORMS-Works by decision O3** (2026-11-30): AORMS-Works has one WinUI app; its `BBSApp` and `O.Ui` both reference 1.6.250108002, and MynaCAD's shell (1.6.250205002) is not part of it. MynaCAD and MynaOps each keep their own. Confirmed when the AORMS-Works app builds and runs on Windows (WINDOWS-CHECKLIST.md 1.3) | The AORMS-Works app builds and runs on that version |
| 1.5 | Graphics-failure path: keep the project usable, show the error in Drafting with the engine's reason (`aad_host_last_error`), and offer **Retry**, which destroys the failed host and starts a new one. Leaving Drafting and closing the window behave as before | Code done, not run (`BBSApp/Views/DraftingPreview.cs`) | Force an `aad_host_embed` failure (for example a missing or wrong-architecture `aad_host.dll`); Drafting shows the reason and Retry; navigate to other pages and save meanwhile; add the DLL and Retry succeeds |
| 1.6 | Handle and memory counts across 50 show/hide and 20 create/destroy cycles | Not started | No sustained growth in GDI/USER handles or private bytes |
| 1.7 | **Done on Linux.** The comparison set (plan, Phase 1: "capture reference drawings, quantities and reports"): the small-house take-off fixture imported and estimated, every civil, material and steel line kept as a reference file, compared on every test run | `BBSApp.Logic.Tests/Baselines`, the native engine from `BBSDesktop/build` (CMake, as the installer builds it) | `EstimateBaselineTests` passes against `Baselines/small-house-estimate.json` (22 import changes; 12 civil lines, 3 material lines, no steel) and fails when one quantity in the reference is changed. What the reference shows is what the Estimate page computes right after an import: no plaster or painting until they are finalized on their pages, and no steel because imported columns and slabs carry no reinforcement yet (the engine runs and reports no bars). Regenerate only on purpose (`AORMS_WORKS_UPDATE_BASELINE=1`) and review the diff |

`DraftingPreview` used to dispose itself on any error, with no way back; task 1.5 keeps it alive in a failed state with a Retry button. The preview uses its own scratch drawing; binding it to the open project belongs to Phase 3 after the session work in Phase 2.

## Phase 2: one session saves the project

The first deliverable is the writer inventory: [WRITE-OWNERSHIP.md](WRITE-OWNERSHIP.md). It lists every code path that writes the `.acly` or a file
the project depends on, and the gaps against the plan. The tasks below follow from it.

| # | Task | Where | Check (runs on Linux unless noted) |
|---|---|---|---|
| 2.1 | Writer inventory and owner per table | docs | Reviewed by the storage owner |
| 2.2 | **Done for existing files.** Ops save is one revision: `project_doc` and `config.*` in one `BEGIN IMMEDIATE` transaction (`OdpFile.Batch`, `ProjectSave.Commit`); the dirty flag clears only after the commit | `Office.Shared/OdpFile.cs`, `ProjectSave.cs`, `BBSApp/Services/OpsProject.cs`, `BBSApp/MainWindow.Project.cs` | `ProjectSaveTests` (6 tests, Linux, pass). `BBSApp` not compiled: the WinUI XAML compiler only runs on Windows. Needs a Windows build and a manual Save with an invalid level list |
| 2.3 | **Done.** `ProjectSaveCoordinator` in `Office.Shared`: serializes saves of the open project, owns the dirty state as an edit generation (a save clears only the edits it read), coalesces a request already covered by the running save, and reports which part failed (`SavePart`, `ProjectSaveException`) | `Office.Shared/ProjectSaveCoordinator.cs`, `ProjectSave.cs`; `BBSApp/Services/ProjectStore.cs`, `MainWindow.Project.cs` | `ProjectSaveCoordinatorTests` (7) and 4 more `ProjectSaveTests` pass on Linux. `BBSApp` not compiled (Windows-only XAML compiler). Windows check: press Save twice quickly on a new project (one file picker), and Save while MynaCAD writes the file |
| 2.4 | **Done.** Save As for Ops (`Office.Shared/ProjectSaveAs.cs`, File > Save as): refuse while MynaCAD holds the project; copy with `VACUUM INTO` to a temporary name beside the target; write the document and configuration into the copy (one revision); validate (opens, same project ID, same row counts, document, integrity check); back up and replace an existing target; then switch the session and move the annotated PDFs. Project ID is kept (owner decision 2026-11-29) | `Office.Shared`, `BBSApp` | `ProjectSaveAsTests` (8, including both MynaCAD-written fixtures) and one more coordinator test pass on Linux. `BBSApp` not compiled. Windows check: Save as with MynaCAD closed and open, over an existing file, then reopen the new file and compare drawing, take-off and estimate |
| 2.5 | **Done for the first save; Save As waits on 2.4.** Annotated PDFs stay in `<name>.assets/annotated/` beside the project file (owner decision, 2026-11-29: no format change). `AnnotatedFolder` (`Office.Shared`) moves them with the project: copy and verify SHA-256, save, then remove the old copies; a failed save removes the new copies. Used by the first save now (PDFs fetched before a project had a file are moved from the app data folder beside it) and by Save As (2.4) later | `Office.Shared/AnnotatedFolder.cs`; `BBSApp/Services/StoredAnnotatedDrawing.cs`, `MainWindow.Project.cs` | `AnnotatedFolderTests` (7) pass on Linux: move, verify, roll back, skip a missing or changed PDF, never remove a file outside the folder being left, name collisions. `BBSApp` not compiled. Windows check: fetch an annotated drawing in a project with no file, save it, open the PDF from the Take-off page. A bare copy of the `.acly` still loses the PDFs (accepted) |
| 2.6 | **Done on Linux.** Failure injection (`Office.Shared.Tests/FailureInjectionTests.cs`, child process `Office.Shared.CrashChild`). A real process is killed: inside a MynaOps save transaction; after a committed drawing write and inside the MynaOps save that follows; inside Save as after the copy is written; inside a first save over an existing file; and just before the rename over a file that a killed writer left with its log. Disk full is simulated with SQLite's page limit and retried. After each, the file is reopened and compared (revision, project ID, project record, drawing SHA-256, take-off rows, assets, integrity check) | `Office.Shared` (`ProjectFilePlace`), `Office.Shared.Tests`, new `Office.Shared.CrashChild` | 7 tests pass on Linux. Found and fixed: replacing a file deleted its log before the rename, so a kill in between lost what the log held; the log is now folded in first (the test fails without the fix). Not covered: MynaCAD's own commit (`aad-odp`) killed mid-write (its drawing write is stood in for by `OdpFile.SetDrawing`, the same SQLite transaction shape); a read-only file (not reproducible as root on Linux); the Windows run |
| 2.7 | **Done on Linux.** Contention: another writer changes the project record while the shell holds the project. The shell remembers the record it read or last saved (`ProjectDocBase`: revision and SHA-256, set by every open and save); Save, Save as and Sync now compare the record in the file with it inside the write lock. On a difference nothing is written and the user chooses **Overwrite**, **Save as a new file** (the original keeps the other changes) or **Cancel**, told the competing revision and, when `sync.last` is that revision, the program and time | `Office.Shared/ProjectSave.cs`, `ProjectSaveAs.cs`, `ProjectFirstSave.cs`; `BBSApp/Services/ProjectFiles.cs`, `ProjectStore.cs`, `OpsProject.cs`, `MainWindow.Project.cs` | `ContentionTests` (10) pass on Linux: a second connection, a later MynaCAD revision (writer not misnamed), a legacy writer that logs nothing, a record added to a file that had none, Save as from a stale record, and a separate standalone process. Not a conflict: MynaCAD's drawing and take-off writes, the same record written again. Windows: two MynaOps on one file over a share, and the dialog |

Decided 2026-11-29: Save As keeps `meta.project_id` (a moved project, not a copy).

## Phase 3: workspaces in one window

Starts after the Phase 1 and Phase 2 gates. First tasks, for scheduling only:

1. **Done (inventory).** Every Ops page and CAD command a workspace must expose, the shortcuts that collide, and the integrations to keep: [WORKSPACE-INVENTORY.md](WORKSPACE-INVENTORY.md), with five owner decisions.
2. **Code done, not run.** Bind the drafting view to the session's project path through `aad_host_set_managed` / `aad_host_open_managed_start` instead of a scratch drawing: [DRAFTING-WORKSPACE.md](DRAFTING-WORKSPACE.md) (design, lifecycle, saving, acceptance, what was built).
3. Keyboard routing: Escape to `aad_host_cancel` while the canvas has focus, Ctrl+S to the shell save from any workspace. **Escape done (window key handler on the Drafting page; the canvas never takes focus, WORKSPACE-INVENTORY.md, Keyboard); command box added: Enter sends the line to the drawing, the prompt and history show above it. Function-key toggles and Dynamic Input are not ported.** MynaOps' window key handler now saves on Ctrl+S and runs Save as on Ctrl+Shift+S from every page (not run; check on Windows that a cell being edited is committed first, and that the keys reach the shell while the drafting canvas has focus).
4. Undo ownership per workspace, labelled as drawing or estimate. **Code done (the import part tested on Linux).** Each editor keeps its own undo,
   as the plan says. The File menu's import undo says what it affects ("Undo import of <drawing> (estimate rows: 1 added, 2 updated)",
   `CadImportService.UndoLabel`) and is disabled when there is nothing to undo; a new item **Undo in drawing (drawing geometry)** runs the engine's
   `undo` on the Drafting view's drawing, and is disabled unless a drawing is open there. Text fields and grids keep their controls' own undo
   (Ctrl+Z). A cross-workspace undo history is out of scope.

## Phase 4: wall to estimate

The acceptance numbers are fixed by the plan: 4 × 3 × 0.20 m gives 2.40 m³; at 5,000 per m³ the line is 12,000; length 5 m gives 3.00 m³ and
15,000; a repeated import keeps one line; undoing the approved update gives the previous estimate while the drawing stays revised.

| # | Task | Where | Check |
|---|---|---|---|
| 4.1 | **Done.** Test the shell's import and estimate logic without Windows: `BBSApp.Logic.Tests` compiles `BBSApp/Services`, `BBSApp/Models` and `Branding.cs` for net8.0 (linked, not copied), leaving out the files that need WinUI, Windows APIs or QuestPDF | `BBSDesktop/BBSApp.Logic.Tests` | Builds on Linux with no errors and runs in `dotnet test` (2026-11-29) |
| 4.2 | **Done on Linux.** The worked acceptance case end to end: an `.acly` with one wall recorded the way MynaCAD records it (`takeoff_header`, `takeoff_row`), read through `OdpTakeoffAdapter` and `OspTakeoff`, previewed (`CadImportService.Prepare`), approved (`Apply`), priced (`EstimateCalculator.Build`) | `BBSApp.Logic.Tests/WallToEstimateTests.cs` | 2.40 m³ and 12,000; preview of 5 m shows one update; 3.00 m³ and 15,000 at the same rate; repeated import changes nothing; undo gives 12,000 and the file still holds 5 m; save and reopen keeps one priced line |
| 4.3 | **Done on Linux.** The plan's further cases: a second drawing with the same local reference, a deleted source item, drawing units, an opening deduction | same | Each update reaches its own item exactly once; a deleted item is reported and its row kept; a take-off not in millimetres is refused, never misread; a door in the wall deducts its area |
| 4.4 | Notify the session of a committed take-off revision and keep stale measurements visible (plan, Phase 4). **Notification: existing.** A revision MynaOps did not write (MynaCAD's save, which records the take-off, or the Drafting view's save) raises `ServedProject.Changed`, and the Take-off page refreshes. **Stale: done on Linux.** `Office.Shared/TakeoffFreshness.cs` compares the revision of a drawing's last take-off record (`change` rows for `takeoff_header`) with the revision of the drawing's last write (`drawing.revision`); the Take-off page lists a stale take-off with "measured before the drawing's last save" and keeps its rows | `Office.Shared`, `BBSApp/Views/TakeoffPage.cs` | `TakeoffFreshnessTests` (3) pass on Linux, including a file written by `aad-odp` (drawing at revision 1, take-off at 2: fresh); the page on Windows |

Results (2026-11-29, `BBSApp.Logic.Tests`: 7 in `WallToEstimateTests` and 4 in `MasonryWallBuildTests`, all passing). Two defects were found by the
acceptance case and fixed; each test failed before its fix:

- **Reopening a project changed measured wall thicknesses.** `MasonryWallBuild.EnsureWallBuild` snapped a wall whose unit and thickness are not in
  the "Wall build" list to the first build of its unit, so the plan's 200 mm brick wall came back as 230 mm (5 m: 17,250 instead of 15,000), and
  later imports treated the row as edited in MynaOps. A thickness that is present is now kept; the label follows it or is empty.
- **A repeated import replaced the undo step.** `CadImportService.Apply` made an undo step even for an import that changed nothing, so the plan's
  sequence (approve the update, repeat the import, undo the update) undid nothing. An import without changes is now not an undo step.

**Decision needed:** `ProjectStore.Reset` (and so a project the wizard creates) seeds sample members: masonry wall `MW1` on the plinth, sample
columns, beams and slabs. They are priced with the rest, so a new project's estimate is not only what was measured (the plan's "expect one priced
line"). Keep the samples, drop them for projects created in the wizard, or mark them as samples. The tests clear them.

Pricing uses the C# estimate (`EstimateCalculator`, `CivilBoqCalculator`); `bbs_engine.dll` is only called for reinforcement (columns, beams, slabs,
footings), which a wall-only case does not reach.

## Phases 5 and 6

Module migration and release qualification are scheduled after the first user milestone. Licensing review started (roadmap item 6):
[LICENSING-REVIEW.md](LICENSING-REVIEW.md) inventories the licences (MynaOps AGPL-3.0-or-later or commercial; MynaCAD MIT OR Apache-2.0 with
clean-room rules, `cargo xtask licenses` passing; MynaUI MIT; QuestPDF's revenue-dependent licence) and lists five questions for the release
owner. The integrated installer and any source moves wait on those answers.

## Next steps

1. The Windows run, in order: [WINDOWS-CHECKLIST.md](WINDOWS-CHECKLIST.md). Record each result in the task rows above.
2. Phase 1 task 1.3 (baseline builds recorded) on the same machine; 1.4 is confirmed by that build.
3. The release owner's answers to [LICENSING-REVIEW.md](LICENSING-REVIEW.md).
