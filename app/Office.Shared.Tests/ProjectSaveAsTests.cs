// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Microsoft.Data.Sqlite;
using Office.Shared;
using Xunit;

namespace Office.Shared.Tests;

/// <summary>File &gt; Save as: copy, write, check, then take the name; the project ID stays (AORMS-Works docs/PROJECT-FILE.md).</summary>
[Collection("ops-first")]
public sealed class ProjectSaveAsTests : OpsFirstTestBase
{
    static readonly Func<string, OpenElsewhereResult> NobodyHasIt = _ => OpenElsewhereResult.No;

    NewProjectRequest Req() => new()
    {
        Folder = Dir, FileName = "P", Basements = 0, UpperFloors = 1, Terrace = false, FloorHeightMm = 3000,
        Project = new ConfigProject { Title = "P", Persona = "Project Manager" },
    };

    static StoreDetails Details(string name = "P") => new(name, "Client", "Hospet", "Addr", "Sum", "Contractor");

    static List<StoreLevel> Levels(string path)
    {
        using var odp = OdpFile.Open(path);
        return ProjectConfig.Read(odp).Read.Config.Levels!.Items.Where(i => i.ElevationMm >= 0)
            .Select(i => new StoreLevel(i.Name, i.HeightMm, i.SlabMm ?? 150, i.BeamMm ?? 450, i.Cid)).ToList();
    }

    /// <summary>A configured project with what AORMS-Works drafting would have written: a drawing, take-off, an annotated PDF asset and a history row.</summary>
    string Source()
    {
        var made = NewProjectBuilder.Create(Req());
        using (var odp = OdpFile.Open(made.Path))
        {
            odp.SetDrawing("a.dxf", "dxf", System.Text.Encoding.UTF8.GetBytes("0\nEOF\n"));
            for (uint i = 0; i < 4; i++) odp.SetTakeoffRow(0, 3, i, "{\"n\":" + i + "}");
            odp.SetProjectDoc("{\"name\":\"before\"}");
        }
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = made.Path, Pooling = false }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT INTO asset (id, slot, name, mime, sha256, bytes) VALUES ('annotated-0', 0, 'a.pdf', 'application/pdf', 'x', x'25504446');" +
                          "INSERT INTO history (created, label, bytes) VALUES ('2026-11-29T00:00:00Z', 'm', x'00');" +
                          "INSERT INTO detail (id, drawing, handle, kind, block, params, layer, label) VALUES ('d1', 'a.dxf', '1F', 'beams', 'B', '{}', 'L', 'B1');";
        cmd.ExecuteNonQuery();
        return made.Path;
    }

    static long Count(string path, string table)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = $"SELECT count(*) FROM {table}";
        return (long)cmd.ExecuteScalar()!;
    }

    static string[] Leftovers(string folder) => Directory.GetFiles(folder, "*saveas-tmp*");

    [Fact]
    public void Save_as_carries_everything_keeps_the_project_id_and_leaves_the_original_as_it_was()
    {
        var src = Source();
        OdpMeta before;
        using (var odp = OdpFile.Open(src)) before = odp.Meta();
        var target = Path.Combine(Dir, "Moved", "House 2.acly");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        var r = ProjectSaveAs.Run(src, target, "{\"name\":\"after\"}", Details("Renamed"), Levels(src), NobodyHasIt);

        Assert.Equal(target, r.Path);
        Assert.Null(r.ReplacedBackup);
        using (var copy = OdpFile.Open(target))
        {
            var m = copy.Meta();
            Assert.Equal(before.ProjectId, m.ProjectId);
            Assert.Equal(before.Revision + 1, m.Revision);              // the original's revisions plus the one save
            Assert.Equal("{\"name\":\"after\"}", copy.ProjectDoc());
            Assert.Equal("Renamed", ProjectConfig.Read(copy).Read.Config.Project!.Title);
            Assert.Equal(new[] { "a.dxf" }, copy.DrawingNames());
            Assert.Equal(4, copy.TakeoffRows(0).Count);
            Assert.NotNull(copy.Asset("annotated-0"));
            Assert.Single(copy.Details());
        }
        Assert.Equal(1, Count(target, "history"));
        using (var orig = OdpFile.Open(src))
        {
            Assert.Equal(before.Revision, orig.Revision());
            Assert.Equal("{\"name\":\"before\"}", orig.ProjectDoc());
        }
        Assert.Empty(Leftovers(Path.GetDirectoryName(target)!));
        Assert.False(File.Exists(target + "-wal") && new FileInfo(target + "-wal").Length > 0);
    }

    [Fact]
    public void A_copy_that_does_not_check_out_replaces_nothing_and_is_removed()
    {
        var src = Source();
        var target = Path.Combine(Dir, "Copy.acly");

        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSaveAs.Run(src, target, "{\"name\":\"after\"}", Details(), Levels(src), NobodyHasIt,
            afterWrite: tmp =>
            {
                using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = tmp, Pooling = false }.ToString());
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = "DELETE FROM takeoff_row WHERE n = 0";      // a row lost on the way
                cmd.ExecuteNonQuery();
            }));

        Assert.Equal(SavePart.File, ex.Part);
        Assert.Contains("did not check out", ex.Message);
        Assert.Contains("takeoff_row", ex.Message);
        Assert.False(File.Exists(target));
        Assert.Empty(Leftovers(Dir));
        using var orig = OdpFile.Open(src);
        Assert.Equal("{\"name\":\"before\"}", orig.ProjectDoc());
    }

    [Fact]
    public void An_existing_target_is_backed_up_then_replaced()
    {
        var src = Source();
        var target = Path.Combine(Dir, "Other.acly");
        using (var other = OdpFile.Create(target, "Other")) other.SetProjectDoc("{\"name\":\"other\"}");

        var r = ProjectSaveAs.Run(src, target, "{\"name\":\"after\"}", Details(), Levels(src), NobodyHasIt);

        Assert.NotNull(r.ReplacedBackup);
        using (var backup = OdpFile.Open(r.ReplacedBackup!)) Assert.Equal("{\"name\":\"other\"}", backup.ProjectDoc());
        Assert.Contains("before-save-as", Path.GetFileName(r.ReplacedBackup));
        using var now = OdpFile.Open(target);
        Assert.Equal("{\"name\":\"after\"}", now.ProjectDoc());
    }

    [Fact]
    public void An_existing_target_open_elsewhere_is_refused_and_untouched()
    {
        var src = Source();
        var target = Path.Combine(Dir, "Other.acly");
        using (var other = OdpFile.Create(target, "Other")) other.SetProjectDoc("{\"name\":\"other\"}");

        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSaveAs.Run(src, target, "{}", Details(), Levels(src), _ => new OpenElsewhereResult(true, "AORMS-Works drafting")));

        Assert.Equal(SavePart.File, ex.Part);
        Assert.Contains("open in AORMS-Works drafting", ex.Message);
        using var still = OdpFile.Open(target);
        Assert.Equal("{\"name\":\"other\"}", still.ProjectDoc());
        Assert.Empty(Leftovers(Dir));
    }

    [Fact]
    public void Save_as_is_refused_while_cad_has_the_project()
    {
        var src = Source();
        using var cad = FakeCad(src);                     // a AORMS-Works drafting in another process
        var target = Path.Combine(Dir, "Copy.acly");

        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSaveAs.Run(src, target, "{}", Details(), Levels(src), NobodyHasIt));

        Assert.Contains("AORMS-Works drafting has this project open", ex.Message);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public void The_drafting_view_in_this_process_holding_the_cad_lease_is_not_a_running_drafting_program()
    {
        var src = Source();
        using var mine = ProjectLease.TryAcquire(src, ProjectLease.AppCad);   // the shell's own drafting view
        Assert.NotNull(mine);
        var target = Path.Combine(Dir, "Copy.acly");
        ProjectSaveAs.Run(src, target, "{}", Details(), Levels(src), NobodyHasIt);
        Assert.True(File.Exists(target));
    }

    [Fact]
    public void Save_as_to_the_same_file_is_refused()
    {
        var src = Source();
        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSaveAs.Run(src, src, "{}", Details(), Levels(src), NobodyHasIt));
        Assert.Contains("different file name", ex.Message);
    }

    [Fact]
    public void An_invalid_configuration_fails_before_anything_takes_the_name()
    {
        var src = Source();
        var target = Path.Combine(Dir, "Copy.acly");
        var twins = new[] { new StoreLevel("Ground Floor", 3000, 150, 450), new StoreLevel("ground floor", 3000, 150, 450) };

        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSaveAs.Run(src, target, "{}", Details(), twins, NobodyHasIt));

        Assert.Equal(SavePart.Configuration, ex.Part);
        Assert.False(File.Exists(target));
        Assert.Empty(Leftovers(Dir));
    }

    [Fact]
    public void A_file_cad_wrote_saves_as_with_every_table_intact()
    {
        foreach (var fixture in new[] { "small.acly", "details.acly" })
        {
            var src = Path.Combine(Dir, fixture);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture), src);
            var target = Path.Combine(Dir, "As " + fixture);

            var r = ProjectSaveAs.Run(src, target, "{\"name\":\"after\"}", Details(), Array.Empty<StoreLevel>(), NobodyHasIt);

            using var a = OdpFile.Open(src);
            using var b = OdpFile.Open(target);
            Assert.Equal(a.Meta().ProjectId, b.Meta().ProjectId);
            Assert.Equal(a.DrawingNames(), b.DrawingNames());
            foreach (var name in a.DrawingNames()) Assert.Equal(a.Drawing(name)!.Sha256, b.Drawing(name)!.Sha256);
            Assert.Equal(a.TakeoffHeaders().Count, b.TakeoffHeaders().Count);
            Assert.Equal(a.AssetIds(), b.AssetIds());
            Assert.Equal(a.Details().Count, b.Details().Count);
            Assert.Equal("{\"name\":\"after\"}", b.ProjectDoc());
            Assert.Equal(a.Revision() + 1, r.Saved.Revision);
        }
    }
}
