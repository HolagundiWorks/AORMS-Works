// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Microsoft.Data.Sqlite;

namespace Office.Shared;

/// <summary>What <see cref="ProjectSaveAs.Run"/> wrote: the new file, the save inside it, and the backup of a file it replaced (null when there was none).</summary>
public sealed record ProjectSavedAs(string Path, ProjectSaved Saved, string? ReplacedBackup);

/// <summary>
/// MynaOps' File &gt; Save as (MynaOps docs/PROJECT-FILE.md, "File &gt; Save as"): the whole project file is copied, the project document and the
/// configuration are written into the copy in one revision, the copy is checked, and only then does it take the chosen name. The copy keeps the
/// original's <c>meta.project_id</c>. Nothing is replaced and the original is never written when any step fails.
/// </summary>
public static class ProjectSaveAs
{
    // Tables a Save as writes into (or whose rows it adds): every other table must arrive in the copy row for row.
    static readonly string[] Written = { "meta", "change", "project_doc" };

    /// <summary>
    /// Save the project as <paramref name="target"/>. Refused (a <see cref="ProjectSaveException"/>, part <see cref="SavePart.File"/>) while MynaCAD has
    /// <paramref name="source"/> open, when <paramref name="target"/> is <paramref name="source"/>, or when an existing target is open in another
    /// program (<paramref name="openCheck"/>, default <see cref="ProjectDatabase.OpenElsewhere"/>). An existing target is kept as a
    /// <c>before-save-as</c> backup and then replaced. <paramref name="afterWrite"/> is called with the temporary copy's path after the document is
    /// written and before the copy is checked (tests use it to damage the copy). <paramref name="expected"/> and <paramref name="overwrite"/> are as
    /// for <see cref="ProjectSave.Commit(OdpFile, string, StoreDetails, IReadOnlyList{StoreLevel}, ProjectDocBase?, bool)"/>: the copy holds the original's
    /// record, so a competing change there is found the same way. Every expected failure is a <see cref="ProjectSaveException"/>.
    /// </summary>
    public static ProjectSavedAs Run(string source, string target, string projectJson, StoreDetails details, IReadOnlyList<StoreLevel> levels,
        Func<string, OpenElsewhereResult>? openCheck = null, Action<string>? afterWrite = null, ProjectDocBase? expected = null, bool overwrite = false)
    {
        source = System.IO.Path.GetFullPath(source);
        target = System.IO.Path.GetFullPath(target);
        if (ProjectDatabase.SamePath(source, target))
            throw new ProjectSaveException(SavePart.File, "Nothing was saved: Save as needs a different file name (use Save to write this project).");
        if (!File.Exists(source))
            throw new ProjectSaveException(SavePart.File, "Nothing was saved: the project file is no longer there.");
        if (ProjectLease.IsHeldByOther(source, ProjectLease.AppCad))
            throw new ProjectSaveException(SavePart.File, "Nothing was saved: MynaCAD has this project open. Close it in MynaCAD, then use Save as.");
        openCheck ??= p => ProjectDatabase.OpenElsewhere(p);
        ProjectFilePlace.CheckTarget(target, openCheck);

        var tmp = ProjectFilePlace.TempFor(target, "saveas");
        try
        {
            // ---- copy: one consistent state of the original, counted before and after so a write during the copy is caught
            Dictionary<string, long> counts;
            string projectId;
            using (var db = Open(source, SqliteOpenMode.ReadOnly))
            {
                counts = Counts(db);
                projectId = Text(db, "SELECT value FROM meta WHERE key = 'project_id'") ?? "";
                Exec(db, "VACUUM INTO $to", ("$to", tmp));
                if (!Same(counts, Counts(db)))
                    throw new ProjectSaveException(SavePart.File, "Nothing was saved: the project changed while it was being copied. Try again.");
            }
            using (var db = Open(tmp, SqliteOpenMode.ReadWrite))
                Exec(db, "PRAGMA journal_mode=WAL");     // as every project file: one writer, readers never blocked

            // ---- write the project into the copy
            ProjectSaved saved;
            using (var odp = OdpFile.Open(tmp))
                saved = ProjectSave.Commit(odp, projectJson, details, levels, expected, overwrite);
            afterWrite?.Invoke(tmp);
            ProjectFilePlace.Settle(tmp);

            // ---- check the copy before it takes the name
            Check(tmp, projectId, counts, projectJson);

            // ---- take the name
            var backup = ProjectFilePlace.Place(tmp, target, "before-save-as", openCheck);
            return new ProjectSavedAs(target, saved, backup);
        }
        catch (Exception ex) when (ProjectSaveException.Expected(ex))
        {
            ProjectFilePlace.RemoveWithSidecars(tmp);
            throw ProjectSaveException.From(ex);
        }
    }

    static void Check(string tmp, string projectId, Dictionary<string, long> counts, string projectJson)
    {
        static ProjectSaveException Bad(string why) => new(SavePart.File, "Nothing was saved: the copy did not check out (" + why + "). The original is unchanged.");
        using (var odp = OdpFile.Open(tmp))
        {
            if (odp.Meta().ProjectId != projectId) throw Bad("its project ID differs");
            if (odp.ProjectDoc() != projectJson) throw Bad("the project record in it differs from the one written");
        }
        SqliteConnection.ClearAllPools();
        using (var db = Open(tmp, SqliteOpenMode.ReadOnly))
        {
            var copied = Counts(db);
            foreach (var (table, n) in counts)
                if (!copied.TryGetValue(table, out var m) || m != n) throw Bad($"table {table} has {(copied.ContainsKey(table) ? m : 0)} rows, the original {n}");
        }
        if (ProjectDatabase.IntegrityCheck(tmp) is { Count: > 0 } problems) throw Bad("SQLite integrity check: " + problems[0]);
        SqliteConnection.ClearAllPools();
        ProjectFilePlace.RemoveSidecars(tmp);
    }

    static Dictionary<string, long> Counts(SqliteConnection db)
    {
        var tables = new List<string>();
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
            using var r = cmd.ExecuteReader();
            while (r.Read()) tables.Add(r.GetString(0));
        }
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var t in tables.Where(t => Array.IndexOf(Written, t) < 0))
        {
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT count(*) FROM \"" + t.Replace("\"", "\"\"") + "\"";
            counts[t] = Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }
        return counts;
    }

    static bool Same(Dictionary<string, long> a, Dictionary<string, long> b) => a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value);

    static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false, DefaultTimeout = 5 }.ToString());
        try { db.Open(); return db; }
        catch { db.Dispose(); throw; }
    }

    static string? Text(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar() as string;
    }

    static void Exec(SqliteConnection db, string sql, params (string Name, object Value)[] args)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in args) cmd.Parameters.AddWithValue(n, v);
        cmd.ExecuteNonQuery();
    }
}
