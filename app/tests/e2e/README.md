# Manual UI checks (desktop session, built app)

These are **not** run in CI. They drive the built AORMS-Works window with UI Automation after a local build on Windows.

```powershell
powershell -File AORMS-Works\app\tests\e2e\run-e2e.ps1
# A project file with a take-off already in it:
powershell -File AORMS-Works\app\tests\e2e\uia-project-takeoff.ps1 -Exe $exe -Project (Resolve-Path AORMS-Works\app\Office.Shared.Tests\Fixtures\small.acly)
```

**Take-off:** pass the `.acly` on the command line (as the script does) or use **File › Open project…**, then **File › Take-off…**. A take-off
is measured and recorded on the Drafting page (Ctrl+0), which writes it into the same project file.

**`bbs_engine.dll`:** Visual Studio 2022 Build Tools with the C++ workload; from `AORMS-Works\app`: `vcvars64.bat`, then `cmake -B build -G Ninja` and
`cmake --build build`. `run-e2e.ps1` copies `build\bbs_engine.dll` next to `AORMS-Works.exe` when it exists.

**`aorms_cad_host.dll`:** from `AORMS-Works\engine`, `cargo build --release -p aorms-cad-host`; the app build copies it beside `AORMS-Works.exe` (see `AormsWorks.csproj`).

**CAD bridge:** **Import from CAD** / **Export for CAD** with a real `aorms-works-bridge` export (see `docs/bridge/`).
