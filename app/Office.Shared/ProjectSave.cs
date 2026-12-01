// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Microsoft.Data.Sqlite;

namespace Office.Shared;

/// <summary>
/// What <see cref="ProjectSave.Commit(OdpFile, string, StoreDetails, IReadOnlyList{StoreLevel}, ProjectDocBase?, bool)"/> wrote: the file's revision
/// afterwards, the configuration part (null for a file without configuration), and the record now in the file (<see cref="Base"/>, for the next save).
/// </summary>
public sealed record ProjectSaved(long Revision, ConfigWritten? Config, IReadOnlyList<ConfigLevelItem> Levels, ProjectDocBase Base);

/// <summary>
/// The project record AORMS-Works holds, as it was in the file when it was read or last written: the file's revision then and the SHA-256 of the record
/// (empty for a file with no record). A save compares the file with it to find a competing writer (AORMS-Works docs/PROJECT-FILE.md, "Competing writer").
/// </summary>
public sealed record ProjectDocBase(long Revision, string Sha256)
{
    /// <summary>The SHA-256 of a record as stored (lower-case hex); empty for none.</summary>
    public static string HashOf(string? json) => json is null ? "" :
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json))).ToLowerInvariant();

    /// <summary>The record of <paramref name="odp"/> as it is now.</summary>
    public static ProjectDocBase Of(OdpFile odp) => new(odp.Revision(), HashOf(odp.ProjectDoc()));

    public static ProjectDocBase Of(long revision, string? json) => new(revision, HashOf(json));
}

/// <summary>Who changed the record since AORMS-Works read it: the revision of that change and <c>sync.last</c>'s program and time (null when unknown).</summary>
public sealed record CompetingChange(long Revision, string? App, string? Time);

/// <summary>The part of a save that failed (<see cref="SavePart.None"/> when nothing failed).</summary>
public enum SavePart
{
    None,
    /// <summary>The user cancelled (no file was chosen). Not an error.</summary>
    Cancelled,
    /// <summary>The project document could not be written (it is not valid JSON).</summary>
    Document,
    /// <summary>The Settings and Levels values do not make a valid configuration.</summary>
    Configuration,
    /// <summary>The project file: missing, not a project file, locked by another program, read-only, or the disk is full.</summary>
    File,
    /// <summary>A new file was saved but could not be configured (adopted); the document is in the file.</summary>
    Adoption,
    /// <summary>Another program changed the project record since AORMS-Works read it; nothing was written (<see cref="ProjectSaveException.Competing"/>).</summary>
    Conflict,
}

/// <summary>A save that wrote nothing, and why (<see cref="Part"/>). <see cref="Exception.Message"/> is the sentence to show the user.</summary>
public sealed class ProjectSaveException : Exception
{
    public SavePart Part { get; }

    /// <summary>For <see cref="SavePart.Conflict"/>: the change that competes.</summary>
    public CompetingChange? Competing { get; init; }

    public ProjectSaveException(SavePart part, string message, Exception? inner = null) : base(message, inner) => Part = part;

    /// <summary>The part and a user-facing sentence for an exception a save threw.</summary>
    public static ProjectSaveException From(Exception ex) => ex switch
    {
        ProjectSaveException p => p,
        ConfigException c => new(SavePart.Configuration, "Nothing was saved: the project settings or levels are not valid (" + c.Message + ").", c),
        System.Text.Json.JsonException j => new(SavePart.Document, "Nothing was saved: the project could not be written (" + j.Message + ").", j),
        SqliteException { SqliteErrorCode: 5 or 6 } s => new(SavePart.File, "Nothing was saved: another program is writing to the project file. Try again in a moment.", s),
        SqliteException { SqliteErrorCode: 13 } s => new(SavePart.File, "Nothing was saved: the disk is full.", s),
        SqliteException { SqliteErrorCode: 8 } s => new(SavePart.File, "Nothing was saved: the project file is read-only.", s),
        SqliteException s => new(SavePart.File, "Nothing was saved: the project file could not be written (" + s.Message + ").", s),
        FileNotFoundException f => new(SavePart.File, "Nothing was saved: the project file is no longer there.", f),
        UnauthorizedAccessException u => new(SavePart.File, "Nothing was saved: this account may not write the project file.", u),
        InvalidDataException d => new(SavePart.File, "Nothing was saved: " + d.Message, d),
        IOException i => new(SavePart.File, "Nothing was saved: " + i.Message, i),
        _ => new(SavePart.File, "Nothing was saved: " + ex.Message, ex),
    };

    /// <summary>True for the exceptions a save is expected to meet; anything else is a defect and is not caught.</summary>
    public static bool Expected(Exception ex) =>
        ex is ProjectSaveException or ConfigException or System.Text.Json.JsonException or SqliteException or IOException or UnauthorizedAccessException or InvalidDataException;
}

/// <summary>
/// AORMS-Works' Save of a project file that already exists (docs/PROJECT-FILE.md, "Save"): the project document and the Settings and Levels values merged
/// into <c>config.*</c> in one transaction and one revision. Either both parts are in the file afterwards or neither is.
/// </summary>
public static class ProjectSave
{
    /// <summary>
    /// Open <paramref name="path"/> and <see cref="Commit(OdpFile, string, StoreDetails, IReadOnlyList{StoreLevel})"/>. Every expected failure, opening
    /// the file included, is a <see cref="ProjectSaveException"/> naming the part.
    /// </summary>
    public static ProjectSaved Commit(string path, string projectJson, StoreDetails details, IReadOnlyList<StoreLevel> levels, ProjectDocBase? expected = null, bool overwrite = false)
    {
        try
        {
            using var odp = OdpFile.Open(path);
            return Commit(odp, projectJson, details, levels, expected, overwrite);
        }
        catch (Exception ex) when (ProjectSaveException.Expected(ex)) { throw ProjectSaveException.From(ex); }
    }

    /// <summary>
    /// Write <paramref name="projectJson"/> and publish <paramref name="details"/> and <paramref name="levels"/> (<see cref="ConfigPublisher.Merge"/>) as
    /// one revision. The configuration is read under the write lock, so another program's configuration written just before is merged. A file without
    /// configuration gets only the document. Throws <see cref="ProjectSaveException"/>, with nothing written, when the document is not JSON, the merged
    /// configuration is not valid, or SQLite cannot commit. <see cref="ProjectSaved.Levels"/> is the configuration's level list after the save, for the
    /// caller to remember the <c>cid</c> of new storeys.
    /// </summary>
    public static ProjectSaved Commit(OdpFile odp, string projectJson, StoreDetails details, IReadOnlyList<StoreLevel> levels, ProjectDocBase? expected = null, bool overwrite = false)
    {
        ConfigWritten? config = null;
        IReadOnlyList<ConfigLevelItem> items = Array.Empty<ConfigLevelItem>();
        long revision;
        try
        {
            revision = odp.Batch(() =>
            {
                // Under the write lock: has another program changed the record since this one was read? Then nothing is written.
                if (expected is not null && !overwrite && Competing(odp, expected) is { } other)
                    throw new ProjectSaveException(SavePart.Conflict, Describe(other)) { Competing = other };
                try { odp.SetProjectDoc(projectJson); }
                catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidDataException)
                {
                    throw new ProjectSaveException(SavePart.Document, "Nothing was saved: the project could not be written (" + ex.Message + ").", ex);
                }
                var loaded = ProjectConfig.Read(odp);
                if (!loaded.Configured) return;
                var merged = ConfigPublisher.Merge(loaded.Read.Config, details, levels);
                config = ProjectConfig.Write(odp, merged);
                items = merged.Levels?.Items ?? Array.Empty<ConfigLevelItem>();
            });
        }
        catch (Exception ex) when (ProjectSaveException.Expected(ex)) { throw ProjectSaveException.From(ex); }
        // A configuration that did not change reports the revision before the batch; the save's revision is the one that counts.
        if (config is not null) config = config with { Revision = revision };
        return new ProjectSaved(revision, config, items, ProjectDocBase.Of(revision, projectJson));
    }

    /// <summary>The competing change when the record in the file is not the one <paramref name="expected"/> describes; null when it is.</summary>
    public static CompetingChange? Competing(OdpFile odp, ProjectDocBase expected)
    {
        if (ProjectDocBase.HashOf(odp.ProjectDoc()) == expected.Sha256) return null;
        // The revision of the latest logged change of the record (a writer that logs none: the file's revision).
        var logged = odp.ChangesSince(expected.Revision).LastOrDefault(c => c.Table == "project_doc");
        var revision = logged.Table is null ? odp.Revision() : logged.Revision;
        // sync.last names the writer of the latest revision only: it is that change's writer only when it is that revision. A writer that logged
        // nothing raised no revision either, so sync.last is someone else's (perhaps this window's own last save): no name then.
        string? app = null, time = null;
        try
        {
            if (logged.Table is not null && odp.MetaText("sync.last") is { Length: < 4096 } last && System.Text.Json.Nodes.JsonNode.Parse(last) is System.Text.Json.Nodes.JsonObject o
                && o["revision"] is System.Text.Json.Nodes.JsonValue rv && rv.TryGetValue<long>(out var r) && r == revision)
            {
                app = o["app"]?.GetValue<string>();
                time = o["time"]?.GetValue<string>();
            }
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or FormatException) { }
        return new CompetingChange(revision, app, time);
    }

    static string Describe(CompetingChange c)
    {
        var who = c.App switch { null or "" => "another program", "works" or LegacyFiles.AppEstimate => "another AORMS-Works window", "works-cad" or LegacyFiles.AppDrawing => "AORMS-Works drafting", var a => a };
        var when = string.IsNullOrEmpty(c.Time) ? "" : $" at {c.Time}";
        return $"Nothing was saved: the project record in the file was changed by {who} (revision {c.Revision}{when}) after this window read it. Saving now would overwrite those changes.";
    }
}
