# Workspace inventory

Status: **Phase 3 task 3.1, inventory only.** Read from source at MynaWorks 71a663f on 2026-11-29. No code was changed for this page. It lists what
the single MynaWorks window must carry, so that no workspace is marked complete while a page, command, shortcut or integration is missing. Owner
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

**Pages that exist but cannot be reached.** `AccountsPage` (it holds the running bills), `CorrespondencePage` and `OrgPage` are in `Views/`, but
nothing in the shell creates them: no navigation tag, ribbon command or other reference at this revision. The plan's third phase names running
bills and the back office, so they need a place before that phase is complete. **Decision:** give them ribbon commands (a Billing or Office tab),
or confirm they are retired.

**Windows of their own.** `NewProjectWindow` (the create-project wizard) and `AdoptWindow` open as separate modal windows. In one main window they
can stay modal windows owned by it; they do not hold project state while closed.

**File menu.** New project, Open project, Save, Save as, Open MynaCAD, Take-off (MynaCAD), Exit. In MynaWorks "Open MynaCAD" becomes "show the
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
backups) is drawing-level; in MynaWorks the project-level New, Open, Save, Save as and Close are the shell's (plan, "Shell and module
responsibilities"). Each of the 35 needs one of three outcomes recorded before Drafting is complete: **shell** (the shell's command replaces it),
**drafting** (stays a drawing command in the workspace: plot, export, import into the project, history), or **removed** in MynaWorks. A command
that writes the `.osp` must go through the session's save path ([WRITE-OWNERSHIP.md](WRITE-OWNERSHIP.md)).

**Panels and docked parts of the CAD window** (`MynaCAD/docs/workspaces.md`, `apps/aad-winui`): drawing canvas, command line (`CommandChrome`,
`CommandList`), side rail and tool column (`SideRail`, `ToolColumnPanel`), Properties, Layers and Blocks panels, view tabs (`ViewTabs`), level bars
(`LevelBars`), the status bar with the drafting toggles, and the take-off phase controls (`TakeoffPhases`). The plan's list for the Drafting
workspace ("canvas, command line, layer list, properties, blocks, take-off tools and sheet controls") maps onto these.

**Separate windows the CAD shell opens** (28): About, Calc, DimStyle, Drafting settings, Hatch, History, IndexColor, Launch, LayerManager, LayerMap
and its wizard, Linetype, MLeaderStyle, Notes, OsnapSettings, Parameters, PlotStyle, PointStyle, Pomodoro, ProjectWizard, QuickSelect, Quick,
Revisions, RoomSettings, SmartBlock, StorySettings, TextStyle, Tools, Units. Style and settings dialogs can stay owned modal windows. `LaunchWindow`
and `ProjectWizardWindow` duplicate the shell's front door (open and new project) and are standalone-only in MynaWorks. **Decision:** whether
`Tools`, `Notes`, `Calc` and `Pomodoro` stay floating windows or become panels of the workspace.

## Keyboard

The plan: keys go to the focused control; Escape in the canvas cancels the CAD command; Delete in an estimate cell follows the grid; Ctrl+S saves
the project from either workspace.

| Key | MynaCAD today | MynaOps today | In MynaWorks |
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
| Ctrl+1 to Ctrl+7 | None | Switch ribbon tab: Project, RCC steel, Civil BOQ, Schedule, Contracts, Stores, Outputs | Keep; **the Drafting tab has no key** (it was added after the mapping). **Decision:** a key for Drafting (Ctrl+0 or renumbering) |

The native canvas is a Win32 child window of the main window. The CAD shell handles its function keys and drafting keys in the WinUI window's key
handler (`apps/aad-winui/MainWindow.xaml.cs`) and passes them to the host (`aad_host_key_nudge`, `aad_host_cancel`, …); how keys pressed while
the child window itself has focus reach that handler is not established here. Task 3.3 must confirm it on Windows, then make the shell's keys
(Ctrl+S, Ctrl+Shift+S, Ctrl+N, Ctrl+O, Ctrl+W, Ctrl+1 to Ctrl+7) run the shell's command and never the drawing's own binding.

## Integrations to keep

| Surface | Where | In MynaWorks |
|---|---|---|
| MCP server for CAD (`aad-cli mcp`, 14 documented tools: command line, script, execute, list commands, inspect, query, render, files, audit) | `MynaCAD/docs/mcp.md`, [EXTERNAL-AGENTS.md](EXTERNAL-AGENTS.md) | Unchanged for headless use. The embedded viewport has no control listener today (EXTERNAL-AGENTS.md), so an agent cannot reach the drawing open in the MynaWorks window |
| Control channel (`--control PORT`, JSON lines on 127.0.0.1) | `MynaCAD/docs/control-protocol.md` | Standalone MynaCAD only today; **Decision:** whether the Drafting workspace offers it (`aad_host_listen` exists in the host ABI) |
| MynaOps → MynaCAD launch (`--project`, `--managed`, `--ops-pid`, `--import`, `--control`) and the activation pipe `MynaCAD.<path hash>` | `Office.Shared/MynaCadLauncher.cs`, `apps/aad-winui/LaunchArgs.cs` | Replaced inside MynaWorks by the Drafting workspace on the session's project (task 3.2, `aad_host_set_managed` / `aad_host_open_managed_start`); kept for the standalone products |
| Leases `.ops.lock`, `.cad.lock` | `Office.Shared/ProjectLease.cs` | One process holds the project: the shell's lease covers the embedded drawing. A standalone MynaCAD opening the same file must still see it as held |
| File associations | `MynaOPS/BBSDesktop/installer/O-CoreOp.iss` (`.osp` opens MynaOps, per user), `MynaCAD/packaging/windows/aad.wxs` (MynaCAD offered under Open with for `.dxf` and `.dwg`, machine-wide) | The MynaWorks installer takes `.osp`; a `.dxf` or `.dwg` opened with MynaWorks imports into a project, never edits in place (MynaCAD rule) |

## Decisions collected

1. Running bills, correspondence and organisation pages: reachable from which ribbon tab, or retired.
2. The outcome of each of MynaCAD's 35 File commands: shell, drafting or removed.
3. Floating tool windows (Tools, Notes, Calc, Pomodoro): windows or panels.
4. A keyboard shortcut for the Drafting tab, and what F1 does outside Drafting.
5. Whether the Drafting workspace offers the control channel (and so MCP over `--connect`) to the drawing open in the window.
