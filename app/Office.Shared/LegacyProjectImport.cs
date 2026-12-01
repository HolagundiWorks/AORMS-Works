// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Microsoft.Data.Sqlite;

namespace Office.Shared;

/// <summary>Why an <c>.osp</c> could not be imported (the message is the sentence to show), and the <c>.acly</c> already there, if that was the reason.</summary>
public sealed class LegacyImportException(string message, string? existing = null, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>The <c>.acly</c> that already exists beside the <c>.osp</c> (the user can open it instead); null for other reasons.</summary>
    public string? Existing { get; } = existing;
}

/// <summary>
/// Bringing a project file from before the .acly format (<c>.osp</c>) in (AORMS-Works docs/ACLY-PROJECT-FILE.md, "Import of an .osp"): a copy beside it under the
/// <c>.acly</c> name, checked before it takes the name. The contents are unchanged (same tables, format id, project ID and revision); the <c>.osp</c>
/// is opened read-only and never written.
/// </summary>
public static class LegacyProjectImport
{
    /// <summary>The <c>.acly</c> an <c>.osp</c> imports to: same folder, same name.</summary>
    public static string TargetFor(string ospPath) => Path.ChangeExtension(Path.GetFullPath(ospPath), OdpFile.Extension);

    /// <summary>Import <paramref name="ospPath"/>; returns the <c>.acly</c> written. Throws <see cref="LegacyImportException"/> with nothing written.</summary>
    public static string Import(string ospPath)
    {
        var source = Path.GetFullPath(ospPath);
        if (!OdpFile.LooksLikeLegacyPath(source)) throw new LegacyImportException($"{Path.GetFileName(source)} is not an .osp project file.");
        if (!File.Exists(source)) throw new LegacyImportException($"{Path.GetFileName(source)} was not found.");
        var target = TargetFor(source);
        if (File.Exists(target))
            throw new LegacyImportException($"{Path.GetFileName(target)} already exists beside it (an earlier import, or another project of that name). Open it instead; nothing was written.", target);

        var tmp = ProjectFilePlace.TempFor(target, "import");
        try
        {
            Dictionary<string, long> counts;
            string projectId;
            using (var db = OpenSource(source))
            {
                var format = Text(db, "SELECT value FROM meta WHERE key = 'format'");
                if (!SuiteWire.IsProjectFormat(format)) throw new LegacyImportException($"{Path.GetFileName(source)} is not a project file (its format is {format ?? "missing"}).");
                if (int.TryParse(Text(db, "SELECT value FROM meta WHERE key = 'version'"), out var v) && v > OdpFile.Version)
                    throw new LegacyImportException($"{Path.GetFileName(source)} is project file version {v}; this program reads version {OdpFile.Version}.");
                projectId = Text(db, "SELECT value FROM meta WHERE key = 'project_id'") ?? "";
                counts = ProjectFilePlace.Counts(db);
                Exec(db, "VACUUM INTO $to", ("$to", tmp));
            }
            using (var db = Open(tmp, SqliteOpenMode.ReadWrite))
            {
                Exec(db, "PRAGMA journal_mode=WAL");
                if ((Text(db, "SELECT value FROM meta WHERE key = 'project_id'") ?? "") != projectId)
                    throw new LegacyImportException("The copy did not check out (its project ID differs); nothing was written.");
                var copied = ProjectFilePlace.Counts(db);
                foreach (var (table, n) in counts)
                    if (!copied.TryGetValue(table, out var m) || m != n)
                        throw new LegacyImportException($"The copy did not check out (table {table}); nothing was written.");
            }
            if (ProjectDatabase.IntegrityCheck(tmp) is { Count: > 0 } problems)
                throw new LegacyImportException("The copy did not check out (" + problems[0] + "); nothing was written.");
            ProjectFilePlace.Settle(tmp);
            if (File.Exists(target)) throw new LegacyImportException($"{Path.GetFileName(target)} appeared while importing; nothing was written.", target);
            File.Move(tmp, target);
            ProjectFilePlace.RemoveSidecars(tmp);
            return target;
        }
        catch (Exception ex) when (ex is not LegacyImportException && (ex is SqliteException or IOException or UnauthorizedAccessException or InvalidDataException or ProjectSaveException))
        {
            ProjectFilePlace.RemoveWithSidecars(tmp);
            throw new LegacyImportException($"{Path.GetFileName(source)} could not be imported: {ex.Message}", null, ex);
        }
        catch
        {
            ProjectFilePlace.RemoveWithSidecars(tmp);
            throw;
        }
    }

    /// <summary>
    /// Read the .osp without leaving anything beside it. With no write-ahead log the file is complete and no one has it open in WAL mode, so it is
    /// read as immutable (SQLite then creates no -wal or -shm files); with a log, its contents must be read too, so it is opened read-only as usual
    /// (the log files are already there).
    /// </summary>
    static SqliteConnection OpenSource(string path)
    {
        if (File.Exists(path + "-wal")) return Open(path, SqliteOpenMode.ReadOnly);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = new Uri(path).AbsoluteUri + "?immutable=1", Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        try { db.Open(); return db; }
        catch { db.Dispose(); throw; }
    }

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
        try { return cmd.ExecuteScalar() as string; }
        catch (SqliteException) { return null; }
    }

    static void Exec(SqliteConnection db, string sql, params (string Name, object Value)[] args)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in args) cmd.Parameters.AddWithValue(n, v);
        cmd.ExecuteNonQuery();
    }
}
