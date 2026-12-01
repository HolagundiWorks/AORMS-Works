# Windows run checklist

Everything built and tested on Linux that still needs a Windows x64 machine, in the order to run it. Sections 1 and 2 also run in the
repository's CI on a Windows runner (`.github/workflows/aorms-works-ci.yml`); a passing run stands in for them. Section 3 is manual.

## 1. Build (from the repository root)

1. Drafting engine: from `engine`, `cargo build --release -p aorms-cad-host` (gives `target/release/aorms_cad_host.dll`).
2. Operations engine: from `app` in a Developer PowerShell, `cmake -S . -B build -G Ninja -DCMAKE_BUILD_TYPE=Release`,
   `cmake --build build`, then `build\bbs_tests.exe` (expected: 0 failures, as on Linux).
3. The app: from `app`, `dotnet build AormsWorks/AormsWorks.csproj -c Release -p:Platform=x64 -p:WindowsPackageType=None`. Expected: builds,
   and `AORMS-Works.exe` has `aorms_cad_host.dll` and `bbs_engine.dll` beside it. The C# was only built on Linux without XAML; the
   XAML-generated names and the renamed `AormsWorks` / `Aorms.Ui` namespaces are compiled here for the first time.
4. The installer: `powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1` gives `artifacts\installer\AORMS-Works-Setup-<v>.exe`.

## 2. Automated tests (from `app`)

1. `dotnet test Office.Shared.Tests`. Expected: all pass. On Linux 301 pass and 11 fail, all Windows-only (named mutexes, Windows path hashing,
   `powershell.exe`, a CRLF fixture); those 11 should pass here.
2. `dotnet test AormsWorks.Logic.Tests`. Expected: 19 pass (as on Linux), including the reference estimate and the settings copy.
3. `dotnet test AormsWorks.Takeoff.Tests`. Expected: 111 pass.
4. From `engine`: `cargo test --workspace` (now including `aorms-cad-host`) and `cargo clippy --workspace -- -D warnings`.

## 3. Manual checks in the app

| Do | Expect |
|---|---|
| Open a project, show Drafting (Ctrl+0) | The project's drawing opens (not a scratch drawing); the file name is shown |
| Draw a wall from the command box (for example `wall`), switch to Estimate and back | The wall, zoom and selection are there |
| Resize the window; repeat at 100% and 150% display scale, navigation pane open and closed | The drawing follows the area, mouse positions match |
| Ctrl+S on Drafting and on Estimate; close and reopen | Drawing and record saved; title marker cleared only after the save |
| Settings or Levels with two levels of the same name, Save | "Save failed: Nothing was saved: …"; still marked unsaved |
| New project without a file: press Save twice quickly | One file picker |
| In a project with no file, fetch an annotated drawing, save | The PDF moved to `<name>.assets/annotated/` and opens from the Take-off page |
| Two AORMS-Works on one file over a share: save in one, then in the other | The conflict dialog: Overwrite, Save as a new file, Cancel behave as labelled |
| Start without `aorms_cad_host.dll`, show Drafting; add the DLL, Retry | The Drafting tab is there; the reason and Retry; other pages and Save work meanwhile; Retry opens the drawing |
| File > Show drawing, and Home > Show drawing | The Drafting page with the project's drawing; no other program starts |
| File > Import drawing (DWG/DXF)… with a project open, then Import into project; and with no project open, Home > Import drawing… then New project | The drawing is imported on the Drafting page ("Imported … Save to keep it."); Save keeps it; nothing is written beside the DWG |
| Project database: Compact and Restore with the drawing open (saved), then with unsaved drawing edits | Saved: the drawing closes, the action runs, the drawing reopens on the Drafting page. Unsaved: refused, nothing changed |
| Close the window with an unsaved drawing; Cancel; then Don't save | Asked naming the drawing; Cancel keeps both; Don't save closes |
| Click the drawing, then press Ctrl+S, Ctrl+3, Escape during a command | Save, Civil BOQ tab, command cancelled (the canvas never takes focus) |
| Ctrl+S while a grid cell is being edited | The cell's value is in the saved project |
| Import a take-off, open the File menu; undo it; draw, then Undo in drawing | "Undo import of <drawing> (estimate rows: …)"; then disabled; the drawing edit undone, estimate untouched |
| Save a changed drawing without recording the take-off, open Take-off | "measured before the drawing's last save" on that drawing; rows still importable |
| Create a project in the wizard, open Estimate | No sample rows (no MW1); the start screen before any project still shows samples |
| Show and hide Drafting 50 times, open and close a project 20 times | No sustained growth in GDI/USER handles or private bytes |
| Copy a settings folder of the earlier estimating program into `%LocalAppData%`, delete `%LocalAppData%\AORMS-Works`, start | Rate books, link rules and recent projects are there; the earlier folder is untouched |
| Open a project file with the earlier extension (AORMS-Hub `docs/LEGACY-NAMES.md`) and a drawing last saved by the earlier drafting program | The project is imported as `.acly`; the drawing's plot scale, paper and display units are kept; its opening blocks count as openings |
| Import a bridge file written before the rename | It imports like a current one |

## 4. Still to decide or do after this run

- Record the baseline builds and settle on one Windows App SDK version.
- The suite's open questions: AORMS-Hub `docs/ecosystem/DEFERRED-DECISIONS.md`.
