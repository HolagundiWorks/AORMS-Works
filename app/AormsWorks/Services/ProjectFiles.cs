// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Text.Json.Nodes;
using AormsWorks.Services.Odp;
using Office.Shared;

namespace AormsWorks.Services;

/// <summary>
/// Opening and saving a project. A project is a project file (<c>.acly</c>): one SQLite file that holds the drawing, the take-off AORMS-Works drafting recorded
/// and the project itself (estimate, running bills, tasks, quantities, purchase orders, the rest). A project file from before (<c>.bbsproj</c>,
/// <c>.json</c>) still opens, and Save as puts it in a project file.
/// </summary>
public static class ProjectFiles
{
    /// <summary>The project file: one SQLite file with the drawing, the take-off and the project (<see cref="OdpFile"/>).</summary>
    public const string Extension = OdpFile.Extension;   // ".acly"; a file with the earlier extension is imported, not opened (AORMS-Works docs/ACLY-PROJECT-FILE.md)
    public static bool IsOdp(string? path) =>
        !string.IsNullOrEmpty(path) && path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    /// <param name="Base">The record as read from a project file (<see cref="ProjectStore.DocBase"/>); null for an older format or a file not there.</param>
    public sealed record Opened(JsonObject? Project, bool FromDrawingOnly, ProjectDocBase? Base = null);

    /// <summary>
    /// Read the project in a file. A project file that holds a take-off but no project yet (AORMS-Works drafting made it) opens as a new project
    /// named after the file; <see cref="Opened.FromDrawingOnly"/> says so.
    /// </summary>
    public static Opened? Open(string path, out string? error)
    {
        error = null;
        if (!IsOdp(path))
        {
            var legacy = EngineClient.LoadProject(path, out error);
            return legacy is null ? null : new Opened(legacy, false);
        }
        try
        {
            if (!File.Exists(path)) return new Opened(null, true);
            using var odp = OdpFile.Open(path);
            var doc = odp.ProjectDoc();
            var read = ProjectDocBase.Of(odp.Revision(), doc);
            if (doc is null) return new Opened(null, true, read);
            return JsonNode.Parse(doc) is JsonObject proj ? new Opened(proj, false, read) : throw new InvalidDataException("The project in this file is not a JSON object.");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException or HttpRequestException or Microsoft.Data.Sqlite.SqliteException)
        {
            error = ex.Message;
            return null;
        }
    }

    /// <summary>
    /// Write the project into a project file, keeping the drawing and take-off already in it. Used where no competing record can be there: a file
    /// the wizard just made, or one recreated because it had gone. <paramref name="written"/> is the record now in the file.
    /// </summary>
    public static bool Save(string path, JsonObject project, out string? error, out ProjectDocBase? written)
    {
        error = null;
        written = null;
        try
        {
            using var odp = File.Exists(path) ? OdpFile.Open(path) : OdpFile.Create(path, Path.GetFileNameWithoutExtension(path));
            var json = project.ToJsonString();
            var revision = odp.SetProjectDoc(json);
            ServedProject.NoteOwnRevision(path, revision);
            written = ProjectDocBase.Of(revision, json);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException or Microsoft.Data.Sqlite.SqliteException)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Make a project file the open project, as File > Open and "open a project" both do. Returns false and says why when the file
    /// cannot be read.
    /// </summary>
    public static bool OpenInto(ProjectStore store, string path, out string? error)
    {
        var opened = Open(path, out error);
        if (opened is null) return false;
        if (opened.Project is not null) store.LoadFrom(opened.Project);
        else
        {
            store.Reset(withSamples: false);     // a AORMS-Works drafting project with no AORMS-Works record yet: no sample members (R6)
            var stem = Path.GetFileNameWithoutExtension(path);
            store.Name = stem;                                                                       
            store.IsDirty = true;
        }
        store.FilePath = path;
        store.DocBase = opened.Base;
        if (IsOdp(path)) store.Info.AclyPath = path;
        return true;
    }
}
