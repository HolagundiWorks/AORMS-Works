# MynaWorks

This repository holds **ACLAYS** (Architecture & Construction Lifecycle Automation Systems) and the products it grew from.

| Folder | Product | Licence |
|---|---|---|
| [ACLAYS](ACLAYS/README.md) | **ACLAYS**: one Windows application for drafting, quantity take-off, estimating and billing on one project file (`.acly`). Independent: it builds from its own folder, with its own copy of the drafting engine, and installs as its own program | AGPL-3.0-or-later or commercial; its engine MIT OR Apache-2.0, `O.Ui` MIT |
| [MynaCAD](MynaCAD/README.md) | MynaCAD: the Rust drafting engine and its own Windows CAD application | MIT OR Apache-2.0 |
| [MynaOPS](MynaOPS/README.md) | MynaOps: quantities, estimates and billing; opens the drawing in MynaCAD | AGPL-3.0-or-later or commercial |
| [MynaUI](MynaUI/README.md) | Shared WinUI components used by MynaCAD and MynaOps | MIT |
| [prototype](prototype) | Source and build script for the viewport hosting experiment | |

The three programs open the same project files (`.acly`, [ACLAYS/docs/ACLY-PROJECT-FILE.md](ACLAYS/docs/ACLY-PROJECT-FILE.md)) and take the
same leases, so two of them never write one file at once. Nothing else is shared at build or run time: ACLAYS does not reference the MynaCAD,
MynaOPS or MynaUI folders, and they do not reference it (`tools/check-layout.sh`). Changes to the drafting engine move between MynaCAD and
ACLAYS on purpose ([ACLAYS/docs/ENGINE-COPY.md](ACLAYS/docs/ENGINE-COPY.md)).

MynaCAD uses external API-backed agents through MCP (ACLAYS does not include the MCP server). See the [external agent guide](docs/EXTERNAL-AGENTS.md). Roadmap and plan:
[ROADMAP.md](ROADMAP.md), [docs/IMPLEMENTATION.md](docs/IMPLEMENTATION.md), and the [implementation plan](docs/MynaWorks%20Implementation%20Plan.docx).

Build each product from its own folder with the commands in its README. Licences: [LICENSING.md](LICENSING.md).

The imported Git histories of MynaCAD, MynaOps and MynaUI are reachable from main. Their original workflows are kept under their folders and
do not run here. The repository's workflow, `.github/workflows/aclays-ci.yml`, checks the source layout, builds and tests ACLAYS from a
checkout of `ACLAYS/` alone (Linux and Windows x64), and runs MynaOps' logic and import tests.
