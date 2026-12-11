# AORMS-Works

**AORMS-Works**, part of the AORMS Suite. One Windows x64 application for drafting, quantity take-off, estimating and
billing on one project file (`.acly`, [docs/ACLY-PROJECT-FILE.md](docs/ACLY-PROJECT-FILE.md)).

See the [AORMS Suite naming standards](https://github.com/HolagundiWorks/AORMS-Hub/blob/main/docs/ecosystem/BRANDING-STANDARDS.md) for current product and service names.

Its drawing is the **Drafting page** of its own window (Ctrl+0), drawn by the AORMS CAD engine (`aorms_cad_host.dll`); showing the drawing,
importing a DWG/DXF and taking the take-off all happen there. It installs as `AORMS-Works.exe` in `%LocalAppData%\Programs\AORMS-Works`
with its settings in `%LocalAppData%\AORMS-Works`. Two AORMS-Works windows never write one project at once: each takes the project's leases
(`.ops.lock`, `.cad.lock`) and waits for the other.

Files from earlier releases still open: older project files are imported into `.acly`, and the earlier settings folder is copied once on
first start. The values involved are listed in AORMS-Hub `docs/LEGACY-NAMES.md`. Suite plan: `HolagundiWorks/AORMS-Hub`, `docs/README.md`.

## Layout

| Folder | Contents | Licence |
|---|---|---|
| [engine](engine) | The 17 Rust crates of the drafting engine: AORMS Geometry, Drawing, CAD, Render, Exchange (DXF/DWG), Text, Colour, Takeoff, Graph, Project File, CAD Host, Auditor and the AI runtime and tools (registry: AORMS-Hub `docs/ecosystem/ENGINE-REGISTRY.md`) | MIT OR Apache-2.0 ([LICENSE-MIT](engine/LICENSE-MIT), [LICENSE-APACHE](engine/LICENSE-APACHE)) |
| [app](app) | The WinUI 3 application (`AormsWorks` → `AORMS-Works.exe`), `Office.Shared` (project file, saves, leases), `Office.Ai`, `AormsWorks.Takeoff`, the native operations engine (`src/`, `CMakeLists.txt` → `bbs_engine.dll`), `Aorms.Ui` (shared controls) and the tests | AGPL-3.0-or-later or commercial; `Aorms.Ui` MIT ([AORMS-UI licence](https://github.com/HolagundiWorks/AORMS-UI/blob/master/LICENSE)) |
| [installer](installer) | Inno Setup script and build, MSIX and signing scripts | AGPL-3.0-or-later or commercial |
| [docs](docs) | AORMS-Works documents | |

## Build (Windows x64)

Prerequisites: Rust (stable, via rustup), .NET 8 SDK, Visual Studio 2022 Build Tools with the C++ workload, CMake and Ninja; Inno Setup 6 for the installer.

1. Drafting engine, from `engine`: `cargo build --release -p aorms-cad-host` (gives `engine\target\release\aorms_cad_host.dll`).
2. Operations engine, from `app` in a Developer PowerShell: `cmake -S . -B build -G Ninja -DCMAKE_BUILD_TYPE=Release`, `cmake --build build`,
   then `build\bbs_tests.exe`.
3. Clone AORMS-UI beside AORMS-Works so the app can reference the shared WinUI project. For another checkout location, set the AormsUiProject MSBuild property to the full path of Aorms.Ui.csproj. The Windows CI job checks out AORMS-UI at its configured revision. Then, from `app`: `dotnet build AormsWorks\AormsWorks.csproj -c Release -p:Platform=x64 -p:WindowsPackageType=None`. `aorms_cad_host.dll` from step 1
   and `bbs_engine.dll` from step 2 are copied beside `AORMS-Works.exe`.
4. Installer: `powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1` builds steps 1 to 3 and writes
   `artifacts\installer\AORMS-Works-Setup-<version>.exe`.

## Test

- Engine (any OS): from `engine`, `cargo test --workspace --exclude aorms-cad-host` (`aorms-cad-host` builds only on Windows).
- Operations engine: `build\bbs_tests` after step 2 (also builds on Linux with CMake).
- .NET, from `app`: `dotnet test Office.Shared.Tests`, `dotnet test AormsWorks.Logic.Tests` (needs the operations engine from step 2; on Linux
  copy `build/bbs_engine.so` to `build/bbs_engine.dll`), `dotnet test AormsWorks.Takeoff.Tests`. Some `Office.Shared.Tests` need Windows (named
  mutexes, Windows paths, PowerShell) and fail elsewhere.
- Manual checks in the running app: [app/tests/e2e/README.md](app/tests/e2e/README.md) and [docs/WINDOWS-CHECKLIST.md](docs/WINDOWS-CHECKLIST.md).

## Licence

AORMS-Works as a whole is **AGPL-3.0-or-later**, or Human Centric Works' commercial licence, the terms of the operations code it contains
([LICENSING.md](LICENSING.md), [LICENSE](LICENSE)). The engine and `Aorms.Ui` keep their permissive licences inside it. Notices: [NOTICE](NOTICE).
