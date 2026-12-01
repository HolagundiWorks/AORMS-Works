// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Office.Shared;
using Xunit;

namespace Office.Shared.Tests;

/// <summary>
/// AORMS-Works docs/IMPLEMENTATION.md, task 2.6: a save that is killed, or meets a full disk, leaves the last good project. A real process
/// (<c>Office.Shared.CrashChild</c>) is killed at each point; the file is then reopened and compared.
/// </summary>
[Collection("ops-first")]
public sealed class FailureInjectionTests : OpsFirstTestBase
{
    static readonly Func<string, OpenElsewhereResult> NobodyHasIt = _ => OpenElsewhereResult.No;

    /// <summary>What a reader sees of a project file: the facts compared before and after a failure.</summary>
    sealed record State(long Revision, string ProjectId, string? Doc, string DrawingSha, int TakeoffRows, string Assets);

    static State Read(string path)
    {
        SqliteConnection.ClearAllPools();
        using var odp = OdpFile.Open(path);
        var m = odp.Meta();
        var sha = odp.DrawingNames().FirstOrDefault() is { } n ? odp.Drawing(n)!.Sha256 : "";
        var state = new State(m.Revision, m.ProjectId, odp.ProjectDoc(), sha, odp.TakeoffRows(0).Count, string.Join(",", odp.AssetIds()));
        Assert.Empty(ProjectDatabase.IntegrityCheck(path));
        return state;
    }

    string Good()
    {
        var path = Project("House.acly", drawing: "drawing v1");
        using (var odp = OdpFile.Open(path)) odp.SetProjectDoc("{\"name\":\"good\"}");
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT INTO asset (id, slot, name, mime, sha256, bytes) VALUES ('annotated-0', 0, 'a.pdf', 'application/pdf', 'x', x'25504446')";
        cmd.ExecuteNonQuery();
        return path;
    }

    /// <summary>Start the child in <paramref name="mode"/>, wait until it is at its point, and kill it.</summary>
    void KillAt(string mode, params string[] args)
    {
        var ready = Path.Combine(Dir, "ready-" + Guid.NewGuid().ToString("N"));
        var psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true,
        };
        psi.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Office.Shared.CrashChild.dll"));
        psi.ArgumentList.Add(mode);
        psi.ArgumentList.Add(ready);
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        while (!File.Exists(ready))
        {
            if (p.HasExited) Assert.Fail($"the child ended before its point ({p.ExitCode}): {p.StandardError.ReadToEnd()}");
            if (DateTime.UtcNow > until) { p.Kill(true); Assert.Fail("the child did not reach its point"); }
            Thread.Sleep(20);
        }
        if (!p.HasExited) p.Kill(entireProcessTree: true);
        Assert.True(p.WaitForExit(30_000));
    }

    [Fact]
    public void Killed_inside_a_mynaops_save_the_file_is_the_last_good_one()
    {
        var path = Good();
        var before = Read(path);

        KillAt("ops-save", path);

        Assert.Equal(before, Read(path));
        // and it can be saved again at once
        using var odp = OdpFile.Open(path);
        Assert.Equal(before.Revision + 1, ProjectSave.Commit(odp, "{\"name\":\"retried\"}", new("P", "", "", "", "", "Project Manager"), Array.Empty<StoreLevel>()).Revision);
    }

    [Fact]
    public void Killed_between_the_drawing_commit_and_the_mynaops_save_the_drawing_stays_and_the_record_is_the_old_one()
    {
        var path = Good();
        var before = Read(path);

        KillAt("drawing-then-ops-save", path, "drawing v2");

        var after = Read(path);
        Assert.Equal(before.Revision + 1, after.Revision);                  // the drawing's revision only
        Assert.Equal(AnnotatedFolder.HashText("drawing v2"), after.DrawingSha);
        Assert.Equal(before.Doc, after.Doc);                                 // the estimate is as last saved: the unsaved one is not half in
        Assert.Equal(before.TakeoffRows, after.TakeoffRows);
        Assert.Equal(before.Assets, after.Assets);
        Assert.Equal(before.ProjectId, after.ProjectId);
    }

    [Fact]
    public void Killed_inside_save_as_neither_file_changes_and_the_next_save_as_cleans_up()
    {
        var path = Good();
        var before = Read(path);
        var target = Path.Combine(Dir, "Copy.acly");

        KillAt("save-as", path, target);

        Assert.False(File.Exists(target));
        Assert.Equal(before, Read(path));
        Assert.NotEmpty(Directory.GetFiles(Dir, ".Copy.*.saveas-tmp*"));     // a killed process cannot clean up after itself
        var r = ProjectSaveAs.Run(path, target, "{\"name\":\"copy\"}", new("P", "", "", "", "", "Project Manager"), Array.Empty<StoreLevel>(), NobodyHasIt);
        Assert.Empty(Directory.GetFiles(Dir, ".Copy.*.saveas-tmp*"));        // the leftover of the dead process is removed
        Assert.Equal(before.DrawingSha, Read(r.Path).DrawingSha);
    }

    [Fact]
    public void Killed_inside_a_first_save_over_an_existing_file_that_file_is_whole()
    {
        var target = Good();
        var before = Read(target);

        KillAt("first-save", target);

        Assert.Equal(before, Read(target));
        Assert.False(Directory.Exists(ProjectDatabase.BackupFolder(target)) && Directory.GetFiles(ProjectDatabase.BackupFolder(target)).Length > 0);
    }

    [Fact]
    public void A_file_left_with_its_log_by_a_killed_writer_is_replaced_without_losing_what_the_log_held()
    {
        var target = Good();
        KillAt("leave-wal", target, "{\"name\":\"only in the log\"}");
        Assert.True(File.Exists(target + "-wal") && new FileInfo(target + "-wal").Length > 0, "the killed writer left its log");

        var r = ProjectFirstSave.Write(target, "New", "{\"name\":\"new\"}", NobodyHasIt);

        Assert.Equal("{\"name\":\"only in the log\"}", Read(r.ReplacedBackup!).Doc);   // what was committed in the log is in the backup
        Assert.Equal("{\"name\":\"new\"}", Read(target).Doc);
    }

    [Fact]
    public void Killed_just_before_the_rename_over_a_file_with_a_log_that_file_keeps_what_its_log_held()
    {
        var target = Good();
        KillAt("leave-wal", target, "{\"name\":\"only in the log\"}");
        Assert.True(File.Exists(target + "-wal") && new FileInfo(target + "-wal").Length > 0, "the killed writer left its log");

        KillAt("first-save-before-rename", target);

        // the log was folded into the file before it was removed, so the name still holds the whole old project
        Assert.Equal("{\"name\":\"only in the log\"}", Read(target).Doc);
    }

    [Fact]
    public void A_full_disk_fails_the_save_whole_and_a_retry_after_space_is_freed_succeeds()
    {
        var path = Good();
        var before = Read(path);
        var big = "{\"name\":\"big\",\"pad\":\"" + new string('x', 512 * 1024) + "\"}";
        var details = new StoreDetails("P", "", "", "", "", "Project Manager");

        using (var odp = OdpFile.Open(path))
        {
            odp.LimitPagesForTest(4);
            var ex = Assert.Throws<ProjectSaveException>(() => ProjectSave.Commit(odp, big, details, Array.Empty<StoreLevel>()));
            Assert.Equal(SavePart.File, ex.Part);
            Assert.Contains("disk is full", ex.Message);
        }
        Assert.Equal(before, Read(path));

        using (var odp = OdpFile.Open(path))                                  // a new connection: the limit is gone, as after freeing space
            Assert.Equal(before.Revision + 1, ProjectSave.Commit(odp, big, details, Array.Empty<StoreLevel>()).Revision);
        Assert.Equal(big, Read(path).Doc);
    }
}
