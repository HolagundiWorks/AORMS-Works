// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Office.Shared;
using Xunit;

namespace Office.Shared.Tests;

/// <summary>Annotated PDFs move with the project: copy and verify, then remove the old copies, or roll back (AORMS-Works docs/PROJECT-FILE.md).</summary>
public sealed class AnnotatedFolderTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "annotated-" + Guid.NewGuid().ToString("N"));

    public AnnotatedFolderTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    AnnotatedFile Pdf(string folder, string name, string text, string key)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        File.WriteAllText(path, text);
        return new AnnotatedFile(key, path, AnnotatedFolder.Hash(path));
    }

    [Fact]
    public void The_folder_is_beside_the_project_file_or_the_unsaved_folder()
    {
        var unsaved = Path.Combine(_dir, "app", "annotated");
        Assert.Equal(unsaved, AnnotatedFolder.For(null, unsaved));
        Assert.Equal(Path.Combine(_dir, "House.assets", "annotated"), AnnotatedFolder.For(Path.Combine(_dir, "House.acly"), unsaved));
    }

    [Fact]
    public void A_move_copies_and_verifies_then_commit_removes_the_old_copies_and_empty_folders()
    {
        var from = AnnotatedFolder.For(Path.Combine(_dir, "Old.acly"), "");
        var to = AnnotatedFolder.For(Path.Combine(_dir, "New.acly"), "");
        var a = Pdf(from, "Ground-1234.pdf", "ground", "d1");
        var b = Pdf(from, "First-5678.pdf", "first", "d2");

        var move = AnnotatedFolder.Copy(new[] { a, b }, from, to);

        Assert.Equal(2, move.Copied.Count);
        Assert.Empty(move.Skipped);
        Assert.Equal(Path.Combine(to, "Ground-1234.pdf"), move.NewPath("d1"));
        Assert.Equal(a.Sha256, AnnotatedFolder.Hash(move.NewPath("d1")!));
        Assert.True(File.Exists(a.Path));                         // nothing removed before the save
        Assert.Empty(Directory.GetFiles(to, "*.part"));

        Assert.Empty(AnnotatedFolder.Commit(move));
        Assert.False(File.Exists(a.Path));
        Assert.False(Directory.Exists(from));
        Assert.False(Directory.Exists(Path.Combine(_dir, "Old.assets")));
        Assert.True(File.Exists(move.NewPath("d2")));
    }

    [Fact]
    public void Abandon_after_a_failed_save_removes_the_copies_and_keeps_the_originals()
    {
        var from = Path.Combine(_dir, "app", "annotated");
        var to = AnnotatedFolder.For(Path.Combine(_dir, "New.acly"), "");
        var a = Pdf(from, "Ground.pdf", "ground", "d1");

        var move = AnnotatedFolder.Copy(new[] { a }, from, to);
        AnnotatedFolder.Abandon(move);

        Assert.True(File.Exists(a.Path));
        Assert.False(File.Exists(Path.Combine(to, "Ground.pdf")));
        Assert.False(Directory.Exists(to));
    }

    [Fact]
    public void A_missing_or_changed_file_is_skipped_and_keeps_its_path()
    {
        var from = AnnotatedFolder.For(Path.Combine(_dir, "Old.acly"), "");
        var to = AnnotatedFolder.For(Path.Combine(_dir, "New.acly"), "");
        var changed = Pdf(from, "Changed.pdf", "as recorded", "d1");
        File.WriteAllText(changed.Path, "edited since");
        var missing = new AnnotatedFile("d2", Path.Combine(from, "Gone.pdf"), "00");

        var move = AnnotatedFolder.Copy(new[] { changed, missing }, from, to);
        AnnotatedFolder.Commit(move);

        Assert.Empty(move.Copied);
        Assert.Equal(new[] { "d1", "d2" }, move.Skipped.Select(s => s.Key).ToArray());
        Assert.Null(move.NewPath("d1"));
        Assert.True(File.Exists(changed.Path));                  // a skipped file is never removed
    }

    [Fact]
    public void A_file_outside_the_folder_being_left_is_copied_but_never_removed()
    {
        var from = AnnotatedFolder.For(Path.Combine(_dir, "Old.acly"), "");
        var to = AnnotatedFolder.For(Path.Combine(_dir, "New.acly"), "");
        var elsewhere = Pdf(Path.Combine(_dir, "Documents"), "Mine.pdf", "user's own", "d1");

        var move = AnnotatedFolder.Copy(new[] { elsewhere }, from, to);
        AnnotatedFolder.Commit(move);

        Assert.True(File.Exists(elsewhere.Path));
        Assert.True(File.Exists(move.NewPath("d1")));
    }

    [Fact]
    public void A_target_with_other_bytes_gets_a_new_name_and_one_with_the_same_bytes_is_reused()
    {
        var from = Path.Combine(_dir, "app", "annotated");
        var to = AnnotatedFolder.For(Path.Combine(_dir, "New.acly"), "");
        var a = Pdf(from, "Ground.pdf", "ground", "d1");
        var b = Pdf(Path.Combine(_dir, "app2"), "First.pdf", "first", "d2");
        Pdf(to, "Ground.pdf", "something else", "x");
        Pdf(to, "First.pdf", "first", "y");

        var move = AnnotatedFolder.Copy(new[] { a, b }, from, to);

        Assert.Equal(Path.Combine(to, "Ground (2).pdf"), move.NewPath("d1"));
        Assert.Equal(Path.Combine(to, "First.pdf"), move.NewPath("d2"));
        AnnotatedFolder.Abandon(move);
        Assert.True(File.Exists(Path.Combine(to, "First.pdf")));  // reused, so not removed by a rollback
        Assert.True(File.Exists(Path.Combine(to, "Ground.pdf")));
        Assert.False(File.Exists(Path.Combine(to, "Ground (2).pdf")));
    }

    [Fact]
    public void A_file_already_in_the_target_folder_stays_put()
    {
        var folder = AnnotatedFolder.For(Path.Combine(_dir, "House.acly"), "");
        var a = Pdf(folder, "Ground.pdf", "ground", "d1");
        var move = AnnotatedFolder.Copy(new[] { a }, folder, folder);
        AnnotatedFolder.Commit(move);
        Assert.Equal(a.Path, move.NewPath("d1"));
        Assert.True(File.Exists(a.Path));
    }
}
