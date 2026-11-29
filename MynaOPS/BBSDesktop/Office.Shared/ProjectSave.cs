// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

namespace Office.Shared;

/// <summary>What <see cref="ProjectSave.Commit"/> wrote: the file's revision afterwards, and the configuration part (null for a file without configuration).</summary>
public sealed record ProjectSaved(long Revision, ConfigWritten? Config, IReadOnlyList<ConfigLevelItem> Levels);

/// <summary>
/// MynaOps' Save of a project file that already exists (docs/PROJECT-FILE.md, "Save"): the project document and the Settings and Levels values merged
/// into <c>config.*</c> in one transaction and one revision. Either both parts are in the file afterwards or neither is.
/// </summary>
public static class ProjectSave
{
    /// <summary>
    /// Write <paramref name="projectJson"/> and publish <paramref name="details"/> and <paramref name="levels"/> (<see cref="ConfigPublisher.Merge"/>) as
    /// one revision. The configuration is read under the write lock, so another program's configuration written just before is merged. A file without
    /// configuration gets only the document. Throws, with nothing written, when the document is not JSON, the merged configuration is not valid
    /// (<see cref="ConfigException"/>), or SQLite cannot commit. <see cref="ProjectSaved.Levels"/> is the configuration's level list after the save,
    /// for the caller to remember the <c>cid</c> of new storeys.
    /// </summary>
    public static ProjectSaved Commit(OdpFile odp, string projectJson, StoreDetails details, IReadOnlyList<StoreLevel> levels)
    {
        ConfigWritten? config = null;
        IReadOnlyList<ConfigLevelItem> items = Array.Empty<ConfigLevelItem>();
        var revision = odp.Batch(() =>
        {
            odp.SetProjectDoc(projectJson);
            var loaded = ProjectConfig.Read(odp);
            if (!loaded.Configured) return;
            var merged = ConfigPublisher.Merge(loaded.Read.Config, details, levels);
            config = ProjectConfig.Write(odp, merged);
            items = merged.Levels?.Items ?? (IReadOnlyList<ConfigLevelItem>)Array.Empty<ConfigLevelItem>();
        });
        // A configuration that did not change reports the revision before the batch; the save's revision is the one that counts.
        if (config is not null) config = config with { Revision = revision };
        return new ProjectSaved(revision, config, items);
    }
}
