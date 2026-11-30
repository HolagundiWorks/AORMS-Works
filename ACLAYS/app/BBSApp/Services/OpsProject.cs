// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Office.Shared;

namespace BBSApp.Services;

/// <summary>
/// The state of the open project: this window's lease and session (<see cref="ProjectSession"/>), the Drafting page's opener
/// (<see cref="DraftingLauncher"/>), the recent list, and the glue between the Settings and Levels pages and <c>config.*</c>. One project is open at a time (Q6: a second
/// MynaOps window opens a second project).
/// </summary>
public static class OpsProject
{
    public static ProjectSession? Session { get; private set; }
    public static DraftingLauncher Launcher { get; set; } = new();
    public static RecentProjects Recent { get; } = new();

    /// <summary>Raised (on any thread) when the session, its online state or the drawing's state may have changed.</summary>
    public static event Action? Changed;

    public static string? Path => Session?.Path;
    public static bool HasProject => Session is not null;
    public static bool Online => Session?.Online ?? false;

    public static void NotifyChanged() => Changed?.Invoke();

    /// <summary>
    /// Take the lease of <paramref name="path"/> without changing the project this MynaOps holds. Returns the refusal and no session when another
    /// MynaOps has it, or, unless <paramref name="takeOver"/>, when the file shows a live session of another MynaOps. The caller calls <see cref="Commit"/>
    /// once the project has been read, or disposes the session when it has not.
    /// </summary>
    public static SessionOpen TryOpen(string path, bool takeOver = false)
    {
        // The same project again: the session already held.
        if (Session is { } cur && string.Equals(cur.Path, System.IO.Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
            return new SessionOpen(cur, SessionRefusal.None);
        return ProjectSession.Open(path, takeOver);
    }

    /// <summary>Make <paramref name="opened"/> the held project (the one held before is released) and put it first in the recent list.</summary>
    public static void Commit(ProjectSession opened)
    {
        if (!ReferenceEquals(Session, opened))
        {
            Session?.Dispose();
            Session = opened;
        }
        Recent.Add(opened.Path);
        Changed?.Invoke();
    }

    /// <summary>Let go of the project (the lease, the holder record) and the Drafting page's drawing.</summary>
    public static void Detach()
    {
        ProjectDrafting.Current.Close();
        Session?.Dispose();
        Session = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// Wait until no other program holds the project's CAD lease (a standalone MynaCAD opened on the same file; ACLAYS does not start or control
    /// it, so the user closes it there). True when none holds it.
    /// </summary>
    public static async Task<bool> CloseCadAsync(string path, TimeSpan timeout, CancellationToken ct = default)
    {
        if (!ProjectLease.IsHeldByOther(path, ProjectLease.AppCad)) return true;
        var until = DateTime.UtcNow + timeout;
        while (ProjectLease.IsHeldByOther(path, ProjectLease.AppCad))
        {
            if (ct.IsCancellationRequested || DateTime.UtcNow >= until) return false;
            await Task.Delay(200, CancellationToken.None).ConfigureAwait(false);
        }
        return true;
    }

    public static async Task<OfflineResult> GoOfflineAsync(CancellationToken ct = default)
    {
        if (Session is not { } s) return new OfflineResult(false, "No project is open.");
        // The Drafting view holds the project's drawing (and its CAD lease): it lets go first, never with unsaved edits.
        if (ProjectDrafting.Current.BoundTo(s.Path))
        {
            if (ProjectDrafting.Current.IsDirty) return new OfflineResult(false, "The drawing has unsaved changes. Save the project first; the database stays online.");
            ProjectDrafting.Current.Close();
        }
        var r = await s.GoOfflineAsync(null, TimeSpan.FromSeconds(120), ct).ConfigureAwait(false);   // another program holding the file is waited for, not asked
        Changed?.Invoke();
        return r;
    }

    public static bool GoOnline(out string message)
    {
        if (Session is not { } s) { message = "No project is open."; return false; }
        var ok = s.GoOnline(out message);
        Changed?.Invoke();
        return ok;
    }

    // ---- the Settings and Levels pages <-> config.*

    /// <summary>The storeys the Levels page holds, without the plinth (<c>Lvl0</c> is AQC's own and is not configuration).</summary>
    public static IReadOnlyList<StoreLevel> StoreLevels(ProjectStore store) =>
        store.Levels.Where(l => l.Id != "Lvl0").Select(l => new StoreLevel(l.Name, l.HeightMm, l.SlabThicknessMm, l.BeamDepthMm, l.ConfigCid)).ToList();

    /// <summary>
    /// Read <c>config.levels</c> back into the page's storeys (docs/ops-first-workflow.md section 15, L4): at open and when the Levels page is shown.
    /// Does nothing while the page has unsaved edits, for a file without configuration, or when nothing differs. True when the storeys changed.
    /// </summary>
    public static bool ReadLevelsBack(ProjectStore store, string? path)
    {
        if (store.IsDirty || string.IsNullOrEmpty(path) || !ProjectFiles.IsOdp(path) || !File.Exists(path)) return false;
        ProjectConfig cfg;
        try
        {
            var loaded = ProjectConfig.Probe(path);
            if (!loaded.Configured) return false;
            cfg = loaded.Read.Config;
        }
        catch (Exception ex) when (ex is ConfigException or IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException) { return false; }
        var current = StoreLevels(store);
        var merged = LevelReadback.Merge(current, cfg);
        if (LevelReadback.Same(current, merged)) return false;
        var plinth = store.Levels.FirstOrDefault(l => l.Id == "Lvl0");
        var pool = store.Levels.Where(l => l.Id != "Lvl0").ToList();
        var next = new List<LevelDef>();
        foreach (var m in merged)
        {
            var def = pool.FirstOrDefault(l => m.Cid is { } c && l.ConfigCid == c) ?? pool.FirstOrDefault(l => l.ConfigCid is null && m.Cid is null && l.Name == m.Name) ?? pool.FirstOrDefault(l => l.ConfigCid is null && l.Name.Trim().Equals(m.Name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (def is null) def = new LevelDef { ShowMarker = true };
            else pool.Remove(def);
            def.Name = m.Name; def.HeightMm = m.HeightMm; def.SlabThicknessMm = m.SlabMm; def.BeamDepthMm = m.BeamMm; def.ConfigCid = m.Cid;
            next.Add(def);
        }
        store.Levels.Clear();
        if (plinth is not null) store.Levels.Add(plinth);
        foreach (var d in next) store.Levels.Add(d);
        store.EnsureDefaultLevels();
        store.RenumberLevels();
        store.Notify();
        return true;
    }

    /// <summary>After a save: the page's storeys learn the <c>cid</c> the configuration gave them (a new storey gets one on its first publish).</summary>
    public static void RememberCids(ProjectStore store, IReadOnlyList<ConfigLevelItem> items)
    {
        foreach (var l in store.Levels.Where(l => l.Id != "Lvl0" && l.ConfigCid is null))
            if (items.FirstOrDefault(i => string.Equals(i.Name, l.Name.Trim(), StringComparison.OrdinalIgnoreCase)) is { } item) l.ConfigCid = item.Cid;
    }

    public static StoreDetails StoreDetailsOf(ProjectStore store) =>
        new(store.Name, store.Info.ClientName, store.Info.Location, store.Info.Address, store.Info.Summary,
            store.Parties.Active == PartyRole.Contractor ? "Contractor" : "Project Manager");

    /// <summary>
    /// Save an existing project file: the project document and the Settings and Levels values in <c>config.*</c> as one revision
    /// (<see cref="ProjectSave.Commit(string, string, StoreDetails, IReadOnlyList{StoreLevel}, ProjectDocBase?, bool)"/>; docs/PROJECT-FILE.md, "Save").
    /// A record another program wrote since <see cref="ProjectStore.DocBase"/> is a conflict unless <paramref name="overwrite"/>. Throws
    /// <see cref="ProjectSaveException"/>, naming the part, with nothing written. Runs on
    /// the UI thread inside <see cref="ProjectSaveCoordinator.SaveAsync"/>, which clears the edits read here once it returns.
    /// </summary>
    public static ProjectSaved SaveProject(ProjectStore store, string path, bool overwrite = false)
    {
        var saved = ProjectSave.Commit(path, store.ToJson().ToJsonString(), StoreDetailsOf(store), StoreLevels(store), store.DocBase, overwrite);
        store.DocBase = saved.Base;
        RememberCids(store, saved.Levels);
        Services.Odp.ServedProject.NoteOwnRevision(path, saved.Revision);
        return saved;
    }

    /// <summary>
    /// A new project's in-memory project from its configuration: the details, the persona, and the storeys (the plinth, then every level from the
    /// ground floor up; basements are not part of the quantities model).
    /// </summary>
    public static void SeedStoreFromConfig(ProjectStore store, ProjectConfig cfg)
    {
        store.Reset(withSamples: false);         // a project from its configuration starts with what was measured, no sample members (R6)
        var p = cfg.Project;
        if (p is not null)
        {
            store.Name = p.Title;
            store.Info.ClientName = p.Client;
            store.Info.Location = p.Location;
            store.Info.Address = p.Address;
            store.Info.Summary = p.Summary;
            store.Parties.Active = string.Equals(p.Persona, "Contractor", StringComparison.OrdinalIgnoreCase) ? PartyRole.Contractor : PartyRole.PM;
        }
        if (cfg.Team is { } t) store.Info.PreparedByName = string.IsNullOrWhiteSpace(t.Engineer) ? t.Architect : t.Engineer;
        store.Levels.Clear();
        var d = cfg.Levels?.Defaults;
        store.Levels.Add(new LevelDef { Id = "Lvl0", Name = "Plinth", HeightMm = 3200, SlabThicknessMm = d?.SlabMm ?? 150, BeamDepthMm = d?.BeamMm ?? 450 });
        var n = 1;
        foreach (var l in (cfg.Levels?.Items ?? Array.Empty<ConfigLevelItem>()).Where(i => i.ElevationMm >= 0).OrderBy(i => i.ElevationMm))
            store.Levels.Add(new LevelDef { Id = "Lvl" + n++, Name = l.Name, HeightMm = l.HeightMm, SlabThicknessMm = l.SlabMm ?? d?.SlabMm ?? 150, BeamDepthMm = l.BeamMm ?? d?.BeamMm ?? 450, ConfigCid = l.Cid });
        store.EnsureDefaultLevels();
    }
}
