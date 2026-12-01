// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Diagnostics;
using Microsoft.Data.Sqlite;

namespace Office.Shared;

/// <summary>
/// Putting a finished project file in place of a chosen name (Save as, first save): the file is built under a temporary name beside the target,
/// settled into one file, then renamed. An existing target is refused while open elsewhere and otherwise kept as a backup first.
/// </summary>
static class ProjectFilePlace
{
    /// <summary>Failure-injection tests only: called with the target just before the rename, after an existing target's log was removed.</summary>
    internal static Action<string>? BeforeRenameForTest;

    /// <summary>The temporary name for building <paramref name="target"/> in this process (<c>.&lt;stem&gt;.&lt;pid&gt;.&lt;kind&gt;-tmp</c>, beside it).</summary>
    public static string TempFor(string target, string kind)
    {
        var folder = Path.GetDirectoryName(target) ?? throw new ProjectSaveException(SavePart.File, "Nothing was saved: the chosen file has no folder.");
        RemoveStale(folder, Path.GetFileNameWithoutExtension(target), kind);
        var tmp = Path.Combine(folder, $".{Path.GetFileNameWithoutExtension(target)}.{Environment.ProcessId}.{kind}-tmp");
        RemoveWithSidecars(tmp);
        return tmp;
    }

    /// <summary>Refuse an existing target that another program has open.</summary>
    public static void CheckTarget(string target, Func<string, OpenElsewhereResult> openCheck)
    {
        if (!File.Exists(target)) return;
        if (openCheck(target) is { IsOpen: true } held)
            throw new ProjectSaveException(SavePart.File, $"Nothing was saved: {Path.GetFileName(target)} is open in {held.Who ?? "another program"}. Close it there or choose another name.");
    }

    /// <summary>Fold the file's log into it so a rename moves one complete file.</summary>
    public static void Settle(string path)
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(path + "-wal") && new FileInfo(path + "-wal").Length > 0)
        {
            using var odp = OdpFile.Open(path);
            if (!odp.Checkpoint()) throw new ProjectSaveException(SavePart.File, "Nothing was saved: the new file could not be completed (its log could not be folded in).");
        }
        SqliteConnection.ClearAllPools();
        RemoveSidecars(path);
    }

    /// <summary>
    /// Rename the settled <paramref name="tmp"/> to <paramref name="target"/>. An existing target is checked again, kept as a <paramref name="reason"/>
    /// backup, and its stale log removed first. Returns the backup's path, or null when there was no file.
    /// </summary>
    public static string? Place(string tmp, string target, string reason, Func<string, OpenElsewhereResult> openCheck)
    {
        CheckTarget(target, openCheck);
        string? backup = null;
        if (File.Exists(target))
        {
            // Fold the target's log into it first: the log is then empty, so removing it below loses nothing even if this process dies before the
            // rename (the name then still holds the whole old file). A stale log must not be left to be read against the new file.
            if (File.Exists(target + "-wal") && new FileInfo(target + "-wal").Length > 0)
            {
                SqliteConnection.ClearAllPools();
                bool folded;
                using (var odp = OdpFile.Open(target)) folded = odp.Checkpoint();
                SqliteConnection.ClearAllPools();
                if (!folded) throw new ProjectSaveException(SavePart.File, $"Nothing was saved: {Path.GetFileName(target)} is being read by another program. Close it there or choose another name.");
            }
            backup = ProjectDatabase.Backup(target, reason);
            RemoveFile(target + "-wal");
            RemoveFile(target + "-shm");
        }
        BeforeRenameForTest?.Invoke(target);
        File.Move(tmp, target, overwrite: true);
        RemoveSidecars(tmp);
        return backup;
    }

    public static void RemoveWithSidecars(string path)
    {
        RemoveFile(path);
        RemoveSidecars(path);
    }

    public static void RemoveSidecars(string path)
    {
        RemoveFile(path + "-wal");
        RemoveFile(path + "-shm");
        RemoveFile(path + "-journal");
    }

    public static void RemoveFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Rows per table of an open project file, leaving out the tables in <paramref name="except"/>.</summary>
    public static Dictionary<string, long> Counts(SqliteConnection db, params string[] except)
    {
        var tables = new List<string>();
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
            using var r = cmd.ExecuteReader();
            while (r.Read()) tables.Add(r.GetString(0));
        }
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var t in tables.Where(t => Array.IndexOf(except, t) < 0))
        {
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT count(*) FROM \"" + t.Replace("\"", "\"\"") + "\"";
            counts[t] = Convert.ToInt64(cmd.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }
        return counts;
    }

    /// <summary>Temporary files a killed AORMS-Works left for this target: removed when the process that made them is gone.</summary>
    static void RemoveStale(string folder, string stem, string kind)
    {
        string[] found;
        try { found = Directory.GetFiles(folder, $".{stem}.*.{kind}-tmp*"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
        var prefix = $".{stem}.";
        foreach (var f in found)
        {
            var name = Path.GetFileName(f);
            var rest = name[prefix.Length..];
            var dot = rest.IndexOf('.');
            if (dot <= 0 || !int.TryParse(rest[..dot], out var pid) || pid == Environment.ProcessId || Alive(pid)) continue;
            RemoveFile(f);
        }
    }

    static bool Alive(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return false; }
    }
}
