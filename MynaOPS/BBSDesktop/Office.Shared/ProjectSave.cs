// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Microsoft.Data.Sqlite;

namespace Office.Shared;

/// <summary>What <see cref="ProjectSave.Commit(OdpFile, string, StoreDetails, IReadOnlyList{StoreLevel})"/> wrote: the file's revision afterwards, and the configuration part (null for a file without configuration).</summary>
public sealed record ProjectSaved(long Revision, ConfigWritten? Config, IReadOnlyList<ConfigLevelItem> Levels);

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
}

/// <summary>A save that wrote nothing, and why (<see cref="Part"/>). <see cref="Exception.Message"/> is the sentence to show the user.</summary>
public sealed class ProjectSaveException : Exception
{
    public SavePart Part { get; }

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
/// MynaOps' Save of a project file that already exists (docs/PROJECT-FILE.md, "Save"): the project document and the Settings and Levels values merged
/// into <c>config.*</c> in one transaction and one revision. Either both parts are in the file afterwards or neither is.
/// </summary>
public static class ProjectSave
{
    /// <summary>
    /// Open <paramref name="path"/> and <see cref="Commit(OdpFile, string, StoreDetails, IReadOnlyList{StoreLevel})"/>. Every expected failure, opening
    /// the file included, is a <see cref="ProjectSaveException"/> naming the part.
    /// </summary>
    public static ProjectSaved Commit(string path, string projectJson, StoreDetails details, IReadOnlyList<StoreLevel> levels)
    {
        try
        {
            using var odp = OdpFile.Open(path);
            return Commit(odp, projectJson, details, levels);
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
    public static ProjectSaved Commit(OdpFile odp, string projectJson, StoreDetails details, IReadOnlyList<StoreLevel> levels)
    {
        ConfigWritten? config = null;
        IReadOnlyList<ConfigLevelItem> items = Array.Empty<ConfigLevelItem>();
        long revision;
        try
        {
            revision = odp.Batch(() =>
            {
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
        return new ProjectSaved(revision, config, items);
    }
}
