# AORMS-Works implementation roadmap

**Target:** one Windows x64 main window and one active .acly project, from drafting to an approved estimate. The first engineering checkpoint is a retained CAD viewport. The first user milestone is a priced wall that survives closing and reopening AORMS-Works.

| Order | Work and proposed owner | Working artifact | Evidence required to advance |
|---|---|---|---|
| 1 · In progress | Desktop engineer embeds the Rust host, first in the isolated harness and then in the MynaOps WinUI shell. Align the Windows App SDK versions and build both baseline applications with MynaUI. | Viewport probe, followed by a Drafting view beside an existing Ops page | Draw and resize, switch away and back, confirm geometry and zoom, then close and reopen without a second CAD window. Repeat at two display scales. |
| 2 · After baseline builds | Storage engineer traces every writer in both save paths, including autosave, take-off and attachments. Assign write ownership and serialize commits for the active project. | Project session with Open, Save, Save As, Close and recovery tests | Inject failure between module writes. Reopen the last good project and compare drawing, estimate and attachments. Canceling close retains both edits. |
| 3 · After viewport and session gates | Desktop engineer integrates Drafting, Project and Take-off. Map focus, command routing and undo for each workspace. | First usable single-window build | Switch from an active drawing to a form and back. Verify selection, zoom, incomplete fields and keyboard shortcuts. |
| 4 · After the three workspaces share a session | Estimating engineer wires committed measurement revisions into the existing review and import workflow. | Wall-to-estimate fixture, import preview and exported estimate | A 4 × 3 × 0.20 m wall gives 2.40 m³. At 5,000 per m³ the line is 12,000. Change length to 5 m, approve once and verify 15,000. Repeat import, save and reopen. Expect one priced line. |
| 5 · After the first user milestone | Module owners migrate structural schedules, civil quantities, outputs, billing and back-office pages. Inventory existing commands, automation and file associations. | Feature inventory with a baseline project and comparison result for each module | Compare existing reports, quantities and letterheads. Exercise representative legacy projects and drawing imports. |
| 6 · After regression coverage | Release owner validates component licensing, packaging, settings migration, backups and rollback. Start licensing review during milestone 1 before moving source between repositories. | Versioned AORMS-Works installer and upgrade evidence | Clean install and upgrade both pass the wall scenario. Reinstall after rollback with a restored backup and verify project contents. |

## Where AORMS-Works lives

Since 2026-11-30 AORMS-Works is its own application in [`AORMS-Works/`](AORMS-Works/README.md), built from that folder alone with its own copy of the
drafting engine; MynaCAD and MynaOps stay separate products and share only the `.acly` file format with it. The work of orders 1 to 4 was done
in the MynaOps shell and moved there (decision O3 in [IMPLEMENTATION.md](docs/IMPLEMENTATION.md)).

## Work breakdown

Tasks, where each one can be tested, and the Phase 2 writer inventory: [IMPLEMENTATION.md](docs/IMPLEMENTATION.md) and [WRITE-OWNERSHIP.md](docs/WRITE-OWNERSHIP.md).

## Agent integration

External clients own model selection and API credentials. MynaCAD exposes its existing MCP tools; AORMS-Works does not include them. Outbound agent calls and operations tools are future work. See [external agent configuration](docs/EXTERNAL-AGENTS.md).

## Current engineering baseline

The starting revisions are MynaCAD cc5899c, MynaOPS 6e51b98 and the shared MynaUI library e8587cb. Both WinUI shells reference the sibling MynaUI/O.Ui project. CAD references Windows App SDK 1.6.250205002 and Ops references 1.6.250108002. Select one version only after compiling and exercising both surfaces.

The native viewport contract is implemented in MynaCAD/crates/aad-host/src/ffi.rs. The existing CAD shell creates the host, embeds a child window, resizes it and pumps frames. The prototype exercises that boundary in isolation. The production target is WinUI. The prototype uses Windows Forms so it can be compiled locally with the Windows .NET Framework compiler before the WinUI and Rust build tools are available.

## Run the first artifact

From the prototype folder, run `./build.ps1`. Place a matching Windows x64 `aad_host.dll` from a trusted MynaCAD build beside the resulting executable and start `AormsWorks.ViewportProbe.exe`. The harness creates an in-memory drawing. Press **Draw test line**, switch to **Project**, return to **Drafting** and resize the window. Inspect the line before and after switching. Close and repeat. Record DLL revision, Windows build, display scale and any rendering errors.

A successful harness run qualifies the native boundary only. The next change belongs in the WinUI shell: host the viewport under its real window handle with DPI-aware placement, preserve the host across navigation and exercise it beside an actual operations page.

## Milestone 1 progress

### WinUI viewport checkpoint

The Drafting ribbon exposes a Drafting preview when a matching Windows x64 aad_host.dll is beside the operations executable. To stage the DLL, build BBSApp with the MSBuild property `-p:AormsWorksCadHost=<absolute DLL path>`. The preview uses a separate scratch drawing for the lifetime of the window. Switching to Home or Take-off should hide the native child and pause rendering. Returning should restore the same view. Close the shell to discard the scratch drawing. Test at 100% and 150% display scale, with the navigation pane open and closed. Project-file editing belongs to the storage milestone.

The standalone harness compiles as a 64-bit executable and its missing-library check passes. The operations WinUI shell now builds with the embedded preview on .NET SDK 8.0.428. All 110 CAD import tests passed. The eight managed calls (the seven above and `aad_host_last_error`, added for the graphics-failure Retry) have matching Rust exports. Live viewport rendering and navigation still require a matching Windows x64 aad_host.dll. The CAD baseline build remains pending. Shared saves (Phase 2), the wall-to-estimate case and stale take-off (Phase 4) are implemented and tested on Linux; the Drafting workspace on the project, keyboard and undo labels (Phase 3) are implemented and type-checked only. All of it waits on one Windows run: [WINDOWS-CHECKLIST.md](docs/WINDOWS-CHECKLIST.md). See [IMPLEMENTATION.md](docs/IMPLEMENTATION.md) for each task's state. Schedule estimates follow the viewport and storage experiments.
