// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Office.Shared;
using Xunit;

namespace Office.Shared.Tests;

/// <summary>Save writes the project document and the configuration in one revision, or nothing (docs/PROJECT-FILE.md, "Save").</summary>
[Collection("ops-first")]
public sealed class ProjectSaveTests : OpsFirstTestBase
{
    NewProjectRequest Req() => new()
    {
        Folder = Dir, FileName = "P", Basements = 1, UpperFloors = 2, Terrace = false, FloorHeightMm = 3000,
        Project = new ConfigProject { Title = "P", Persona = "Project Manager" },
    };

    static StoreDetails Details(string name = "P") => new(name, "Client", "Hospet", "Addr", "Sum", "Contractor");

    static List<StoreLevel> Levels(OdpFile odp) => ProjectConfig.Read(odp).Read.Config.Levels!.Items.Where(i => i.ElevationMm >= 0)
        .Select(i => new StoreLevel(i.Name, i.HeightMm, i.SlabMm ?? 150, i.BeamMm ?? 450, i.Cid)).ToList();

    [Fact]
    public void The_document_and_the_configuration_are_one_revision()
    {
        var made = NewProjectBuilder.Create(Req());
        using var odp = OdpFile.Open(made.Path);
        var before = odp.Revision();
        var levels = Levels(odp);
        levels.Add(new StoreLevel("Third Floor", 3000, 150, 450));

        var saved = ProjectSave.Commit(odp, "{\"name\":\"Renamed\"}", Details("Renamed"), levels);

        Assert.Equal(before + 1, saved.Revision);
        Assert.Equal(saved.Revision, odp.Revision());
        Assert.Equal(saved.Revision, saved.Config!.Revision);
        Assert.Contains("rev", saved.Config.Changed);
        Assert.Equal("{\"name\":\"Renamed\"}", odp.ProjectDoc());
        var cfg = ProjectConfig.Read(odp).Read.Config;
        Assert.Equal("Renamed", cfg.Project!.Title);
        Assert.Contains(saved.Levels, i => i.Name == "Third Floor" && i.Cid > 0);
        // every change row of the save carries the one revision: the document and the configuration keys
        var changes = odp.ChangesSince(before);
        Assert.All(changes, c => Assert.Equal(saved.Revision, c.Revision));
        Assert.Contains(changes, c => c.Table == "project_doc");
        Assert.Contains(changes, c => c.Table == "meta" && c.Key == "config.rev");
    }

    [Fact]
    public void An_invalid_configuration_writes_nothing_not_even_the_document()
    {
        var made = NewProjectBuilder.Create(Req());
        using var odp = OdpFile.Open(made.Path);
        odp.SetProjectDoc("{\"name\":\"old\"}");
        var before = odp.Revision();
        var configBefore = ProjectConfig.Read(odp).Read.Config.ToTexts();
        var twins = new[] { new StoreLevel("Ground Floor", 3000, 150, 450), new StoreLevel("ground floor", 3000, 150, 450) };

        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSave.Commit(odp, "{\"name\":\"new\"}", Details(), twins));
        Assert.Equal(SavePart.Configuration, ex.Part);
        Assert.StartsWith("Nothing was saved", ex.Message);

        Assert.Equal(before, odp.Revision());
        Assert.Equal("{\"name\":\"old\"}", odp.ProjectDoc());
        Assert.Equal(configBefore, ProjectConfig.Read(odp).Read.Config.ToTexts());
        Assert.Empty(odp.ChangesSince(before));
        // the file is still writable afterwards: no transaction was left open
        Assert.Equal(before + 1, ProjectSave.Commit(odp, "{\"name\":\"new\"}", Details(), Levels(odp)).Revision);
    }

    [Fact]
    public void A_failure_after_the_document_is_written_rolls_the_document_back()
    {
        var path = Project();
        using var odp = OdpFile.Open(path);
        odp.SetProjectDoc("{\"v\":1}");
        var before = odp.Revision();

        Assert.Throws<IOException>(() => odp.Batch(() =>
        {
            odp.SetProjectDoc("{\"v\":2}");
            throw new IOException("injected after the document");
        }));

        Assert.Equal(before, odp.Revision());
        Assert.Equal("{\"v\":1}", odp.ProjectDoc());
        Assert.Empty(odp.ChangesSince(before));
        // a second connection sees the same: nothing was committed
        using var other = OdpFile.Open(path);
        Assert.Equal("{\"v\":1}", other.ProjectDoc());
    }

    [Fact]
    public void A_file_without_configuration_gets_the_document_only()
    {
        var path = Project();
        using var odp = OdpFile.Open(path);
        var before = odp.Revision();

        var saved = ProjectSave.Commit(odp, "{\"name\":\"House\"}", Details(), Array.Empty<StoreLevel>());

        Assert.Null(saved.Config);
        Assert.Empty(saved.Levels);
        Assert.Equal(before + 1, saved.Revision);
        Assert.False(ProjectConfig.Read(odp).Configured);
    }

    [Fact]
    public void A_batch_that_writes_nothing_leaves_the_revision()
    {
        var path = Project();
        using var odp = OdpFile.Open(path);
        var before = odp.Revision();
        Assert.Equal(before, odp.Batch(() => _ = odp.ProjectDoc()));
        Assert.Equal(before, odp.Revision());
    }

    [Fact]
    public void Batches_do_not_nest()
    {
        var path = Project();
        using var odp = OdpFile.Open(path);
        var before = odp.Revision();
        Assert.Throws<InvalidOperationException>(() => odp.Batch(() => odp.Batch(() => odp.SetProjectDoc("{}"))));
        Assert.Equal(before, odp.Revision());
    }

    [Fact]
    public void A_document_that_is_not_json_is_the_document_part()
    {
        var path = Project();
        using var odp = OdpFile.Open(path);
        var before = odp.Revision();
        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSave.Commit(odp, "{not json", Details(), Array.Empty<StoreLevel>()));
        Assert.Equal(SavePart.Document, ex.Part);
        Assert.Equal(before, odp.Revision());
    }

    [Fact]
    public void A_missing_file_is_the_file_part()
    {
        var ex = Assert.Throws<ProjectSaveException>(() => ProjectSave.Commit(Path.Combine(Dir, "gone.acly"), "{}", Details(), Array.Empty<StoreLevel>()));
        Assert.Equal(SavePart.File, ex.Part);
        Assert.Contains("no longer there", ex.Message);
    }

    [Fact]
    public void A_file_another_program_is_writing_is_the_file_part_and_nothing_is_written()
    {
        var path = Project();
        using var holder = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        holder.Open();
        using (var begin = holder.CreateCommand()) { begin.CommandText = "BEGIN IMMEDIATE"; begin.ExecuteNonQuery(); }   // holds the write lock
        long before;
        using (var odp = OdpFile.Open(path))
        {
            before = odp.Revision();
            var ex = Assert.Throws<ProjectSaveException>(() => ProjectSave.Commit(odp, "{}", Details(), Array.Empty<StoreLevel>()));   // waits the 5 s timeout
            Assert.Equal(SavePart.File, ex.Part);
            Assert.Contains("another program", ex.Message);
        }
        using (var rollback = holder.CreateCommand()) { rollback.CommandText = "ROLLBACK"; rollback.ExecuteNonQuery(); }
        using var after = OdpFile.Open(path);
        Assert.Equal(before, after.Revision());
        Assert.Null(after.ProjectDoc());
    }
}
