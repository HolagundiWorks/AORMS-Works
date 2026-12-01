# Workspace inventory

> **2026-11-30:** this work now lives in [`AORMS-Works/`](../AORMS-Works/README.md): the shell code named here as MynaOps' (`BBSApp`, `Office.Shared`)
> is in `AORMS-Works/app`, the engine crates in `AORMS-Works/engine`. MynaOps no longer has a Drafting tab (IMPLEMENTATION.md, decision O3).

Status: **Phase 3 task 3.1, inventory only.** Read from source at AORMS-Works 71a663f on 2026-11-29. No code was changed for this page. It lists what
the single AORMS-Works window must carry, so that no workspace is marked complete while a page, command, shortcut or integration is missing. Owner
decisions are marked **Decision**. Every shortcut below was read from its registration (`.key(...)` in the engine, the key handlers in
`apps/aad-winui/MainWindow.xaml.cs` and `MynaOPS/BBSDesktop/BBSApp/MainWindow.xaml.cs`).

Counts come from the source: MynaOps pages from the navigation switch and ribbon model in `MynaOPS/BBSDesktop/BBSApp/MainWindow.xaml.cs`;
MynaCAD commands from the `CommandSpec::new` registrations under `MynaCAD/crates/engine/src` and their `.menu(...)` and `.key(...)` calls.

## MynaOps pages

The shell's ribbon has eight tabs; the Settings pages are reached from the menu (Project settings…). "Phase" is the order the implementation plan gives: first Project, Drafting and Take-off; then RCC steel, civil
BOQ, estimates and outputs; then scheduling, contracts, running bills, purchase orders, stores and the back office.

| Ribbon tab | Pages (navigation tag) | Page class | Phase |
|---|---|---|---|
| Project | Home (`home`), Dashboard (`dashboard`), Levels (`levels`), Take-off (MynaCAD) (`takeoff`), Project database (`projectdb`) | `ProjectHomePage`, `DashboardPage`, `LevelsPage`, `TakeoffPage`, `ProjectDatabasePage` | First |
| Drafting | Drafting preview (`draft_preview`) | `DraftingPreview` (scratch drawing) | First |
| RCC steel | Columns, Beams, Pedestals, Lintels, Slabs, Footings, Retaining walls, Stairs (8) | `ElementPage` with `ElementSpecs.*` | Second |
| Civil BOQ | Masonry walls, Plastering, PCC bed, Earthwork, Size stone, Shuttering, Flooring, Painting, Waterproofing, DPC, Coping, Screed, VDF, Skirting, Parapet, Plinth protection, Doors, Windows (18) | `ElementPage` with `ElementSpecs.*` | Second |
| Schedule | Activities, Network, Gantt | `SchedulePage` (three tabs) | Third |
| Contracts | Contracts, Rate schedule, Terms | `ContractsPage` (three tabs) | Third |
| Stores | Purchase orders, Goods receipt, Inventory, Masters | `StoresPage` (four tabs) | Third |
| Outputs | Quantities, Purchase orders, Estimate, Item links, Data model, Rate book, Report, Layout | `QuantitiesPage`, `PurchaseOrderPage`, `EstimatePage`, `LinkRulesPage`, `DataModelPage`, `RateBookPage`, `ReportPage`, `LayoutPage` | Second |
| (menu) Settings | Project, Engineering, Cost percent (`settings_*`) | `SettingsPage` (three tabs) | Second |

The navigation switch takes 57 tags, four of them aliases (`schedule`, `contracts`, `stores`, `settings`); an unknown tag opens Home.

**Pages that exist but cannot be reached.** `AccountsPage` (running bills, cash, ledger), `CorrespondencePage` and `OrgPage` are in `Views/`, but
nothing in the shell creates them. This is deliberate: MynaOps' CHANGELOG records that the Office, Accounts and HR & resources tabs were removed
because MynaHub handles them, and MynaHub imports MynaOps' CSV export for running bills and approvals (MynaOPS `docs/SUITE.md`). The plan's
third-phase "running bills and back office" item is therefore MynaHub's, not a AORMS-Works workspace (IMPLEMENTATION.md, R1).

**Windows of their own.** `NewProjectWindow` (the create-project wizard) and `AdoptWindow` open as separate modal windows. In one main window they
can stay modal windows owned by it; they do not hold project state while closed.

**File menu.** New project, Open project, Save, Save as, Open MynaCAD, Take-off (MynaCAD), Exit. In AORMS-Works "Open MynaCAD" becomes "show the
Drafting workspace", and the separate MynaCAD launch is only for the standalone product.

## MynaCAD commands

585 commands are registered. They reach the user through the menus, the command line (ids and aliases), the tool palettes and the panels, and
reach automation through scripts, the control channel and MCP (all the same commands). In the single window every one of them must stay reachable
from the Drafting workspace: the command line and the tool palettes are the full surface, the menus the visible one.

| Menu | Commands with that menu |
|---|---|
| Architecture | 200 |
| Format | 66 |
| Tools | 50 |
| Draw | 47 |
| Modify | 36 |
| File | 35 |
| Dimension | 19 |
| Edit | 17 |
| View | 16 |
| Insert | 10 |
| (no `.menu(...)` registration: command line, palettes, panels and automation only) | 89 |

The menu tree the shells show is `MynaCAD/xtask/data/menu-catalog.txt` (11 top-level menus, `cargo xtask parity` checks it against the commands).
Largest command families by id prefix: `takeoff.*` 25, `level.*` 16, `plumbing.*`/`plumb.*` 22, `project.*` 12, `space.*` 11, `history.*` 9,
`floor.*` 9, `sheetset.*` 8, `room.*` 8, `revision.*` 7, `layer.*` 7, `electrical.*`/`elec.*` 13, `hvac.*` 6, `rcc.*` 6.

**File commands overlap the shell.** MynaCAD's File menu (35 commands: new drawing, open, save, save as, plot, sheet sets, import, export, recovery,
backups) is drawing-level; in AORMS-Works the project-level New, Open, Save, Save as and Close are the shell's (plan, "Shell and module
responsibilities"). Each of the 35 has an outcome below (R2). A command
that writes the `.acly` must go through the session's save path ([WRITE-OWNERSHIP.md](WRITE-OWNERSHIP.md)).

**The 35 File commands in AORMS-Works (R2).** Shell: the shell's command replaces it while AORMS-Works has a project open. Drafting: stays a drawing
command in the Drafting workspace (its menu or command line).

| Outcome | Commands (id) |
|---|---|
| Shell | New Drawing (`new`, Ctrl+N), Open (`open`, Ctrl+O), Close (`close`, Ctrl+W), Close All (`closeall`), Save (`qsave`, Ctrl+S), Save As (`saveas`, Ctrl+Shift+S), New Project (`project.setup`), Open Project (`project.open`), Project Wizard (`project.wizard`), Restore from Backup (`backup.restore`: a whole-file replace, the shell's per WRITE-OWNERSHIP.md), Project > Sync Status (`project.sync`: the shell's Sync now) |
| Drafting | Import (`import`), Drawing Utilities > Recover (`recover`, a damaged drawing comes in through import, never edited in place), Drawing Utilities > Audit (`audit`), Export (`export`), Export for Exchange (`exchange.export`), Export to PDF (`exportpdf`), Print (`plot`, Ctrl+P), Plot Styles (`stylesmanager`), History > Save Milestone, Name This Version, List, Preview, Compare, Restore, Delete Milestone, Prune Automatic Points, Mirror to Office (`history.*`, the drawing's own history table), Revisions > Issue, Edit, Void, Register, Code Style, Clouds from Changes, Draw Revision Table (`revision.*`) |
| Removed | none |

Because Save is the shell's, the shell's Save must also have the drawing written: the drafting view's unsaved drawing goes into the `.acly`
through the engine's own save (`write_project`, a MynaCAD-owned transaction) as part of the same Save, before or after the MynaOps record
(WRITE-OWNERSHIP.md keeps them two transactions). This is part of task 3.2.

**Panels and docked parts of the CAD window** (`MynaCAD/docs/workspaces.md`, `apps/aad-winui`): drawing canvas, command line (`CommandChrome`,
`CommandList`), side rail and tool column (`SideRail`, `ToolColumnPanel`), Properties, Layers and Blocks panels, view tabs (`ViewTabs`), level bars
(`LevelBars`), the status bar with the drafting toggles, and the take-off phase controls (`TakeoffPhases`). The plan's list for the Drafting
workspace ("canvas, command line, layer list, properties, blocks, take-off tools and sheet controls") maps onto these.

**Separate windows the CAD shell opens** (28): About, Calc, DimStyle, Drafting settings, Hatch, History, IndexColor, Launch, LayerManager, LayerMap
and its wizard, Linetype, MLeaderStyle, Notes, OsnapSettings, Parameters, PlotStyle, PointStyle, Pomodoro, ProjectWizard, QuickSelect, Quick,
Revisions, RoomSettings, SmartBlock, StorySettings, TextStyle, Tools, Units. Style and settings dialogs can stay owned modal windows. `LaunchWindow`
and `ProjectWizardWindow` duplicate the shell's front door (open and new project) and are standalone-only in AORMS-Works. **Decision:** whether
`Tools`, `Notes`, `Calc` and `Pomodoro` stay floating windows or become panels of the workspace.

## Keyboard

The plan: keys go to the focused control; Escape in the canvas cancels the CAD command; Delete in an estimate cell follows the grid; Ctrl+S saves
the project from either workspace.

| Key | MynaCAD today | MynaOps today | In AORMS-Works |
|---|---|---|---|
| Ctrl+S | Save the drawing (`.key("Cmd+S")`) | None at 71a663f; **added after this inventory**: the window key handler saves the project (Ctrl+Shift+S: Save as) | Shell save of the project from every workspace; the CAD binding must not run while the shell owns saving |
| Ctrl+Shift+S | Save drawing as | Added with Ctrl+S | Shell Save as |
| Ctrl+N, Ctrl+O, Ctrl+W | New, open, close (`close`) drawing | None | Shell New project, Open project, Close project |
| Ctrl+P | Print… (`plot`) | None | Drafting: plot (only when the canvas has focus) |
| Ctrl+Z, Ctrl+Shift+Z | Undo, redo in the drawing | Grid editing only | The focused workspace's undo, labelled drawing or estimate (task 3.4) |
| Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+Shift+C (copy with base point), Ctrl+Shift+V (paste as block), Ctrl+A (select all) | Drawing clipboard | Text and grid clipboard | Focused control |
| Delete | Erase selection | Grid cell | Focused control |
| Escape | Cancel command (`aad_host_cancel`) | Clears the quick calculator (window key handler) | Focused control; the canvas cancels its command |
| Ctrl+PageUp/PageDown, Ctrl+Shift+PageUp/PageDown | Previous/next level (`level.prev`/`next`), previous/next sheet set (`sheetset.*`) | None | Drafting only |
| F1 | Command list (shell) | None | Drafting: command list while the canvas has focus; **Decision:** F1 elsewhere |
| F2, F6; F3, F8, F10, F11, F12 | Shell: command history (F2), show and focus the command line (F6). Engine: object snap (F3), ortho (F8), polar tracking (F10), object snap tracking (F11), dynamic input (F12) | None | Drafting only, while the canvas or its command line has focus |
| Ctrl+0 to Ctrl+7 | None | Switch ribbon tab: Project, RCC steel, Civil BOQ, Schedule, Contracts, Stores, Outputs; **Ctrl+0 Drafting** (added by R4; the Drafting tab had no key) | Keep |

The native canvas is a Win32 child window of the main window that **never takes keyboard focus**: its window procedure answers
`WM_MOUSEACTIVATE` with `MA_NOACTIVATE` and never calls `SetFocus` (`MynaCAD/crates/aad-host/src/window.rs`). A click on the drawing leaves the
keyboard focus on the WinUI element that had it, so every key reaches WinUI's handlers, and the CAD shell passes drawing keys to the host itself
(its command box, `aad_host_key_nudge`, `aad_host_cancel`). In the AORMS-Works shell the window key handler therefore sees Ctrl+S, Ctrl+Shift+S
and Ctrl+0 to Ctrl+7 whatever was clicked, and handles Escape on the Drafting page by cancelling the CAD command (task 3.3). Read from the code;
confirm on Windows. Typing into the drawing goes through the Drafting page's command box (added with task 3.3): its line is sent with `aad_host_cmdline`
on Enter, and the host's prompt and last history lines (chrome text `prompt`, `history`) show above it. The CAD shell's Dynamic Input and its
function-key toggles are not ported; their commands (`osnap`, `ortho`, `polar`, `otrack`, `dynmode`) work from the command box.

## Integrations to keep

| Surface | Where | In AORMS-Works |
|---|---|---|
| MCP server for CAD (`aad-cli mcp`, 14 documented tools: command line, script, execute, list commands, inspect, query, render, files, audit) | `MynaCAD/docs/mcp.md`, [EXTERNAL-AGENTS.md](EXTERNAL-AGENTS.md) | Unchanged for headless use. The embedded viewport has no control listener today (EXTERNAL-AGENTS.md), so an agent cannot reach the drawing open in the AORMS-Works window |
| Control channel (`--control PORT`, JSON lines on 127.0.0.1) | `MynaCAD/docs/control-protocol.md` | Standalone MynaCAD only today; **Decision:** whether the Drafting workspace offers it (`aad_host_listen` exists in the host ABI) |
| MynaOps → MynaCAD launch (`--project`, `--managed`, `--ops-pid`, `--import`, `--control`) and the activation pipe `MynaCAD.<path hash>` | `Office.Shared/MynaCadLauncher.cs`, `apps/aad-winui/LaunchArgs.cs` | Replaced inside AORMS-Works by the Drafting workspace on the session's project ([DRAFTING-WORKSPACE.md](DRAFTING-WORKSPACE.md)); Open MynaCAD shows the Drafting tab when the drawing is open there; kept for the standalone products |
| Leases `.ops.lock`, `.cad.lock` | `Office.Shared/ProjectLease.cs` | The Drafting view holds `.cad.lock` in the shell's process, so a standalone MynaCAD sees the project as held; the shell's own checks ask about other processes (`IsHeldByOther`) |
| File associations | `MynaOPS/BBSDesktop/installer/O-CoreOp.iss` (`.acly` opens MynaOps, per user), `MynaCAD/packaging/windows/aad.wxs` (MynaCAD offered under Open with for `.dxf` and `.dwg`, machine-wide) | The AORMS-Works installer takes `.acly`; a `.dxf` or `.dwg` opened with AORMS-Works imports into a project, never edits in place (MynaCAD rule) |

## Decisions

Taken by recommendation on 2026-11-29 and listed with reasons in [IMPLEMENTATION.md](IMPLEMENTATION.md), "Decisions taken by recommendation":
R1 (the unreachable pages stay retired: MynaHub's), R2 (the File commands, table below), R3 (tool windows stay windows), R4 (Ctrl+0 for Drafting),
R5 (no control channel for the drawing in the window yet), R6 (no sample members in projects made from a file).
