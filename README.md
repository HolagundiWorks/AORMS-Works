# MynaWorks

MynaWorks uses external API-backed agents through MCP. See the [external agent guide](docs/EXTERNAL-AGENTS.md).

MynaWorks brings the drafting, quantity and estimating projects into one Windows development repository. The integrated application is in development. See the [implementation roadmap](ROADMAP.md) and [implementation plan](docs/MynaWorks%20Implementation%20Plan.docx).

| Folder | Contents |
|---|---|
| [MynaCAD](MynaCAD/README.md) | Rust drafting engine and Windows CAD shell |
| [MynaOPS](MynaOPS/README.md) | Operations shell, quantity engine, reporting and installers |
| [MynaUI](MynaUI/README.md) | Shared WinUI components used by both shells |
| [prototype](prototype) | Source and build script for the viewport hosting experiment |

Clone this repository once. Keep the three component directories side by side so their project references resolve. Run each component’s build commands from its directory. Its developer instructions, licenses and notices are included there. MynaWorks keeps the components' open source licences; the combined application is AGPL-3.0-or-later, as MynaOps is ([LICENSING.md](LICENSING.md)). Rebuild the viewport probe with PowerShell using ./prototype/build.ps1.

The imported Git histories are reachable from main. The original component workflows are retained under their component directories. GitHub Actions discovers workflows at the repository root, so these archived definitions do not run automatically here. The repository's own workflow, `.github/workflows/mynaworks-ci.yml`, checks the source layout (`tools/check-layout.sh`) and, on Windows x64, builds the CAD host, runs the three .NET test projects and builds the MynaOps shell with the host beside it.
