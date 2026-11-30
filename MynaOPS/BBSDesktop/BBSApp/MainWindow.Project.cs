// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Runtime.InteropServices;
using BBSApp.Services;
using BBSApp.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Office.Shared;

namespace BBSApp;

/// <summary>
/// The Ops-first front door (docs/ops-first-workflow.md section 1.1): MynaOps opens or creates the project, holds it (lease and session), adopts an
/// existing file that has no configuration, and starts MynaCAD from it. Closing MynaOps while MynaCAD has the project asks first.
/// </summary>
public sealed partial class MainWindow
{
    bool _closeConfirmed;

    /// <summary>Called once from the constructor: the close question.</summary>
    void WireProjectLifetime()
    {
        AppWindow.Closing += (sender, e) =>
        {
            if (_closeConfirmed) return;
            if (OpsProject.Session is { } s && ProjectLease.IsHeldByOther(s.Path, ProjectLease.AppCad))
            {
                e.Cancel = true;
                _ = AskCloseAsync(s.Path);
                return;
            }
            // Unsaved project record or drawing: ask before the window goes (ACLAYS docs/DRAFTING-WORKSPACE.md, acceptance 5).
            if (HasUnsavedWork())
            {
                e.Cancel = true;
                _ = AskSaveBeforeCloseAsync();
            }
        };
        Closed += (_, _) => { ProjectDrafting.Current.Close(); OpsProject.Detach(); };
    }

    /// <summary>True when the project record or the drafting view's drawing has edits that are not saved.</summary>
    static bool HasUnsavedWork() =>
        (ProjectStore.Current.IsDirty && !string.IsNullOrEmpty(ProjectStore.Current.FilePath)) || ProjectDrafting.Current.IsDirty;

    /// <summary>Save / Don't save / Cancel before closing. Cancel keeps both the record and the drawing as they are.</summary>
    async Task AskSaveBeforeCloseAsync()
    {
        switch (await AskSaveChangesAsync())
        {
            case ContentDialogResult.Primary:
                if (!await SaveProjectAsync(quiet: true)) return;
                break;
            case ContentDialogResult.Secondary:
                break;
            default:
                return;
        }
        _closeConfirmed = true;
        Close();
    }

    /// <summary>"Save changes to the project?" naming what is unsaved. Primary: Save, Secondary: Don't save, None: Cancel (also when it cannot be shown).</summary>
    async Task<ContentDialogResult> AskSaveChangesAsync()
    {
        var parts = new List<string>();
        if (ProjectStore.Current.IsDirty) parts.Add("the project's quantities and estimate");
        if (ProjectDrafting.Current.IsDirty) parts.Add("the drawing");
        var dlg = new ContentDialog
        {
            Title = $"Save changes to {ProjectStore.Current.Name}?",
            Content = new TextBlock { Text = "Unsaved: " + string.Join(" and ", parts) + ".", TextWrapping = TextWrapping.Wrap, MaxWidth = 420 },
            PrimaryButtonText = "Save", SecondaryButtonText = "Don't save", CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary, XamlRoot = Content.XamlRoot,
        };
        try { return await dlg.ShowAsync(); }
        catch (Exception ex) when (ex is InvalidOperationException or COMException) { return ContentDialogResult.None; }
    }

    /// <summary>MynaOps is being closed while MynaCAD has the project: Close both, or Keep MynaCAD open (it keeps working on the file).</summary>
    async Task AskCloseAsync(string path)
    {
        var dlg = new ContentDialog
        {
            Title = "MynaCAD has this project open",
            Content = new TextBlock
            {
                Text = "Close both asks MynaCAD to save and close first (it asks about unsaved work). Keep MynaCAD open leaves it running on the project without MynaOps.",
                TextWrapping = TextWrapping.Wrap, MaxWidth = 420,
            },
            PrimaryButtonText = "Close both",
            SecondaryButtonText = "Keep MynaCAD open",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = Content.XamlRoot,
        };
        ContentDialogResult r;
        try { r = await dlg.ShowAsync(); }
        catch (Exception ex) when (ex is InvalidOperationException or COMException) { return; }
        if (r == ContentDialogResult.Primary)
        {
            AppNotify.Info("MynaCAD", "Asking MynaCAD to save and close…");
            if (!await OpsProject.CloseCadAsync(path, TimeSpan.FromSeconds(120)))
            {
                AppNotify.Warning("MynaCAD", "MynaCAD did not close (it may be waiting for an answer). MynaOps stays open.");
                return;
            }
        }
        else if (r != ContentDialogResult.Secondary) return;
        _closeConfirmed = true;
        Close();
    }

    // ---- open and new

    async void NewProject_Click(object sender, RoutedEventArgs e) => await NewProjectAsync();

    async void OpenCad_Click(object sender, RoutedEventArgs e) => await OpenCadFromMenuAsync();

    async Task OpenCadFromMenuAsync()
    {
        if (OpsProject.Session is not { } s) { AppNotify.Warning("MynaCAD", "Open or create a project first: MynaCAD is opened from a project."); return; }
        if (!s.Online) { AppNotify.Warning("MynaCAD", "The project database is offline. Take it online on the Home page first."); return; }
        if (ProjectDrafting.Current.BoundTo(s.Path))
        {
            // The drawing is open here (the CAD lease is this window's): a second MynaCAD could not open it. Show it instead.
            if (_tabs.Any(t => t.Id == "drafting")) SelectTab("drafting");
            return;
        }
        if (!await SaveProjectAsync(quiet: true)) return;
        var r = await OpsProject.Launcher.OpenAsync(s.Path);
        if (r.Outcome is CadLaunch.Started or CadLaunch.Activated) AppNotify.Success("MynaCAD", r.Message);
        else AppNotify.Error("MynaCAD", r.Message);
    }

    /// <summary>File &gt; Open project: pick a project file.</summary>
    internal async Task OpenProjectDialogAsync()
    {
        var picker = new Windows.Storage.Pickers.FileOpenPicker { ViewMode = Windows.Storage.Pickers.PickerViewMode.List, SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary };
        picker.FileTypeFilter.Add(OdpFile.Extension);
        picker.FileTypeFilter.Add(OdpFile.LegacyExtension);      // a project from before ACLAYS: imported as a .acly copy
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSingleFileAsync();
        if (file is not null) await OpenProjectFileAsync(file.Path);
    }

    /// <summary>File &gt; New project: the create-project wizard, then the new project is the open one.</summary>
    internal async Task NewProjectAsync(string? suggestedName = null, string? importDrawing = null)
    {
        if (!await LeaveCurrentProjectAsync()) return;
        var wizard = new NewProjectWindow(OpsProject.Path is { } p ? Path.GetDirectoryName(p) : null, suggestedName);
        await wizard.ShowModalAsync(this);
        if (wizard.CreatedPath is not { } path) return;
        await OpenCreatedAsync(path);
        // New project from a drawing: MynaCAD opens the new project and imports the drawing into it (never beside the source)
        if (importDrawing is not null && OpsProject.Session is { } s && string.Equals(s.Path, path, StringComparison.OrdinalIgnoreCase))
            await OpenCadWithImportAsync(s, importDrawing);
    }

    /// <summary>
    /// A drawing handed over by MynaCAD (<c>--import-pick</c>, docs/ops-first-workflow.md 16.5): import it into the open project, make a new project
    /// from it, or cancel. MynaOps never reads the drawing; MynaCAD converts it inside the project file.
    /// </summary>
    internal async Task ImportPickAsync(string drawing)
    {
        var canImport = OpsProject.Session is { Online: true };
        var dlg = new ContentDialog
        {
            Title = $"Import {Path.GetFileName(drawing)}",
            Content = new TextBlock
            {
                Text = canImport
                    ? $"Import the drawing into {ProjectStore.Current.Name}, or make a new project from it. The drawing is stored inside the project file; nothing is written beside {Path.GetFileName(drawing)}."
                    : "Make a new project from this drawing. It is stored inside the project file; nothing is written beside the drawing.",
                TextWrapping = TextWrapping.Wrap, MaxWidth = 440,
            },
            PrimaryButtonText = canImport ? "Import into project" : "",
            SecondaryButtonText = "New project",
            CloseButtonText = "Cancel",
            DefaultButton = canImport ? ContentDialogButton.Primary : ContentDialogButton.Secondary,
            XamlRoot = Content.XamlRoot,
        };
        ContentDialogResult r;
        try { r = await dlg.ShowAsync(); } catch (Exception ex) when (ex is InvalidOperationException or COMException) { return; }
        if (r == ContentDialogResult.Primary && OpsProject.Session is { } s)
        {
            if (!await SaveProjectAsync(quiet: true)) return;
            await OpenCadWithImportAsync(s, drawing);
        }
        else if (r == ContentDialogResult.Secondary)
            await NewProjectAsync(Path.GetFileNameWithoutExtension(drawing), drawing);
    }

    async Task OpenCadWithImportAsync(ProjectSession s, string drawing)
    {
        if (!s.Online) { AppNotify.Warning("MynaCAD", "The project database is offline. Take it online on the Home page first."); return; }
        var r = await OpsProject.Launcher.OpenAsync(s.Path, drawing);
        if (r.Outcome is CadLaunch.Started or CadLaunch.Activated) AppNotify.Success("MynaCAD", r.Message);
        else AppNotify.Error("MynaCAD", r.Message);
    }

    /// <summary>A request from the command line or from a second MynaOps start (<see cref="OpsInstance"/>).</summary>
    internal void HandleStartupRequest(StartupRequest request)
    {
        switch (request.Kind)
        {
            case StartupKind.OpenProject: OpenProjectFile(request.Path); break;
            case StartupKind.ImportPick: _ = ImportPickAsync(request.Path); break;
        }
    }

    /// <summary>The project the wizard just made: take its lease, fill the quantities side from its configuration, save the project document, show Home.</summary>
    async Task OpenCreatedAsync(string path)
    {
        var opened = OpsProject.TryOpen(path);
        if (opened.Session is null) { AppNotify.Error("New project", "The new project is held elsewhere: " + opened.Refusal); return; }
        try
        {
            var cfg = await Task.Run(() => ProjectConfig.Probe(path).Read.Config);
            HideWelcome();
            OpsProject.SeedStoreFromConfig(ProjectStore.Current, cfg);
            ProjectStore.Current.FilePath = path;
            ProjectStore.Current.Info.OspPath = path;
            if (!ProjectFiles.Save(path, ProjectStore.Current.ToJson(), out var err, out var written)) throw new IOException(err ?? "The project could not be saved.");
            ProjectStore.Current.DocBase = written;
            ProjectStore.Current.IsDirty = false;
        }
        catch (Exception ex) when (ex is IOException or ConfigException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            opened.Session.Dispose();
            AppNotify.Error("New project", ex.Message);
            return;
        }
        OpsProject.Commit(opened.Session);
        AfterProjectOpened(path, "Project created");
    }

    /// <summary>
    /// Make a project file the open project. A <c>.acly</c> is taken under MynaOps' lease first; one without a configuration goes through the Adopt
    /// page; a file that cannot be held or read leaves the project that was open as it was.
    /// </summary>
    internal void OpenProjectFile(string path, string? launcherDisplayName = null) => _ = OpenProjectFileAsync(path, launcherDisplayName);

    /// <summary>
    /// Import an <c>.osp</c> (ACLAYS docs/ACLY-PROJECT-FILE.md, "Import of an .osp") after asking: a checked <c>.acly</c> copy beside it, the <c>.osp</c>
    /// left as it is. Returns the <c>.acly</c> to open, or null (cancelled or failed; the reason is shown). An <c>.acly</c> already there is offered instead.
    /// </summary>
    async Task<string?> ImportLegacyProjectAsync(string osp)
    {
        var target = LegacyProjectImport.TargetFor(osp);
        var exists = File.Exists(target);
        var dlg = new ContentDialog
        {
            Title = exists ? $"{Path.GetFileName(target)} is already there" : $"Import {Path.GetFileName(osp)}",
            Content = new TextBlock
            {
                Text = exists
                    ? $"{Path.GetFileName(osp)} is a project file from before ACLAYS. {Path.GetFileName(target)} beside it was imported from it earlier (or is another project of that name). Open {Path.GetFileName(target)}? Nothing is written."
                    : $"{Path.GetFileName(osp)} is a project file from before ACLAYS. ACLAYS projects are .acly files: a copy, {Path.GetFileName(target)}, is written beside it and opened. The .osp is left as it is; its backups and annotated drawings stay in their folders beside it.",
                TextWrapping = TextWrapping.Wrap, MaxWidth = 460,
            },
            PrimaryButtonText = exists ? "Open " + Path.GetFileName(target) : "Import and open",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = Content.XamlRoot,
        };
        ContentDialogResult r;
        try { r = await dlg.ShowAsync(); } catch (Exception ex) when (ex is InvalidOperationException or COMException) { return null; }
        if (r != ContentDialogResult.Primary) return null;
        if (exists) return target;
        try
        {
            var written = await Task.Run(() => LegacyProjectImport.Import(osp));
            AppNotify.Success("Imported", $"{Path.GetFileName(osp)} → {Path.GetFileName(written)}");
            return written;
        }
        catch (LegacyImportException ex)
        {
            AppNotify.Error("Import failed", ex.Message);
            return null;
        }
    }

    internal async Task OpenProjectFileAsync(string path, string? launcherDisplayName = null)
    {
        path = Path.GetFullPath(path);
        // A project file from before ACLAYS (.osp) is never opened as a project: it is imported as a .acly copy, which then opens.
        if (OdpFile.LooksLikeLegacyPath(path))
        {
            if (await ImportLegacyProjectAsync(path) is { } acly) await OpenProjectFileAsync(acly, launcherDisplayName);
            return;
        }
        if (!ProjectFiles.IsOdp(path))
        {
            // a project file from before (.bbsproj, .json): no lease, no MynaCAD
            if (!await LeaveCurrentProjectAsync()) return;
            HideWelcome();
            OpsProject.Detach();
            if (!ProjectFiles.OpenInto(ProjectStore.Current, path, out var legacyErr)) { AppNotify.Error("Open failed", legacyErr ?? "Could not open project."); return; }
            AfterProjectOpened(path, "Project opened");
            return;
        }
        if (!File.Exists(path)) { AppNotify.Error("Open failed", $"{Path.GetFileName(path)} was not found."); OpsProject.Recent.Remove(path); return; }

        var sameProject = OpsProject.Session is { } cur && string.Equals(cur.Path, path, StringComparison.OrdinalIgnoreCase);
        if (!sameProject && !await LeaveCurrentProjectAsync()) return;

        // 1. the lease
        var opened = OpsProject.TryOpen(path);
        if (opened.Refusal == SessionRefusal.LiveElsewhere && opened.Holder is { } h)
        {
            var age = (DateTime.UtcNow - h.HeartbeatUtc).TotalSeconds;
            var take = await OpsUi.ConfirmAsync(Content.XamlRoot, "This project looks open in MynaOps elsewhere",
                $"MynaOps on {h.Machine} ({h.User}) used this project {age:0} seconds ago. Opening it here as well can make the two overwrite each other. Take it over only when you know the other MynaOps is closed.",
                "Take over", "Cancel");
            if (!take) return;
            opened = OpsProject.TryOpen(path, takeOver: true);
        }
        if (opened.Session is null)
        {
            var who = opened.Lease is { } l ? $" (process {l.Pid})" : "";
            AppNotify.Error("Project is open elsewhere", $"{Path.GetFileName(path)} is open in another MynaOps window{who}. Close it there first.");
            return;
        }
        var session = opened.Session;
        bool created = !sameProject;          // a session this call made: dispose it when the open fails

        try
        {
            // 2. adoption
            ConfigLoaded loaded;
            try { loaded = await Task.Run(() => ProjectConfig.Probe(path)); }
            catch (ConfigException ex) { throw new InvalidDataException("The project configuration cannot be read: " + ex.Message); }
            if (!loaded.Configured)
            {
                if (ProjectLease.IsHeldByOther(path, ProjectLease.AppCad))
                    throw new InvalidOperationException("MynaCAD has this project open. Close it in MynaCAD first; then MynaOps can adopt the project's settings.");
                var proposal = await Task.Run(() => ProjectAdoption.Propose(path));
                var adopt = new AdoptWindow(path, proposal);
                await adopt.ShowModalAsync(this);
                while (adopt.ReadFromCad)
                {
                    // MynaCAD described the drawing (D8): show the window again with its proposal.
                    proposal = await Task.Run(() => ProjectAdoption.Propose(path));
                    adopt = new AdoptWindow(path, proposal);
                    await adopt.ShowModalAsync(this);
                }
                if (!adopt.Adopted) { if (created) session.Dispose(); return; }
            }

            // 3. read the project
            HideWelcome();
            var hadDoc = await Task.Run(() => { using var odp = OdpFile.Open(path); return odp.ProjectDoc() is not null; });
            if (!ProjectFiles.OpenInto(ProjectStore.Current, path, out var err)) throw new IOException(err ?? "Could not open project.");
            if (!hadDoc)
            {
                // a project file MynaCAD made (no MynaOps project in it yet): the project starts from the configuration
                var cfg = ProjectConfig.Probe(path).Read.Config;
                var read = ProjectStore.Current.DocBase;                                  // "no record" as read: seeding resets the store
                OpsProject.SeedStoreFromConfig(ProjectStore.Current, cfg);
                ProjectStore.Current.DocBase = read;
                ProjectStore.Current.FilePath = path;
                ProjectStore.Current.Info.OspPath = path;
                ProjectStore.Current.IsDirty = true;
            }
            if (hadDoc) OpsProject.ReadLevelsBack(ProjectStore.Current, path);           // a configuration written elsewhere since the quantities side was saved
            if (!string.IsNullOrWhiteSpace(launcherDisplayName) && (string.IsNullOrWhiteSpace(ProjectStore.Current.Info.Name) || ProjectStore.Current.Name == "Untitled Project"))
                ProjectStore.Current.Name = launcherDisplayName.Trim();
        }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            if (created) session.Dispose();
            if (OpsProject.Session is null) ShowWelcome();
            AppNotify.Error("Open failed", ex.Message);
            return;
        }
        OpsProject.Commit(session);
        AfterProjectOpened(path, "Project opened");
    }

    void AfterProjectOpened(string path, string toastTitle)
    {
        RefreshWindowTitle();
        UpdatePersonaBadge();
        SelectNavTag("home");
        AppNotify.Success(toastTitle, $"{ProjectStore.Current.Name}  ·  {Path.GetFileName(path)}");
    }

    /// <summary>
    /// Before another project replaces the open one: unsaved changes are asked about, and a MynaCAD that has the open project is asked to close or left
    /// open (it then works on without MynaOps). False when the user cancels.
    /// </summary>
    async Task<bool> LeaveCurrentProjectAsync()
    {
        if (OpsProject.Session is not { } s) return true;
        if ((ProjectStore.Current.IsDirty && ProjectFiles.IsOdp(ProjectStore.Current.FilePath)) || ProjectDrafting.Current.IsDirty)
        {
            var r = await AskSaveChangesAsync();
            if (r == ContentDialogResult.None) return false;
            if (r == ContentDialogResult.Primary && !await SaveProjectAsync(quiet: true)) return false;
        }
        // The drawing of the project being left goes with it (saved above, or given up); the Drafting view opens the next project's.
        ProjectDrafting.Current.Close();
        if (ProjectLease.IsHeldByOther(s.Path, ProjectLease.AppCad))
        {
            var dlg = new ContentDialog
            {
                Title = "MynaCAD has the open project",
                Content = new TextBlock { Text = $"MynaCAD is working on {Path.GetFileName(s.Path)}. Close it first, or leave it open (it keeps working on that project without MynaOps).", TextWrapping = TextWrapping.Wrap, MaxWidth = 420 },
                PrimaryButtonText = "Close MynaCAD", SecondaryButtonText = "Leave it open", CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary, XamlRoot = Content.XamlRoot,
            };
            ContentDialogResult r;
            try { r = await dlg.ShowAsync(); } catch (Exception ex) when (ex is InvalidOperationException or COMException) { return false; }
            if (r == ContentDialogResult.None) return false;
            if (r == ContentDialogResult.Primary && !await OpsProject.CloseCadAsync(s.Path, TimeSpan.FromSeconds(120)))
            {
                AppNotify.Warning("MynaCAD", "MynaCAD did not close (it may be waiting for an answer).");
                return false;
            }
        }
        return true;
    }

    // ---- save

    /// <summary>
    /// Save (docs/PROJECT-FILE.md, "Save"): one save at a time (<see cref="ProjectSaveCoordinator"/>). An existing project file gets the project
    /// document and the Settings and Levels values in one revision, or nothing. A project that has no file yet is saved to a new project file, which is
    /// then held and adopted. Returns false when the edits were not saved (cancelled or failed; the failure says which part).
    /// </summary>
    internal async Task<bool> SaveProjectAsync(bool quiet = false)
    {
        var store = ProjectStore.Current;
        return Report(store, await store.Saves.SaveAsync(t => SaveOnceAsync(store, t)), quiet);
    }

    /// <summary>
    /// File &gt; Save as (docs/PROJECT-FILE.md, "File &gt; Save as"): the whole project to a new file with the same project ID, checked before it takes
    /// the name; then this window holds the new file. Never answered by a Save that happens to be running. Returns false when not saved.
    /// </summary>
    internal async Task<bool> SaveProjectAsAsync()
    {
        var store = ProjectStore.Current;
        return Report(store, await store.Saves.SaveAsync(t => SaveAsOnceAsync(store, t), coalesce: false), quiet: false);
    }

    /// <summary>What a save ended with, told to the user. True when the edits are in the file.</summary>
    bool Report(ProjectStore store, SaveOutcome outcome, bool quiet)
    {
        if (!outcome.Saved)
        {
            if (outcome.FailedPart != SavePart.Cancelled) AppNotify.Error("Save failed", outcome.Message);
            return false;
        }
        if (outcome.FailedPart == SavePart.Adoption && !outcome.Coalesced) AppNotify.Error("Configuration not written", outcome.Message);
        else if (outcome.Config is { Changed.Count: > 0 } w && !quiet && !outcome.Coalesced)
            AppNotify.Info("Configuration", $"Project configuration revision {w.Rev} written; MynaCAD applies it.");
        RefreshWindowTitle();
        if (!quiet && store.FilePath is { } saved) AppNotify.Success("Saved", Path.GetFileName(saved));
        return true;
    }

    /// <summary>The save body: runs only while no other save of the project runs. <see cref="SaveTicket.Capture"/> is called where the store is read.</summary>
    /// <param name="chosenPath">The file Save as already picked for a project that has no project file yet (its first save).</param>
    async Task<SaveOutcome> SaveOnceAsync(ProjectStore store, SaveTicket ticket, string? chosenPath = null)
    {
        var firstSave = false;
        var previousPath = store.FilePath;           // where the annotated drawings are kept until the project gets its file
        if (chosenPath is not null || string.IsNullOrEmpty(store.FilePath) || !ProjectFiles.IsOdp(store.FilePath))
        {
            var chosen = chosenPath ?? await ChooseNewProjectFileAsync();
            if (string.IsNullOrEmpty(chosen)) return SaveOutcome.Cancelled;
            store.FilePath = chosen;
            store.Info.OspPath = chosen;
            firstSave = true;
        }
        var path = store.FilePath!;
        if (firstSave || !File.Exists(path))
        {
            // A file that does not exist yet: the document first. A file MynaOps just made is then configured from this project's own details
            // (adoption, with its backup); a file that went missing is recreated with the document only, as before.
            // The annotated drawings move beside the new file: copied and verified first, the old copies removed only after the save.
            AnnotatedMove? move = null;
            if (firstSave)
            {
                try { move = AnnotatedStore.MoveTo(store, previousPath, path); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    return SaveOutcome.Failed(SavePart.File, "Nothing was saved: the annotated drawings could not be copied beside the project file (" + ex.Message + ").");
                }
            }
            ticket.Capture();
            if (firstSave)
            {
                // A new project file, never written into a file already at that name: that one is kept as a backup and replaced.
                var json = store.ToJson().ToJsonString();
                ProjectFirstSaved made;
                try { made = await Task.Run(() => ProjectFirstSave.Write(path, Path.GetFileNameWithoutExtension(path), json)); }
                catch (ProjectSaveException ex)
                {
                    if (move is not null) AnnotatedStore.Undo(store, move);
                    return SaveOutcome.Failed(ex);
                }
                Services.Odp.ServedProject.NoteOwnRevision(path, made.Revision);
                store.DocBase = made.Base;
                if (made.ReplacedBackup is { } b) AppNotify.Info("Save", $"The file that was replaced is kept as {Path.GetFileName(b)}.");
            }
            else if (ProjectFiles.Save(path, store.ToJson(), out var err, out var written)) store.DocBase = written;
            else return SaveOutcome.Failed(SavePart.File, "Nothing was saved: " + (err ?? "the project file could not be written."));
            if (move is not null)
            {
                var left = AnnotatedFolder.Commit(move);
                if (move.Skipped.Count > 0)
                    AppNotify.Warning("Annotated drawings", $"{move.Skipped.Count} annotated drawing(s) were not moved beside the project: " + string.Join("; ", move.Skipped.Select(k => k.Reason).Distinct()) + ".");
                if (left.Count > 0)
                    AppNotify.Warning("Annotated drawings", $"{left.Count} earlier copy(ies) could not be removed from {AnnotatedStore.FolderOf(previousPath)}.");
            }
            if (!firstSave) return SaveOutcome.Ok();
            try
            {
                var opened = OpsProject.TryOpen(path);
                if (opened.Session is not null)
                {
                    await Task.Run(() => ProjectAdoption.Adopt(path, ProjectAdoption.Propose(path).Config));
                    OpsProject.Commit(opened.Session);
                }
            }
            catch (Exception ex) when (ex is ConfigException or InvalidOperationException or IOException or Microsoft.Data.Sqlite.SqliteException or InvalidDataException)
            {
                return new SaveOutcome(true, SavePart.Adoption, "The project was saved but its configuration was not written: " + ex.Message);
            }
            return SaveOutcome.Ok();
        }
        // The drawing open in the Drafting view is saved first, by the engine's own save (ACLAYS docs/DRAFTING-WORKSPACE.md, "Saving"). If it
        // fails, the record is not saved either.
        if (ProjectDrafting.Current.BoundTo(path) && await ProjectDrafting.Current.SaveAsync() is { } drawingProblem)
            return SaveOutcome.Failed(SavePart.File, "Nothing was saved: " + drawingProblem);
        // An existing file: the document and the configuration in one transaction, or nothing. Synchronous on the UI thread, so nothing edits the
        // store between reading its values and the commit.
        ticket.Capture();
        try
        {
            var saved = OpsProject.SaveProject(store, path);
            return SaveOutcome.Ok(saved.Revision, saved.Config);
        }
        catch (ProjectSaveException ex) when (ex.Part == SavePart.Conflict)
        {
            // Another program changed the record since this window read it: nothing was written. The user decides.
            switch (await AskConflictAsync(ex.Message, offerSaveAs: true))
            {
                case ConflictChoice.Overwrite:
                    ticket.Capture();
                    try
                    {
                        var saved = OpsProject.SaveProject(store, path, overwrite: true);
                        return SaveOutcome.Ok(saved.Revision, saved.Config);
                    }
                    catch (ProjectSaveException again) { return SaveOutcome.Failed(again); }
                case ConflictChoice.SaveAsNew:
                    return await SaveAsOnceAsync(store, ticket, overwrite: true);
                default:
                    return SaveOutcome.Cancelled;
            }
        }
        catch (ProjectSaveException ex) { return SaveOutcome.Failed(ex); }
    }

    enum ConflictChoice { Cancel, Overwrite, SaveAsNew }

    /// <summary>A save found a project record another program wrote: overwrite it, save this one as a new file, or cancel (nothing changes).</summary>
    async Task<ConflictChoice> AskConflictAsync(string message, bool offerSaveAs)
    {
        var dlg = new ContentDialog
        {
            Title = "The project was changed elsewhere",
            Content = new TextBlock
            {
                Text = message + (offerSaveAs
                    ? " Overwrite replaces their changes with yours. Save as a new file keeps their changes in this file and writes yours to another."
                    : " Save mine anyway writes yours to the new file; this file keeps their changes."),
                TextWrapping = TextWrapping.Wrap, MaxWidth = 460,
            },
            PrimaryButtonText = offerSaveAs ? "Overwrite" : "Save mine anyway",
            SecondaryButtonText = offerSaveAs ? "Save as a new file…" : "",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = Content.XamlRoot,
        };
        ContentDialogResult r;
        try { r = await dlg.ShowAsync(); }
        catch (Exception e) when (e is InvalidOperationException or COMException) { return ConflictChoice.Cancel; }
        return r switch
        {
            ContentDialogResult.Primary => ConflictChoice.Overwrite,
            ContentDialogResult.Secondary => ConflictChoice.SaveAsNew,
            _ => ConflictChoice.Cancel,
        };
    }

    /// <summary>The Save as body (inside the coordinator): pick the file, copy and check it, then switch this window to it.</summary>
    /// <param name="overwrite">True when the user already chose to save their record as a new file over a competing change.</param>
    async Task<SaveOutcome> SaveAsOnceAsync(ProjectStore store, SaveTicket ticket, bool overwrite = false)
    {
        var chosen = await ChooseNewProjectFileAsync();
        if (string.IsNullOrEmpty(chosen)) return SaveOutcome.Cancelled;
        var source = store.FilePath;
        // No project file to copy yet (new, older format, or gone): Save as is that project's first save, to the chosen file.
        if (string.IsNullOrEmpty(source) || !ProjectFiles.IsOdp(source) || !File.Exists(source)) return await SaveOnceAsync(store, ticket, chosen);
        if (ProjectDatabase.SamePath(source, chosen)) return await SaveOnceAsync(store, ticket);
        if (ProjectDrafting.Current.BoundTo(source) && ProjectDrafting.Current.IsDirty)
            return SaveOutcome.Failed(SavePart.File, "Nothing was saved: the drawing has unsaved changes. Save the project first (Ctrl+S), then use Save as.");

        // The annotated drawings go to the new file's folder first (their paths are in the project record written into the copy).
        AnnotatedMove? move;
        try { move = AnnotatedStore.MoveTo(store, source, chosen); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return SaveOutcome.Failed(SavePart.File, "Nothing was saved: the annotated drawings could not be copied beside the new file (" + ex.Message + ").");
        }
        var oldOsp = store.Info.OspPath;
        store.Info.OspPath = chosen;
        ticket.Capture();
        var json = store.ToJson().ToJsonString();
        var details = OpsProject.StoreDetailsOf(store);
        var levels = OpsProject.StoreLevels(store);
        var expected = store.DocBase;
        ProjectSavedAs? done = null;
        ProjectSaveException? failure = null;
        try { done = await Task.Run(() => ProjectSaveAs.Run(source, chosen, json, details, levels, expected: expected, overwrite: overwrite)); }
        catch (ProjectSaveException ex) { failure = ex; }
        if (failure is { Part: SavePart.Conflict })
        {
            // Another program changed the original's record: the original keeps it either way; the user decides whether the new file gets this one.
            if (await AskConflictAsync(failure.Message, offerSaveAs: false) == ConflictChoice.Overwrite)
            {
                failure = null;
                try { done = await Task.Run(() => ProjectSaveAs.Run(source, chosen, json, details, levels, expected: expected, overwrite: true)); }
                catch (ProjectSaveException again) { failure = again; }
            }
            else
            {
                store.Info.OspPath = oldOsp;
                if (move is not null) AnnotatedStore.Undo(store, move);
                return SaveOutcome.Cancelled;
            }
        }
        if (failure is not null || done is null)
        {
            store.Info.OspPath = oldOsp;
            if (move is not null) AnnotatedStore.Undo(store, move);
            return failure is not null ? SaveOutcome.Failed(failure) : SaveOutcome.Failed(SavePart.File, "Nothing was saved.");
        }

        // The new file is complete and checked: hold it, then let go of the original.
        var opened = OpsProject.TryOpen(done.Path);
        if (opened.Session is null)
        {
            // Someone took the new file in the moment since: it stays saved, this window stays on the original. The copied drawings belong to the new file.
            store.Info.OspPath = oldOsp;
            if (move is not null)
                foreach (var a in store.Info.AnnotatedDrawings)
                    if (move.Copied.FirstOrDefault(c => c.Key == a.DrawingId) is { } c) a.File = c.From;
            return SaveOutcome.Failed(SavePart.File, $"{Path.GetFileName(done.Path)} was saved, but it is now open elsewhere; this window stays on {Path.GetFileName(source)}.");
        }
        OpsProject.Commit(opened.Session);
        store.FilePath = done.Path;
        store.DocBase = done.Saved.Base;
        OpsProject.RememberCids(store, done.Saved.Levels);
        Services.Odp.ServedProject.NoteOwnRevision(done.Path, done.Saved.Revision);
        if (move is not null)
        {
            var left = AnnotatedFolder.Commit(move);
            if (move.Skipped.Count > 0)
                AppNotify.Warning("Annotated drawings", $"{move.Skipped.Count} annotated drawing(s) were not moved to the new file's folder: " + string.Join("; ", move.Skipped.Select(k => k.Reason).Distinct()) + ".");
            if (left.Count > 0)
                AppNotify.Warning("Annotated drawings", $"{left.Count} earlier copy(ies) could not be removed from {AnnotatedStore.FolderOf(source)}.");
        }
        if (done.ReplacedBackup is { } b) AppNotify.Info("Save as", $"The file that was replaced is kept as {Path.GetFileName(b)}.");
        return SaveOutcome.Ok(done.Saved.Revision, done.Saved.Config);
    }
}
