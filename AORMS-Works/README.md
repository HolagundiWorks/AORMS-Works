# AORMS-Works

**AORMS-Works**, part of the AORMS Suite. One Windows x64 application for drafting, quantity take-off, estimating and
billing on one project file (`.acly`, [docs/ACLY-PROJECT-FILE.md](docs/ACLY-PROJECT-FILE.md)).

AORMS-Works is its own product. It builds from this folder alone and does not need MynaCAD or MynaOps to be installed, built or checked out:

- its drawing is the **Drafting page** of its own window (Ctrl+0), drawn by its own copy of the drafting engine (`aad_host.dll`). Show drawing,
  importing a DWG/DXF and taking the take-off all happen there; AORMS-Works never starts another program;
- it installs as `AORMS-Works.exe` in `%LocalAppData%\Programs\AORMS-Works` with its own installer identity, settings folder (`%LocalAppData%\AORMS-Works`)
  and single-instance and AI host names, so it sits beside MynaCAD and MynaOps without replacing them.

It shares one thing with them on purpose: the **project file format**. MynaCAD and MynaOps open the same `.acly` files, and all three
take the same leases (`.ops.lock`, `.cad.lock`), so two programs never write one file at once. A MynaCAD or MynaOps that already has a project
open is respected (AORMS-Works says so and waits); AORMS-Works does not ask it to close.

## Layout

| Folder | Contents | Licence |
|---|---|---|
| [engine](engine) | The drafting engine: the 17 crates `aad_host.dll` needs (geometry, document, DXF/DWG, rendering, project file, take-off, the C ABI host), with their assets. A copy of MynaCAD's crates; see [docs/ENGINE-COPY.md](docs/ENGINE-COPY.md) | MIT OR Apache-2.0 ([LICENSE-MIT](engine/LICENSE-MIT), [LICENSE-APACHE](engine/LICENSE-APACHE)) |
| [app](app) | The WinUI 3 application (`BBSApp` → `AORMS-Works.exe`), `Office.Shared` (project file, saves, leases), `Office.Ai`, `AQC.CadImport`, the native operations engine (`src/`, `CMakeLists.txt` → `bbs_engine.dll`), `O.Ui` (shared controls) and the tests | AGPL-3.0-or-later or commercial; `O.Ui` MIT ([app/O.Ui/LICENSE](app/O.Ui/LICENSE)) |
| [installer](installer) | Inno Setup script and build, MSIX and signing scripts | AGPL-3.0-or-later or commercial |
| [docs](docs) | AORMS-Works documents | |

The internal project and namespace names (`BBSApp`, `Office.Shared`, `aad-*`) are kept from the code AORMS-Works started from; they are not user-visible.

## Build (Windows x64)

Prerequisites: Rust (stable, via rustup), .NET 8 SDK, Visual Studio 2022 Build Tools with the C++ workload, CMake and Ninja; Inno Setup 6 for the installer.

1. Drafting engine, from `engine`: `cargo build --release -p aad-host` (gives `engine\target\release\aad_host.dll`).
2. Operations engine, from `app` in a Developer PowerShell: `cmake -S . -B build -G Ninja -DCMAKE_BUILD_TYPE=Release`, `cmake --build build`,
   then `build\bbs_tests.exe`.
3. The app, from `app`: `dotnet build BBSApp\BBSApp.csproj -c Release -p:Platform=x64 -p:WindowsPackageType=None`. `aad_host.dll` from step 1
   and `bbs_engine.dll` from step 2 are copied beside `AORMS-Works.exe`.
4. Installer: `powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1` builds steps 1 to 3 and writes
   `artifacts\installer\AORMS-Works-Setup-<version>.exe`.

## Test

- Engine (any OS): from `engine`, `cargo test --workspace --exclude aad-host` (`aad-host` builds only on Windows).
- Operations engine: `build\bbs_tests` after step 2 (also builds on Linux with CMake).
- .NET, from `app`: `dotnet test Office.Shared.Tests`, `dotnet test BBSApp.Logic.Tests` (needs the operations engine from step 2; on Linux
  copy `build/bbs_engine.so` to `build/bbs_engine.dll`), `dotnet test AQC.CadImport.Tests`. Some `Office.Shared.Tests` need Windows (named
  mutexes, Windows paths, PowerShell) and fail elsewhere.
- Manual checks in the running app: [app/tests/e2e/README.md](app/tests/e2e/README.md) and MynaWorks `docs/WINDOWS-CHECKLIST.md`.

## Licence

AORMS-Works as a whole is **AGPL-3.0-or-later**, or Human Centric Works' commercial licence, the terms of the operations code it contains
([LICENSING.md](LICENSING.md), [LICENSE](LICENSE)). The engine and `O.Ui` keep their permissive licences inside it. Notices: [NOTICE](NOTICE).
