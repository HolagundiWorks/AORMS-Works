# Windows run checklist

Everything implemented on Linux (2026-11-29 and 2026-11-30) that still needs a Windows x64 machine, in the order to run it. AORMS-Works builds from
`AORMS-Works/` alone ([AORMS-Works/README.md](../AORMS-Works/README.md)); MynaOps (section 4) is checked separately. Each item names the task in
[IMPLEMENTATION.md](IMPLEMENTATION.md) and the expected result. Record results in that page's task rows.

Sections 1 and 2 (without MynaCAD's own `cargo xtask ci`) also run in the repository's CI on a Windows runner,
`.github/workflows/aorms-works-ci.yml`; its results stand in for them when it passes. Section 3 is manual.

## 1. Build (from `AORMS-Works/`)

1. Drafting engine: from `AORMS-Works/engine`, `cargo build --release -p aad-host` (gives `target/release/aad_host.dll`).
2. Operations engine: from `AORMS-Works/app` in a Developer PowerShell, `cmake -S . -B build -G Ninja -DCMAKE_BUILD_TYPE=Release`,
   `cmake --build build`, then `build\bbs_tests.exe` (expected: 0 failures, as on Linux).
3. The app: from `AORMS-Works/app`, `dotnet build BBSApp/BBSApp.csproj -c Release -p:Platform=x64 -p:WindowsPackageType=None`. Expected: builds,
   and `AORMS-Works.exe` has `aad_host.dll` and `bbs_engine.dll` beside it (the project picks up both). The C# was only type-checked on Linux
   without XAML; the XAML-generated names are compiled here for the first time.
4. The installer: `powershell -ExecutionPolicy Bypass -File AORMS-Works\installer\build-installer.ps1` gives `AORMS-Works\artifacts\installer\AORMS-Works-Setup-<v>.exe`.

## 2. Automated tests (from `AORMS-Works/app`)

1. `dotnet test Office.Shared.Tests`. Expected: all pass. On Linux 301 pass and 11 fail, all Windows-only (named mutexes, Windows path hashing,
   `powershell.exe`, a CRLF fixture); those 11 should pass here.
2. `dotnet test BBSApp.Logic.Tests`. Expected: 17 pass (as on Linux), including the reference estimate (`EstimateBaselineTests`).
3. `dotnet test AQC.CadImport.Tests`. Expected: 110 pass.
4. From `AORMS-Works/engine`: `cargo test --workspace` (now including `aad-host`) and `cargo clippy --workspace -- -D warnings`.

## 3. Manual checks in the shell

| Task | Do | Expect |
|---|---|---|
| 1.2, 3.2 | Open a project, show Drafting (Ctrl+0) | The project's drawing opens (not a scratch drawing); the file name is shown |
| 3.2 | Draw a wall from the command box (for example `wall`), switch to Estimate and back | The wall, zoom and selection are there |
| 1.2 | Resize the window; repeat at 100% and 150% display scale, navigation pane open and closed | The drawing follows the area, mouse positions match |
| 2.2, 3.2 | Ctrl+S on Drafting and on Estimate; close and reopen | Drawing and record saved; title marker cleared only after the save |
| 2.2 | Settings or Levels with two levels of the same name, Save | "Save failed: Nothing was saved: …"; still marked unsaved |
| 2.3 | New project without a file: press Save twice quickly | One file picker |
| 2.4 | Save as with MynaCAD closed; then with the drawing unsaved; then over an existing file | New file opens with the same drawing, take-off and estimate; "Save the project first"; the replaced file kept as `before-save-as` |
| 2.5 | In a project with no file, fetch an annotated drawing, save | The PDF moved to `<name>.assets/annotated/` and opens from the Take-off page |
| 2.7 | Two MynaOps on one file over a share: save in one, then in the other | The conflict dialog: Overwrite, Save as a new file, Cancel behave as labelled |
| 1.5 | Start without `aad_host.dll`, show Drafting; add the DLL, Retry | The Drafting tab is there; the reason and Retry; other pages and Save work meanwhile; Retry opens the drawing |
| O3 | File > Show drawing, and Home > Show drawing | The Drafting page with the project's drawing; no other program starts |
| O3 | File > Import drawing (DWG/DXF)… with a project open, then Import into project; and with no project open, Home > Import drawing… then New project | The drawing is imported on the Drafting page ("Imported … Save to keep it."); Save keeps it; nothing is written beside the DWG |
| O3 | Project database: Compact and Restore with the drawing open (saved), then with unsaved drawing edits | Saved: the drawing closes, the action runs, the drawing reopens on the Drafting page. Unsaved: refused, nothing changed |
| 3.2 | With the drawing open in Drafting, start MynaCAD on the same project from Explorer | MynaCAD does not open it |
| 3.2 | With MynaCAD already open on the project, show Drafting | "MynaCAD has this project open in its own window" and Retry |
| 3.2 | Close the window with an unsaved drawing; Cancel; then Don't save | Asked naming the drawing; Cancel keeps both; Don't save closes |
| 3.3 | Click the drawing, then press Ctrl+S, Ctrl+3, Escape during a command | Save, Civil BOQ tab, command cancelled (the canvas never takes focus) |
| 3.3 | Ctrl+S while a grid cell is being edited | The cell's value is in the saved project |
| 3.4 | Import a take-off, open the File menu; undo it; draw, then Undo in drawing | "Undo import of <drawing> (estimate rows: …)"; then disabled; the drawing edit undone, estimate untouched |
| 4.4 | Save a changed drawing without recording the take-off, open Take-off | "measured before the drawing's last save" on that drawing; rows still importable |
| R6 | Create a project in the wizard, open Estimate | No sample rows (no MW1); the start screen before any project still shows samples |
| AORMS-Works | Install AORMS-Works on a machine with MynaOps and MynaCAD installed; double-click a `.acly`; File > Open an `.osp`; in MynaCAD open an `.osp` and a DWG with an old `.osp` working copy beside it | AORMS-Works installs to `%LocalAppData%\Programs\AORMS-Works` and MynaOps and MynaCAD stay installed and start; its first start copies MynaOps' settings to `%LocalAppData%\AORMS-Works`; the `.acly` opens in AORMS-Works; the `.osp` is imported as a `.acly` after the question (an existing `.acly` offered instead); MynaCAD imports it the same way and carries the working copy over with its edits |
| O3 | Open one project in MynaOps and in AORMS-Works at once; then in AORMS-Works while MynaCAD has it | The second is refused as "open in another AORMS-Works or MynaOps window"; with MynaCAD holding it, AORMS-Works's Drafting page says MynaCAD has it open and AORMS-Works does not ask MynaCAD to close |
| 1.6 | Show and hide Drafting 50 times, open and close a project 20 times | No sustained growth in GDI/USER handles or private bytes |

## 4. MynaOps (from `MynaOPS/BBSDesktop`)

1. Build and test as before the split: `cmake` into `build`, `dotnet test` of `Office.Shared.Tests`, `BBSApp.Logic.Tests` (17 pass on Linux) and
   `AQC.CadImport.Tests`, then `dotnet build BBSApp/BBSApp.csproj -c Release -p:Platform=x64 -p:WindowsPackageType=None`.
2. In the running app: the window says MynaOps; there is no Drafting tab and Ctrl+0 does nothing; Open MynaCAD starts MynaCAD on the project.
3. Install with its installer: `.acly` opens in MynaOps; no `.osp` association remains (the `.acly` key is no longer deleted by the script).

## 5. Still to decide or do after this run

- Phase 1 tasks 1.3 (baseline builds recorded) and 1.4 (one Windows App SDK version).
- Questions in [LICENSING-REVIEW.md](LICENSING-REVIEW.md).
- Revisit any of the decisions taken by recommendation (IMPLEMENTATION.md, R1 to R6).
