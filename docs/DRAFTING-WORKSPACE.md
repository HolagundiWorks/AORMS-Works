# Drafting workspace on the open project

> **2026-11-30:** this work now lives in [`AORMS-Works/`](../AORMS-Works/README.md): the shell code named here as MynaOps' (`BBSApp`, `Office.Shared`)
> is in `AORMS-Works/app`, the engine crates in `AORMS-Works/engine`. MynaOps no longer has a Drafting tab (IMPLEMENTATION.md, decision O3).

Status: **design and first implementation (Phase 3, task 3.2); not run.** It needs Windows and `aad_host.dll`. What was built and what remains
are at the end.

## What

The Drafting tab of the MynaOps shell shows the drawing of the open project, not a scratch drawing. The CAD host (`aad_host.dll`) runs in the shell's
process, embedded as a child window, in managed mode on the session's project file (`aad_host_set_managed`, `aad_host_open_managed_start`). A
project without a project file, or no project, keeps the scratch drawing of milestone 1.

## Why

The plan's first user milestone draws and measures a wall in the same window that prices it. A second MynaCAD process on the same file is the
two-window arrangement AORMS-Works replaces.

## Lifecycle

| Event | What the drafting view does |
|---|---|
| The Drafting tab is shown and the session holds a project file | Takes the CAD lease of the project in this process (`ProjectLease.TryAcquire(path, AppCad)`), creates the host, `aad_host_set_managed(host, path, pid)`, `aad_host_open_managed_start`, polls `aad_host_open_poll` while showing `aad_host_open_progress`, then embeds and renders |
| A standalone MynaCAD already has the project (`.cad.lock` held by another process) | Does not open it; says "MynaCAD has this project open in its own window" and offers Retry. Two writers of the drawing are never allowed |
| A standalone MynaCAD is started on the project while the view holds it | MynaCAD finds `.cad.lock` held and does not open the project (its existing single-instance rule) |
| Navigation away and back | The host stays alive and hidden (`aad_host_canvas(host, 0)`), as in milestone 1: zoom, selection and the current command survive |
| The session changes project, goes offline, or the window closes | Unsaved drawing changes are part of the shell's unsaved-changes question; then the host is destroyed and the lease released |
| Graphics or open failure | The task 1.5 failed state: the reason, Retry, the rest of the window usable |

## Saving

Save is the shell's (R2). The shell's Save writes the drawing first, through the host's own save (`aad_host_save_start(host, null)`, polled; the
engine's `write_project`, a MynaCAD-owned transaction with its rolling backup), and then the MynaOps record (`ProjectSave.Commit`). They stay two
transactions ([WRITE-OWNERSHIP.md](WRITE-OWNERSHIP.md)). If the drawing cannot be saved, the record is not saved either and the message names the
drawing. The drawing's own Save, Save As, Open, New and Close are refused by managed mode or become the shell's.

The project counts as unsaved while either the MynaOps record or the drawing has unsaved changes (`documents[].dirty` in the host's chrome text,
`aad_host_text` slot 1).

**Save as** while the drawing has unsaved changes is refused with "Save the drawing first (Ctrl+S), then Save as": the drawing cannot be written
under another name in managed mode, and saving it into the original without being asked would change a file the user is moving away from. After a
Save as the view reopens on the new file.

## "MynaCAD is running" in the shell

Until now the CAD lease meant a separate MynaCAD process. With the drafting view holding it in the shell's process, every check of the shell that
asks whether MynaCAD has the project (closing, going offline, Compact, Restore, Adopt, Save as, Open MynaCAD) asks whether **another** process holds
it (`ProjectLease.IsHeldByOther`). Before the drafting view existed no shell process held the CAD lease, so these checks behave exactly as before.
"Open MynaCAD" while the drafting view holds the project shows the Drafting tab instead of starting a second program.

## Acceptance (Windows)

1. Open a project, show Drafting: the project's drawing opens; draw a wall; switch to Estimate and back: the wall, zoom and selection are there.
2. Ctrl+S from Drafting and from Estimate: the drawing and the record are saved; reopening shows both.
3. Start MynaCAD on the same project from Explorer while Drafting holds it: MynaCAD does not open it. Close AORMS-Works, then MynaCAD opens it.
4. With MynaCAD already open on the project, show Drafting: the message and Retry; close MynaCAD, Retry opens the drawing.
5. Close the window with an unsaved drawing: asked; Cancel keeps both.

## Out of scope here

Keyboard routing beyond Escape (task 3.3), undo labels (3.4), the take-off revision notice (4.4), the tool palettes and panels of the CAD shell (they
belong to MynaCAD's WinUI shell, `apps/aad-winui`; the engine's chrome text is what a port of them reads).

## What was built (2026-11-29)

| Piece | File |
|---|---|
| The host's lifetime, binding, open, configuration poll, unsaved state, save, cancel, close; the CAD lease | `BBSApp/Services/ProjectDrafting.cs` |
| The view: project drawing or scratch, rebinding when the session's project changes, the failed state with Retry, Escape to cancel the CAD command, a command box (Enter sends the line; prompt and history from the chrome text) | `BBSApp/Views/DraftingPreview.cs` |
| Save writes the drawing first; Save as refused with an unsaved drawing; leaving a project and closing the window ask about the record **and** the drawing (closing did not ask about unsaved work at all before); Open MynaCAD shows the Drafting tab when the drawing is open here | `BBSApp/MainWindow.Project.cs` |
| Going offline refused with an unsaved drawing, the drawing closed first otherwise; Detach closes it | `BBSApp/Services/OpsProject.cs` |
| "MynaCAD has the project" means another process (`IsHeldByOther`) in all 18 checks | `Office.Shared` (5), `BBSApp` (13) |

Checked on Linux: `Office.Shared.Tests` (one new test: the in-process lease is not a running MynaCAD), `BBSApp.Logic.Tests` (it compiles
`ProjectDrafting.cs`), and the partial C# compile of `BBSApp` without XAML (no errors in these files). **Not run:** everything with the host. To
confirm on Windows besides the acceptance list: that `aad_host_save_poll` completes while the Drafting page is not shown (no frames are pumped
then), and that keys pressed while the native canvas has focus reach the page's Escape handler (WORKSPACE-INVENTORY.md, Keyboard).
