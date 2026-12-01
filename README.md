# AORMS-Works

This repository (`HolagundiWorks/AORMS-Works`, named `MynaWorks` until 1 December 2026) holds **AORMS-Works**, the Windows application of the
**AORMS Suite** for drafting, take-off and estimating, and the products it grew from. Suite plan: `HolagundiWorks/AORMS-Hub`, `docs/README.md`.

> **Names.** AORMS Suite products: AORMS-Hub (web; repository `AORMS-Hub`), **AORMS-Works** (this repository), AORMS-Mobile (Android;
> `AORMS-Mobile`), AORMS-UI (design system; `AORMS-UI`, formerly MynaUI, which holds every design token), AORMS-AI (intelligence layer;
> `AORMS-AI`), AORMS-Form (3D; `AORMS-Form`). AORMS-Works was called
> **ACLAYS** from 30 November to 1 December 2026; documents written then have been updated to the current name. MynaCAD and MynaOps are
> archived as products and stay here as the engine and reference source of AORMS-Works.

| Folder | Product | Licence |
|---|---|---|
| [AORMS-Works](AORMS-Works/README.md) | **AORMS-Works**: one Windows application for drafting, quantity take-off, estimating and billing on one project file (`.acly`). Independent: it builds from its own folder, with its own copy of the drafting engine, and installs as its own program | AGPL-3.0-or-later or commercial; its engine MIT OR Apache-2.0, `O.Ui` MIT |
| [MynaCAD](MynaCAD/README.md) | MynaCAD: the Rust drafting engine and its own Windows CAD application | MIT OR Apache-2.0 |
| [MynaOPS](MynaOPS/README.md) | MynaOps: quantities, estimates and billing; opens the drawing in MynaCAD | AGPL-3.0-or-later or commercial |
| [MynaUI](MynaUI/README.md) | Shared WinUI components used by MynaCAD and MynaOps (a copy; AORMS-UI's repository is the source) | MIT |
| [prototype](prototype) | Source and build script for the viewport hosting experiment | |

The three programs open the same project files (`.acly`, [AORMS-Works/docs/ACLY-PROJECT-FILE.md](AORMS-Works/docs/ACLY-PROJECT-FILE.md)) and take the
same leases, so two of them never write one file at once. Nothing else is shared at build or run time: AORMS-Works does not reference the MynaCAD,
MynaOPS or MynaUI folders, and they do not reference it (`tools/check-layout.sh`). Changes to the drafting engine move between MynaCAD and
AORMS-Works on purpose ([AORMS-Works/docs/ENGINE-COPY.md](AORMS-Works/docs/ENGINE-COPY.md)).

MynaCAD uses external API-backed agents through MCP (AORMS-Works does not include the MCP server). See the [external agent guide](docs/EXTERNAL-AGENTS.md). Roadmap and plan:
[ROADMAP.md](ROADMAP.md), [docs/IMPLEMENTATION.md](docs/IMPLEMENTATION.md), and the [implementation plan](docs/MynaWorks%20Implementation%20Plan.docx).

Build each product from its own folder with the commands in its README. Licences: [LICENSING.md](LICENSING.md).

The imported Git histories of MynaCAD, MynaOps and MynaUI are reachable from main. Their original workflows are kept under their folders and
do not run here. The repository's workflow, `.github/workflows/aorms-works-ci.yml`, checks the source layout, builds and tests AORMS-Works from a
checkout of `AORMS-Works/` alone (Linux and Windows x64), and runs MynaOps' logic and import tests.
