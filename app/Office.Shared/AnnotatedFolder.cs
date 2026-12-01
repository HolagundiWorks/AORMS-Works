// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Security.Cryptography;

namespace Office.Shared;

/// <summary>One stored annotated PDF: <see cref="Key"/> identifies its entry (the drawing id), <see cref="Sha256"/> is the hash recorded when it was stored.</summary>
public sealed record AnnotatedFile(string Key, string Path, string Sha256);

/// <summary>One PDF of a <see cref="AnnotatedMove"/>: from where to where, and whether the move made the target (and so may remove it on rollback).</summary>
public sealed record AnnotatedCopy(string Key, string From, string To, bool Created);

/// <summary>
/// What <see cref="AnnotatedFolder.Copy"/> did: the copies made (<see cref="Copied"/>), and the entries left where they were because their file is
/// missing or no longer matches its hash (<see cref="Skipped"/>, with the reason). Nothing is removed until <see cref="AnnotatedFolder.Commit"/>.
/// </summary>
public sealed record AnnotatedMove(string FromFolder, string ToFolder, IReadOnlyList<AnnotatedCopy> Copied, IReadOnlyList<(string Key, string Reason)> Skipped)
{
    /// <summary>The new path of an entry, or null when it was not copied.</summary>
    public string? NewPath(string key) => Copied.FirstOrDefault(c => c.Key == key)?.To;
}

/// <summary>
/// AORMS-Works' annotated drawing PDFs live beside the project file in <c>&lt;name&gt;.assets/annotated/</c> (AORMS-Works docs/PROJECT-FILE.md,
/// "Annotated drawings"). When the project gets a file or a new one, they move with it: <see cref="Copy"/> (copy and verify), save the project with
/// the new paths, then <see cref="Commit"/> (remove the old copies) or, when the save failed, <see cref="Abandon"/> (remove the new copies). Only files
/// inside the folder being left are ever removed.
/// </summary>
public static class AnnotatedFolder
{
    /// <summary>The folder for a project file's annotated PDFs, or <paramref name="unsavedFolder"/> for a project that has no file yet.</summary>
    public static string For(string? projectPath, string unsavedFolder)
    {
        if (string.IsNullOrWhiteSpace(projectPath)) return unsavedFolder;
        var full = System.IO.Path.GetFullPath(projectPath);
        var dir = System.IO.Path.GetDirectoryName(full) ?? throw new IOException($"{projectPath} has no folder.");
        return System.IO.Path.Combine(dir, System.IO.Path.GetFileNameWithoutExtension(full) + ".assets", "annotated");
    }

    /// <summary>The SHA-256 of a file, upper-case hex (as stored with each entry).</summary>
    public static string Hash(string path)
    {
        using var f = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(f));
    }

    /// <summary>The SHA-256 of a text's UTF-8 bytes, lower-case hex (as <see cref="OdpDrawing.Sha256"/> stores it).</summary>
    public static string HashText(string text) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    /// <summary>
    /// Copy every file to <paramref name="toFolder"/> under its own name and check the copy's hash. A file that is missing or does not match its recorded
    /// hash is skipped and keeps its path. A target that already holds the same bytes is reused; one that holds other bytes gets a numbered name. On an
    /// I/O failure every copy made so far is removed and the exception propagates.
    /// </summary>
    public static AnnotatedMove Copy(IEnumerable<AnnotatedFile> files, string fromFolder, string toFolder)
    {
        var copied = new List<AnnotatedCopy>();
        var skipped = new List<(string, string)>();
        var to = System.IO.Path.GetFullPath(toFolder);
        try
        {
            foreach (var f in files)
            {
                if (string.IsNullOrEmpty(f.Path) || !File.Exists(f.Path)) { skipped.Add((f.Key, "the file is missing")); continue; }
                var source = System.IO.Path.GetFullPath(f.Path);
                if (!string.Equals(Hash(source), f.Sha256, StringComparison.OrdinalIgnoreCase)) { skipped.Add((f.Key, "the file no longer matches its recorded SHA-256")); continue; }
                if (SameFolder(System.IO.Path.GetDirectoryName(source), to)) { copied.Add(new AnnotatedCopy(f.Key, source, source, false)); continue; }
                Directory.CreateDirectory(to);
                var target = Target(to, System.IO.Path.GetFileName(source), f.Sha256, out var reuse);
                if (!reuse)
                {
                    var tmp = target + ".part";
                    File.Copy(source, tmp, overwrite: true);
                    if (!string.Equals(Hash(tmp), f.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        File.Delete(tmp);
                        throw new IOException($"The copy of {System.IO.Path.GetFileName(source)} does not match the original.");
                    }
                    File.Move(tmp, target);
                }
                copied.Add(new AnnotatedCopy(f.Key, source, target, !reuse));
            }
        }
        catch
        {
            Abandon(new AnnotatedMove(fromFolder, toFolder, copied, skipped));
            throw;
        }
        return new AnnotatedMove(fromFolder, toFolder, copied, skipped);
    }

    /// <summary>
    /// The save that holds the new paths committed: remove each copied source that lies inside the folder being left, then that folder (and its
    /// <c>.assets</c> parent) when empty. A file that cannot be removed is left; the names of those are returned.
    /// </summary>
    public static IReadOnlyList<string> Commit(AnnotatedMove move)
    {
        var left = new List<string>();
        var from = System.IO.Path.GetFullPath(move.FromFolder);
        foreach (var c in move.Copied)
        {
            if (c.From == c.To || !SameFolder(System.IO.Path.GetDirectoryName(c.From), from)) continue;
            try { File.Delete(c.From); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { left.Add(c.From); }
        }
        RemoveIfEmpty(from);
        if (System.IO.Path.GetDirectoryName(from) is { } parent && parent.EndsWith(".assets", StringComparison.OrdinalIgnoreCase)) RemoveIfEmpty(parent);
        return left;
    }

    /// <summary>The save failed: remove the copies this move made (never a reused file or a source).</summary>
    public static void Abandon(AnnotatedMove move)
    {
        foreach (var c in move.Copied.Where(c => c.Created))
        {
            try { File.Delete(c.To); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        RemoveIfEmpty(System.IO.Path.GetFullPath(move.ToFolder));
    }

    static string Target(string folder, string name, string sha, out bool reuse)
    {
        var stem = System.IO.Path.GetFileNameWithoutExtension(name);
        var ext = System.IO.Path.GetExtension(name);
        for (var n = 1; n < 1000; n++)
        {
            var candidate = System.IO.Path.Combine(folder, n == 1 ? name : $"{stem} ({n}){ext}");
            if (!File.Exists(candidate)) { reuse = false; return candidate; }
            if (string.Equals(Hash(candidate), sha, StringComparison.OrdinalIgnoreCase)) { reuse = true; return candidate; }
        }
        throw new IOException($"No free name for {name} in {folder}.");
    }

    static bool SameFolder(string? a, string b) =>
        a is not null && string.Equals(System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(a)), System.IO.Path.TrimEndingDirectorySeparator(b),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    static void RemoveIfEmpty(string folder)
    {
        try { if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
