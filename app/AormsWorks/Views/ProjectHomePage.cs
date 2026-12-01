// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Globalization;
using AormsWorks.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Office.Shared;

namespace AormsWorks.Views;

/// <summary>
/// Project &gt; Home (docs/ops-first-workflow.md 1.1, step 4): the front door. With no project open it offers Open project, New project and the recent
/// list. With one open it shows the project and its configuration, <b>Drawing</b> (state and <b>Show drawing</b>), <b>Database</b> (online or offline),
/// and the sync status. It reads the file's configuration with a read-only probe every two seconds
/// while the database is online, and writes nothing.
/// </summary>
public sealed class ProjectHomePage : Page
{
    readonly StackPanel _page = new() { Spacing = 12, Padding = new Thickness(4, 4, 4, 24), MaxWidth = 980, HorizontalAlignment = HorizontalAlignment.Left };
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly TextBlock _cadState = OpsUi.Text(""), _cadApplied = OpsUi.Text("", "CaptionSecondaryStyle"), _dbState = OpsUi.Text(""), _dbNote = OpsUi.Text("", "CaptionSecondaryStyle"),
        _syncState = OpsUi.Text(""), _busy = OpsUi.Text("", "CaptionSecondaryStyle");
    readonly StackPanel _facts = new();
    readonly StackPanel _config = new();
    Button? _openCad, _dbToggle, _cancelWait, _syncToggle, _syncNow;
    CancellationTokenSource? _wait;
    bool _building, _refreshing;
    string? _shownPath;

    public ProjectHomePage()
    {
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        Content = new ScrollViewer { Content = _page, HorizontalScrollMode = ScrollMode.Disabled };
        Loaded += async (_, _) =>
        {
            OpsProject.Changed += OnChanged;
            SyncStatusService.Changed += OnSync;
            SyncStatusService.RealtimeChanged += OnRealtime;
            _timer.Tick += async (_, _) => await RefreshAsync();
            _timer.Start();
            Build();
            await RefreshAsync();
        };
        Unloaded += (_, _) =>
        {
            _timer.Stop();
            OpsProject.Changed -= OnChanged;
            SyncStatusService.Changed -= OnSync;
            SyncStatusService.RealtimeChanged -= OnRealtime;
            _wait?.Cancel();
        };
    }

    void OnChanged() => DispatcherQueue.TryEnqueue(() => { if (_shownPath != OpsProject.Path) Build(); _ = RefreshAsync(); });

    void OnSync(SyncStatus s) => DispatcherQueue.TryEnqueue(() => _syncState.Text = s.Text.Length > 0 ? s.Text : "Synced");

    void OnRealtime(bool on) => DispatcherQueue.TryEnqueue(ShowSyncControls);

    void ShowSyncControls()
    {
        if (_syncToggle is not null)
        {
            _syncToggle.Content = SyncStatusService.RealtimeOn ? "Realtime sync: on" : "Realtime sync: off";
            AutomationProperties.SetName(_syncToggle, (string)_syncToggle.Content);
        }
    }

    async Task ToggleSyncAsync()
    {
        if (App.MainWindow is { } w) await w.SetRealtimeSyncAsync(!SyncStatusService.RealtimeOn);
    }

    async Task SyncNowAsync()
    {
        if (App.MainWindow is { } w) await w.SyncNowAsync();
    }

    // ---- layout

    void Build()
    {
        if (_building) return;
        _building = true;
        try
        {
            _shownPath = OpsProject.Path;
            _page.Children.Clear();
            if (OpsProject.Session is null) { BuildStart(); return; }

            var intro = OpsUi.Text("This project is open here. Its drawing is on the Drafting page; the project's details, levels and layer sets are changed here and the drawing follows them.", "CaptionSecondaryStyle");
            _page.Children.Add(intro);

            AutomationProperties.SetAutomationId(_facts, "Home.Project");
            _page.Children.Add(OpsUi.Card("Project", _facts, "Home.ProjectCard"));
            AutomationProperties.SetAutomationId(_config, "Home.Config");
            _page.Children.Add(OpsUi.Card("Configuration", _config, "Home.ConfigCard"));

            // Drawing
            var cad = new StackPanel { Spacing = 8 };
            AutomationProperties.SetAutomationId(_cadState, "Home.CadState");
            cad.Children.Add(_cadState);
            cad.Children.Add(_cadApplied);
            _openCad = OpsUi.Button("Show drawing", true, "Home.OpenCad", () => _ = OpenCadAsync());
            cad.Children.Add(_openCad);
            _page.Children.Add(OpsUi.Card("Drawing", cad, "Home.CadCard"));

            // Database
            var db = new StackPanel { Spacing = 8 };
            AutomationProperties.SetAutomationId(_dbState, "Home.DbState");
            db.Children.Add(_dbState);
            db.Children.Add(_dbNote);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            _dbToggle = OpsUi.Button("Take database offline", false, "Home.DbToggle", () => _ = ToggleDbAsync());
            _cancelWait = OpsUi.Button("Cancel", false, "Home.DbCancel", () => _wait?.Cancel());
            _cancelWait.Visibility = Visibility.Collapsed;
            row.Children.Add(_dbToggle);
            row.Children.Add(_cancelWait);
            db.Children.Add(row);
            AutomationProperties.SetAutomationId(_busy, "Home.DbBusy");
            AutomationProperties.SetLiveSetting(_busy, AutomationLiveSetting.Polite);
            db.Children.Add(_busy);
            _page.Children.Add(OpsUi.Card("Database", db, "Home.DbCard"));

            // Sync
            var sync = new StackPanel { Spacing = 8 };
            AutomationProperties.SetAutomationId(_syncState, "Home.SyncState");
            _syncState.Text = SyncStatusService.Current.Text.Length > 0 ? SyncStatusService.Current.Text : "Synced";
            sync.Children.Add(_syncState);
            var syncRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            _syncToggle = OpsUi.Button("Realtime sync: on", false, "Home.SyncToggle", () => _ = ToggleSyncAsync());
            _syncNow = OpsUi.Button("Sync now", false, "Home.SyncNow", () => _ = SyncNowAsync());
            syncRow.Children.Add(_syncToggle);
            syncRow.Children.Add(_syncNow);
            sync.Children.Add(syncRow);
            ShowSyncControls();
            _page.Children.Add(OpsUi.Card("Sync", sync, "Home.SyncCard"));
        }
        finally { _building = false; }
    }

    void BuildStart()
    {
        _page.Children.Add(OpsUi.Text("No project is open. Open a project file, or create a new project: its drawing, take-off and estimate are kept in one file.", "CaptionSecondaryStyle"));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        actions.Children.Add(OpsUi.Button("Open project…", true, "Home.Open", () => _ = App.MainWindow?.OpenProjectDialogAsync()));
        actions.Children.Add(OpsUi.Button("New project…", false, "Home.New", () => _ = App.MainWindow?.NewProjectAsync()));
        // Start from a client's DWG or DXF: a new project is made from it (or it goes into the open one), converted on the Drafting page.
        actions.Children.Add(OpsUi.Button("Import drawing…", false, "Home.ImportDrawing", () => _ = App.MainWindow?.ImportDrawingDialogAsync()));
        _page.Children.Add(actions);
        var recent = new StackPanel { Spacing = 4 };
        AutomationProperties.SetAutomationId(recent, "Home.Recent");
        var list = OpsProject.Recent.Read().Where(File.Exists).ToList();
        if (list.Count == 0) recent.Children.Add(OpsUi.Text("No recent projects yet."));
        foreach (var path in list)
        {
            var p = path;
            var b = OpsUi.Button(p, false, "Home.Recent." + Path.GetFileNameWithoutExtension(p), () => App.MainWindow?.OpenProjectFile(p));
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            recent.Children.Add(b);
        }
        _page.Children.Add(OpsUi.Card("Recent projects", recent, "Home.RecentCard"));
    }

    // ---- refresh

    async Task RefreshAsync()
    {
        if (_refreshing || OpsProject.Session is not { } s || _openCad is null) return;
        _refreshing = true;
        try
        {
            var path = s.Path;
            var online = s.Online;
            // the facts are read off the UI thread, with a read-only probe; while the database is offline the file is left alone
            var (info, loaded, cadHeld, err) = online
                ? await Task.Run(() =>
                {
                    try
                    {
                        var fi = new FileInfo(path);
                        return ((fi.Exists ? fi.Length : 0L, fi.Exists ? fi.LastWriteTime : default), (ConfigLoaded?)ProjectConfig.Probe(path), ProjectLease.IsHeldByOther(path, ProjectLease.AppCad), (string?)null);
                    }
                    catch (Exception ex) when (ex is ConfigException or IOException or UnauthorizedAccessException) { return ((0L, default(DateTime)), null, ProjectLease.IsHeldByOther(path, ProjectLease.AppCad), ex.Message); }
                })
                : ((0L, default(DateTime)), null, ProjectLease.IsHeldByOther(path, ProjectLease.AppCad), null);

            if (online)
            {
                var cfg = loaded?.Read.Config;
                var rows = new List<(string, string, string?)>
                {
                    ("Name", ProjectStore.Current.Name, "Home.Name"),
                    ("Client", Dash(cfg?.Project?.Client ?? ProjectStore.Current.Info.ClientName), "Home.Client"),
                    ("Location", Dash(cfg?.Project?.Location ?? ProjectStore.Current.Info.Location), "Home.Location"),
                    ("Persona", Dash(cfg?.Project?.Persona ?? ""), "Home.Persona"),
                    ("File", path, "Home.Path"),
                    ("Size", OpsUi.Size(info.Item1), "Home.Size"),
                };
                _facts.Children.Clear();
                _facts.Children.Add(OpsUi.Facts(rows));

                _config.Children.Clear();
                if (cfg is null || !cfg.Configured)
                    _config.Children.Add(OpsUi.Text(err ?? "This file has no project configuration yet."));
                else
                {
                    var lv = cfg.Levels?.Items ?? Array.Empty<ConfigLevelItem>();
                    _config.Children.Add(OpsUi.Facts(new (string, string, string?)[]
                    {
                        ("Revision", $"configuration {cfg.Revision}, file {loaded!.Revision}", "Home.ConfigRev"),
                        ("Drawing unit", cfg.Units?.DrawingUnit + (cfg.Units?.Locked == true ? " (locked)" : ""), "Home.Unit"),
                        ($"Levels ({lv.Count})", lv.Count == 0 ? "none" : string.Join(", ", lv.Select(l => l.Name)), "Home.Levels"),
                        ("Layer sets", cfg.LayerSets is { Sets.Count: > 0 } ? string.Join(", ", cfg.LayerSets.Sets) : "none", "Home.LayerSets"),
                        ("Discipline tabs", cfg.Tabs is { Items.Count: > 0 } ? string.Join(", ", cfg.Tabs.Items.Select(t => t.Name)) : "none", "Home.Tabs"),
                    }));
                }
                var applied = loaded?.Applied;
                _cadApplied.Text = applied is null ? "The drawing has not applied a configuration yet."
                    : $"The drawing has applied configuration revision {applied.Rev} ({applied.Result}).";
            }

            _cadState.Text = cadHeld ? "Another program (AORMS-Works drafting) has this project's drawing open. Close it there to draft here."
                : ProjectDrafting.Current.BoundTo(path) ? "The drawing is open on the Drafting page." : "The drawing opens when the Drafting page is shown.";
            _openCad.IsEnabled = online;
            _dbState.Text = online ? "Database: online. This window holds the project." : "Database: offline. The project is released.";
            _dbNote.Text = online
                ? "Taking it offline closes the drawing (it must be saved), folds the write-ahead log into the file and lets go of the project, so Compact, Restore and copying the file are safe."
                : "Compact, Restore and copying the project file are possible now. Take it online to work again.";
            if (_dbToggle is not null && _wait is null)
            {
                _dbToggle.Content = online ? "Take database offline" : "Take database online";
                AutomationProperties.SetName(_dbToggle, (string)_dbToggle.Content);
            }
            if (_syncState.Text.Length == 0) _syncState.Text = SyncStatusService.Current.Text.Length > 0 ? SyncStatusService.Current.Text : "Synced";
        }
        catch (Exception ex)
        {
            // a failed look is shown, never swallowed: the page stays usable and the next tick tries again
            _busy.Text = "Could not read the state: " + ex.Message;
        }
        finally { _refreshing = false; }
    }

    static string Dash(string s) => string.IsNullOrWhiteSpace(s) ? "-" : s;

    // ---- actions

    async Task OpenCadAsync()
    {
        if (OpsProject.Session is not { } s) return;
        var r = await OpsProject.Launcher.OpenAsync(s.Path);
        if (r.Outcome is not CadLaunch.Started) AppNotify.Error("Drawing", r.Message);
        await RefreshAsync();
    }

    async Task ToggleDbAsync()
    {
        if (OpsProject.Session is not { } s || _dbToggle is null) return;
        if (!s.Online)
        {
            OpsProject.GoOnline(out var m);
            AppNotify.Info("Database", m);
            await RefreshAsync();
            return;
        }
        if (App.MainWindow is { } w) await w.SaveProjectAsync(quiet: true);
        _wait = new CancellationTokenSource();
        _dbToggle.IsEnabled = false;
        _cancelWait!.Visibility = ProjectLease.IsHeldByOther(s.Path, ProjectLease.AppCad) ? Visibility.Visible : Visibility.Collapsed;
        _busy.Text = ProjectLease.IsHeldByOther(s.Path, ProjectLease.AppCad) ? "Waiting for the other program (AORMS-Works drafting) to close the project…" : "Folding the log into the file…";
        try
        {
            var r = await OpsProject.GoOfflineAsync(_wait.Token);
            _busy.Text = r.Message;
            AppNotify.Show("Database", r.Message, r.Offline ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
        }
        catch (OperationCanceledException) { _busy.Text = "Cancelled; the project database is still online."; }
        finally
        {
            _wait.Dispose();
            _wait = null;
            _dbToggle.IsEnabled = true;
            _cancelWait.Visibility = Visibility.Collapsed;
        }
        await RefreshAsync();
    }

}
