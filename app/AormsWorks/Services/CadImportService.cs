// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using AormsWorks.Takeoff;

namespace AormsWorks.Services;

/// <summary>
/// Adapts <see cref="ProjectStore"/> to the CAD importer (AormsWorks.Takeoff). Take-off happens in
/// Reads aorms-works-bridge v1 JSON (from AORMS-Works drafting take-off export or legacy CAD bridge files) and merges into the open project.
/// </summary>
public static class CadImportService
{
    static Action? _undo;
    public static bool CanUndo => _undo is not null;

    /// <summary>
    /// What the undo step undoes, for the menu: "Undo import of &lt;drawing&gt; (estimate rows: 1 added, 2 updated)"; null when there is nothing to undo.
    /// It names the estimate rows because an import never changes the drawing.
    /// </summary>
    public static string? UndoLabel { get; private set; }

    /// <summary>Raised when an import was applied or undone (the menu's undo label changes).</summary>
    public static event Action? UndoChanged;

    /// <summary>The menu label of the undo step <paramref name="p"/> would make.</summary>
    public static string LabelFor(Prepared p)
    {
        var name = string.IsNullOrWhiteSpace(p.File.Drawing) ? "the drawing" : p.File.Drawing.Trim();
        var parts = new List<string>();
        if (p.Plan.Count(PlanAction.Add) is > 0 and var a) parts.Add($"{a} added");
        if (p.Plan.Count(PlanAction.Update) is > 0 and var u) parts.Add($"{u} updated");
        return $"Undo import of {name} (estimate rows: {string.Join(", ", parts)})";
    }

    public sealed record Prepared(BridgeFile File, ImportModel Model, ImportPlan Plan);

    public static Prepared Prepare(string path, ImportOptions? options = null)
    {
        var file = BridgeFile.Parse(System.IO.File.ReadAllText(path));
        var model = BuildModel(ProjectStore.Current);
        return new Prepared(file, model, CadImporter.Plan(file, model, options));
    }

    /// <summary>Same as <see cref="Prepare"/>, for bridge JSON that did not come from a file (in-memory or network).</summary>
    public static Prepared PrepareJson(string json, ImportOptions? options = null)
    {
        var file = BridgeFile.Parse(json);
        var model = BuildModel(ProjectStore.Current);
        return new Prepared(file, model, CadImporter.Plan(file, model, options));
    }

    /// <summary>Same as <see cref="Prepare"/>, for a take-off already read from the project file.</summary>
    public static Prepared Prepare(BridgeFile file, ImportOptions? options = null)
    {
        var model = BuildModel(ProjectStore.Current);
        return new Prepared(file, model, CadImporter.Plan(file, model, options));
    }

    /// <summary>Which AORMS-Works level each of the take-off's levels would be imported into (the importer's own mapping; nothing is changed).</summary>
    public static IReadOnlyDictionary<string, TakeoffLevels.WorksLevel> WorksLevels(BridgeFile file) => TakeoffLevels.WorksLevels(file, BuildModel(ProjectStore.Current));

    /// <summary>
    /// Applies the plan to the open project. One undo step via <see cref="Undo"/>. A plan with nothing to add or update changes nothing and is not an
    /// undo step, so the last real import stays undoable (AORMS-Works docs/AORMS-Works.md, rule 9).
    /// </summary>
    public static void Apply(Prepared p)
    {
        if (!p.Plan.HasChanges) return;
        var undo = CadImporter.Apply(p.Plan, p.Model);
        WriteBack(ProjectStore.Current, p.Model);
        _undo = () => { undo(); WriteBack(ProjectStore.Current, p.Model); ProjectStore.Current.Notify(); };
        UndoLabel = LabelFor(p);
        ProjectStore.Current.Notify();
        UndoChanged?.Invoke();
    }

    public static void Undo()
    {
        var u = _undo; _undo = null; UndoLabel = null; u?.Invoke();
        UndoChanged?.Invoke();
    }

    /// <summary>"Export for CAD": project details, floors above the plinth and beam depths, as aorms-works-bridge v1 JSON.</summary>
    public static string BuildExport() => CadExporter.Build(BuildModel(ProjectStore.Current));

    static ImportModel BuildModel(ProjectStore s)
    {
        var m = new ImportModel();
        m.Project["prepared_by_name"] = s.Info.PreparedByName;
        foreach (var l in s.Levels)
            m.Levels.Add(new LevelRec { Id = l.Id, Name = l.Name, HeightMm = l.HeightMm, SlabThicknessMm = l.SlabThicknessMm, BeamDepthMm = l.BeamDepthMm });
        m.Project["name"] = s.Info.Name;
        m.Project["client_name"] = s.Info.ClientName;
        m.Project["company_name"] = s.Info.CompanyName;
        m.Project["location"] = s.Info.Location;
        m.Project["address"] = s.Info.Address;
        m.Sheets["masonry"] = s.MasonryWalls;
        m.Sheets["masonry_openings"] = s.MasonryOpenings;
        m.Sheets["doors"] = s.Doors;
        m.Sheets["windows"] = s.Windows;
        m.Sheets["columns"] = s.Columns;
        m.Sheets["lintels"] = s.Lintels;
        m.Sheets["flooring"] = s.Flooring;
        m.Sheets["slabs"] = s.Slabs;
        return m;
    }

    static void WriteBack(ProjectStore s, ImportModel m)
    {
        // levels: update existing, add new, drop ones the undo removed (never Lvl0)
        for (int i = s.Levels.Count - 1; i >= 1; i--)
            if (m.Levels.All(r => r.Id != s.Levels[i].Id)) s.Levels.RemoveAt(i);
        foreach (var r in m.Levels)
        {
            var l = s.Levels.FirstOrDefault(x => x.Id == r.Id);
            if (l is null)
                s.Levels.Add(new LevelDef { Id = r.Id, Name = r.Name, HeightMm = r.HeightMm, SlabThicknessMm = r.SlabThicknessMm, BeamDepthMm = r.BeamDepthMm });
            else if (r.Id != "Lvl0")
            {
                l.HeightMm = r.HeightMm; l.SlabThicknessMm = r.SlabThicknessMm; l.BeamDepthMm = r.BeamDepthMm;
            }
        }
        string P(string k) => m.Project.TryGetValue(k, out var v) ? v : "";
        s.Info.Name = P("name"); s.Info.ClientName = P("client_name"); s.Info.CompanyName = P("company_name");
        s.Info.Location = P("location"); s.Info.Address = P("address");
    }
}
