// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Office.Shared;

namespace AormsWorks.Services;

/// <summary>
/// An annotated drawing PDF AORMS-Works drafting generated once a take-off was complete (quantity lines, measurements, hatches) and recorded in
/// the project file. AORMS-Works keeps a verified copy with the project.
/// </summary>
public sealed class StoredAnnotatedDrawing
{
    public string DrawingId { get; set; } = "";
    public string Drawing { get; set; } = "";
    /// <summary>Absolute path of the stored PDF.</summary>
    public string File { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string Generated { get; set; } = "";
    /// <summary>The drawing revision (SHA-256) the take-off was measured from, when AORMS-Works drafting gave it.</summary>
    public string Revision { get; set; } = "";
    public string Fetched { get; set; } = "";

    public JsonObject ToJson() => new()
    {
        ["drawing_id"] = DrawingId, ["drawing"] = Drawing, ["file"] = File, ["sha256"] = Sha256,
        ["generated"] = Generated, ["revision"] = Revision, ["fetched"] = Fetched,
    };

    public static StoredAnnotatedDrawing FromJson(JsonObject o) => new()
    {
        DrawingId = o["drawing_id"]?.GetValue<string>() ?? "", Drawing = o["drawing"]?.GetValue<string>() ?? "",
        File = o["file"]?.GetValue<string>() ?? "", Sha256 = o["sha256"]?.GetValue<string>() ?? "",
        Generated = o["generated"]?.GetValue<string>() ?? "", Revision = o["revision"]?.GetValue<string>() ?? "",
        Fetched = o["fetched"]?.GetValue<string>() ?? "",
    };

    public bool Exists => !string.IsNullOrEmpty(File) && System.IO.File.Exists(File);
}

public static class AnnotatedStore
{
    /// <summary>Folder for the project's annotated drawings: beside the saved project (<c>&lt;name&gt;.assets\annotated</c>), or under the app data folder until it is saved.</summary>
    public static string FolderFor(ProjectStore store) => FolderOf(store.FilePath);

    /// <summary>The annotated folder of a project path (<see cref="AnnotatedFolder.For"/>); the app data folder for a project without one.</summary>
    public static string FolderOf(string? projectPath) => AnnotatedFolder.For(projectPath, Path.Combine(Branding.AppDataDirectory, "annotated"));

    /// <summary>
    /// The project is getting a file or a new one (AORMS-Works docs/PROJECT-FILE.md, "Annotated drawings"): copy its annotated PDFs from the folder of
    /// <paramref name="fromProjectPath"/> to the folder of <paramref name="toProjectPath"/>, verified, and point the entries at the copies. Call
    /// <see cref="AnnotatedFolder.Commit"/> after the save that holds the new paths, or <see cref="Undo"/> when it failed. Null when there is nothing to move.
    /// Throws <see cref="IOException"/> (nothing changed) when a copy cannot be made.
    /// </summary>
    public static AnnotatedMove? MoveTo(ProjectStore store, string? fromProjectPath, string toProjectPath)
    {
        var list = store.Info.AnnotatedDrawings;
        if (list.Count == 0) return null;
        var move = AnnotatedFolder.Copy(list.Select(a => new AnnotatedFile(a.DrawingId, a.File, a.Sha256)).ToList(), FolderOf(fromProjectPath), FolderOf(toProjectPath));
        foreach (var a in list)
            if (move.NewPath(a.DrawingId) is { } p) a.File = p;
        return move;
    }

    /// <summary>The save after <see cref="MoveTo"/> failed: the entries point at their old files again and the copies are removed.</summary>
    public static void Undo(ProjectStore store, AnnotatedMove move)
    {
        foreach (var a in store.Info.AnnotatedDrawings)
            if (move.Copied.FirstOrDefault(c => c.Key == a.DrawingId) is { } c) a.File = c.From;
        AnnotatedFolder.Abandon(move);
    }

    /// <summary>Stores a verified PDF and records it on the project, replacing the earlier copy for the same drawing.</summary>
    public static StoredAnnotatedDrawing Save(ProjectStore store, string drawingId, string drawingName, byte[] pdf, string? generated, string? revision)
    {
        var folder = FolderFor(store);
        Directory.CreateDirectory(folder);
        var sha = Convert.ToHexString(SHA256.HashData(pdf));
        var safe = string.Concat(drawingName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        if (string.IsNullOrWhiteSpace(safe)) safe = "drawing";
        var path = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(safe)}-{sha[..8]}.pdf");
        File.WriteAllBytes(path, pdf);

        var list = store.Info.AnnotatedDrawings;
        var old = list.FirstOrDefault(a => a.DrawingId == drawingId);
        if (old is not null)
        {
            list.Remove(old);
            if (!string.Equals(old.File, path, StringComparison.OrdinalIgnoreCase)) { try { File.Delete(old.File); } catch { /* in use: leave it */ } }
        }
        var entry = new StoredAnnotatedDrawing
        {
            DrawingId = drawingId, Drawing = drawingName, File = path, Sha256 = sha,
            Generated = generated ?? "", Revision = revision ?? "", Fetched = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
        };
        list.Add(entry);
        store.Notify();
        return entry;
    }
}
