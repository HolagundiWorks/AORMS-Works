// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

namespace Office.Shared;

/// <summary>What <see cref="ProjectFirstSave.Write"/> did: the new file's revision, and the backup of a file it replaced (null when there was none).</summary>
public sealed record ProjectFirstSaved(string Path, long Revision, string? ReplacedBackup, ProjectDocBase Base);

/// <summary>
/// The first save of a project that has no <c>.acly</c> (AORMS-Works docs/PROJECT-FILE.md, "First save"): a new project file holding the project record.
/// A file already at the chosen name is never written into: it is refused while open elsewhere, otherwise kept as a <c>before-replace</c> backup and
/// replaced. The new file is built under a temporary name, so the chosen name holds either the old file or the complete new one.
/// </summary>
public static class ProjectFirstSave
{
    /// <summary>
    /// Write a new project file named <paramref name="name"/> with <paramref name="projectJson"/> at <paramref name="target"/>. Every expected failure is
    /// a <see cref="ProjectSaveException"/> and leaves <paramref name="target"/> as it was. <paramref name="afterWrite"/> is called with the
    /// temporary file's path once it is complete and before it takes the name (failure-injection tests stop the process there).
    /// </summary>
    public static ProjectFirstSaved Write(string target, string name, string projectJson, Func<string, OpenElsewhereResult>? openCheck = null, Action<string>? afterWrite = null)
    {
        target = System.IO.Path.GetFullPath(target);
        openCheck ??= p => ProjectDatabase.OpenElsewhere(p);
        ProjectFilePlace.CheckTarget(target, openCheck);
        var tmp = ProjectFilePlace.TempFor(target, "new");
        try
        {
            long revision;
            using (var odp = OdpFile.Create(tmp, name))
                revision = odp.SetProjectDoc(projectJson);
            ProjectFilePlace.Settle(tmp);
            afterWrite?.Invoke(tmp);
            var backup = ProjectFilePlace.Place(tmp, target, "before-replace", openCheck);
            return new ProjectFirstSaved(target, revision, backup, ProjectDocBase.Of(revision, projectJson));
        }
        catch (Exception ex) when (ProjectSaveException.Expected(ex))
        {
            ProjectFilePlace.RemoveWithSidecars(tmp);
            throw ProjectSaveException.From(ex);
        }
    }
}
