// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Office.Shared;
using Xunit;

namespace Office.Shared.Tests;

/// <summary>
/// AORMS-Works docs/IMPLEMENTATION.md, task 2.7: a save finds a project record another program changed since it was read, and writes nothing unless told
/// to overwrite (MynaOps docs/PROJECT-FILE.md, "Competing writer").
/// </summary>
[Collection("ops-first")]
public sealed class ContentionTests : OpsFirstTestBase
{
    static readonly StoreDetails Details = new("P", "", "", "", "", "Project Manager");
    static readonly Func<string, OpenElsewhereResult> NobodyHasIt = _ => OpenElsewhereResult.No;

    /// <summary>A project whose record this window read: the file and the base it holds.</summary>
    (string Path, ProjectDocBase Base) Opened(string doc = "{\"name\":\"read\"}")
    {
        var path = Project();
        using var odp = OdpFile.Open(path);
        odp.SetProjectDoc(doc);
        return (path, ProjectDocBase.Of(odp));
    }

    static string? Doc(string path)
    {
        SqliteConnection.ClearAllPools();
        using var odp = OdpFile.Open(path);
        return odp.ProjectDoc();
    }

    [Fact]
    public void A_record_another_mynaops_saved_meanwhile_is_not_overwritten()
    {
        var (path, mine) = Opened();
        long theirs;
        using (var other = OdpFile.Open(path)) theirs = other.SetProjectDoc("{\"name\":\"theirs\"}");     // a second MynaOps saves

        using var odp = OdpFile.Open(path);
        var before = odp.Revision();
        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSave.Commit(odp, "{\"name\":\"mine\"}", Details, Array.Empty<StoreLevel>(), mine));

        Assert.Equal(SavePart.Conflict, ex.Part);
        Assert.Equal(theirs, ex.Competing!.Revision);
        Assert.Equal("mynaops", ex.Competing.App);
        Assert.NotNull(ex.Competing.Time);
        Assert.Contains("another AORMS-Works or MynaOps window", ex.Message);
        Assert.Contains($"revision {theirs}", ex.Message);
        Assert.Equal(before, odp.Revision());
        Assert.Equal("{\"name\":\"theirs\"}", odp.ProjectDoc());
    }

    [Fact]
    public void Overwrite_writes_and_gives_the_new_base()
    {
        var (path, mine) = Opened();
        using (var other = OdpFile.Open(path)) other.SetProjectDoc("{\"name\":\"theirs\"}");

        using var odp = OdpFile.Open(path);
        var saved = ProjectSave.Commit(odp, "{\"name\":\"mine\"}", Details, Array.Empty<StoreLevel>(), mine, overwrite: true);

        Assert.Equal("{\"name\":\"mine\"}", odp.ProjectDoc());
        Assert.Equal(ProjectDocBase.Of(odp), saved.Base);
        // the next save from the new base is no conflict
        ProjectSave.Commit(odp, "{\"name\":\"mine 2\"}", Details, Array.Empty<StoreLevel>(), saved.Base);
    }

    [Fact]
    public void Saves_in_a_row_from_their_own_base_never_conflict()
    {
        var (path, b) = Opened();
        using var odp = OdpFile.Open(path);
        for (var i = 0; i < 3; i++) b = ProjectSave.Commit(odp, "{\"n\":" + i + "}", Details, Array.Empty<StoreLevel>(), b).Base;
        Assert.Equal("{\"n\":2}", odp.ProjectDoc());
    }

    [Fact]
    public void Mynacad_writing_the_drawing_and_take_off_is_not_a_conflict()
    {
        var (path, mine) = Opened();
        using (var cad = OdpFile.Open(path))
        {
            cad.SetDrawing("a.dxf", "dxf", System.Text.Encoding.UTF8.GetBytes("changed"));
            cad.SetTakeoffRow(0, 3, 9, "{\"n\":9}");
        }
        using var odp = OdpFile.Open(path);
        ProjectSave.Commit(odp, "{\"name\":\"mine\"}", Details, Array.Empty<StoreLevel>(), mine);
        Assert.Equal("{\"name\":\"mine\"}", odp.ProjectDoc());
    }

    [Fact]
    public void The_same_record_written_again_is_not_a_conflict()
    {
        var (path, mine) = Opened();
        using (var other = OdpFile.Open(path)) other.SetProjectDoc("{\"name\":\"read\"}");    // same bytes: nothing of theirs would be lost
        using var odp = OdpFile.Open(path);
        ProjectSave.Commit(odp, "{\"name\":\"mine\"}", Details, Array.Empty<StoreLevel>(), mine);
    }

    [Fact]
    public void A_legacy_writer_that_logs_no_change_is_caught_by_the_record_itself()
    {
        var (path, mine) = Opened();
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "UPDATE project_doc SET json = '{\"name\":\"legacy\"}' WHERE id = 1";       // no revision, no change row, no sync.last
            cmd.ExecuteNonQuery();
        }
        using var odp = OdpFile.Open(path);
        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSave.Commit(odp, "{\"name\":\"mine\"}", Details, Array.Empty<StoreLevel>(), mine));
        Assert.Equal(SavePart.Conflict, ex.Part);
        Assert.Null(ex.Competing!.App);                                                     // sync.last is not that writer's: no name is guessed
        Assert.Contains("another program", ex.Message);
        Assert.Equal("{\"name\":\"legacy\"}", odp.ProjectDoc());
    }

    [Fact]
    public void The_writer_is_named_only_when_it_wrote_the_latest_revision()
    {
        var (path, mine) = Opened();
        long theirs;
        using (var other = OdpFile.Open(path)) theirs = other.SetProjectDoc("{\"name\":\"theirs\"}");
        using (var cad = OdpFile.Open(path)) cad.SetTakeoffRow(0, 3, 9, "{}");              // a later revision by someone else
        using var odp = OdpFile.Open(path);
        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSave.Commit(odp, "{}", Details, Array.Empty<StoreLevel>(), mine));
        Assert.Equal(theirs, ex.Competing!.Revision);
        Assert.Null(ex.Competing.App);
    }

    [Fact]
    public void A_record_added_to_a_file_that_had_none_is_a_conflict()
    {
        var path = Project();                                 // MynaCAD made it: no record yet
        ProjectDocBase mine;
        using (var odp = OdpFile.Open(path)) mine = ProjectDocBase.Of(odp);
        Assert.Equal("", mine.Sha256);
        using (var other = OdpFile.Open(path)) other.SetProjectDoc("{\"name\":\"first elsewhere\"}");
        using var again = OdpFile.Open(path);
        Assert.Equal(SavePart.Conflict, Assert.Throws<ProjectSaveException>(() => ProjectSave.Commit(again, "{}", Details, Array.Empty<StoreLevel>(), mine)).Part);
    }

    [Fact]
    public void Save_as_from_a_stale_record_is_refused_and_with_overwrite_leaves_the_original_their_changes()
    {
        var (path, mine) = Opened();
        using (var other = OdpFile.Open(path)) other.SetProjectDoc("{\"name\":\"theirs\"}");
        var target = Path.Combine(Dir, "Mine.acly");

        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSaveAs.Run(path, target, "{\"name\":\"mine\"}", Details, Array.Empty<StoreLevel>(), NobodyHasIt, expected: mine));
        Assert.Equal(SavePart.Conflict, ex.Part);
        Assert.False(File.Exists(target));
        Assert.Empty(Directory.GetFiles(Dir, "*saveas-tmp*"));

        var r = ProjectSaveAs.Run(path, target, "{\"name\":\"mine\"}", Details, Array.Empty<StoreLevel>(), NobodyHasIt, expected: mine, overwrite: true);
        Assert.Equal("{\"name\":\"mine\"}", Doc(target));
        Assert.Equal("{\"name\":\"theirs\"}", Doc(path));     // "save mine as a new file": theirs stay in the original
        Assert.Equal(ProjectDocBase.HashOf("{\"name\":\"mine\"}"), r.Saved.Base.Sha256);
    }

    [Fact]
    public void A_standalone_process_saving_meanwhile_is_found()
    {
        var (path, mine) = Opened();
        var ready = Path.Combine(Dir, "ready");
        var psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet") { UseShellExecute = false, RedirectStandardError = true };
        foreach (var a in new[] { Path.Combine(AppContext.BaseDirectory, "Office.Shared.CrashChild.dll"), "write-doc", ready, path, "{\"name\":\"standalone\"}" })
            psi.ArgumentList.Add(a);
        using (var p = Process.Start(psi)!)
        {
            Assert.True(p.WaitForExit(60_000));
            Assert.True(p.ExitCode == 0, p.StandardError.ReadToEnd());
        }

        using var odp = OdpFile.Open(path);
        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSave.Commit(odp, "{\"name\":\"mine\"}", Details, Array.Empty<StoreLevel>(), mine));
        Assert.Equal(SavePart.Conflict, ex.Part);
        Assert.Equal("{\"name\":\"standalone\"}", odp.ProjectDoc());
    }
}
