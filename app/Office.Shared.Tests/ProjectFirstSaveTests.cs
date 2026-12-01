// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Office.Shared;
using Xunit;

namespace Office.Shared.Tests;

/// <summary>A first save never writes into a file that is already there: it is backed up and replaced (AORMS-Works docs/PROJECT-FILE.md, "First save").</summary>
[Collection("ops-first")]
public sealed class ProjectFirstSaveTests : OpsFirstTestBase
{
    static readonly Func<string, OpenElsewhereResult> NobodyHasIt = _ => OpenElsewhereResult.No;

    [Fact]
    public void A_new_name_gets_a_new_project_file()
    {
        var target = Path.Combine(Dir, "New.acly");
        var r = ProjectFirstSave.Write(target, "New", "{\"name\":\"new\"}", NobodyHasIt);
        Assert.Null(r.ReplacedBackup);
        using var odp = OdpFile.Open(target);
        Assert.Equal("{\"name\":\"new\"}", odp.ProjectDoc());
        Assert.Equal(r.Revision, odp.Revision());
        Assert.Empty(odp.DrawingNames());
        Assert.Empty(Directory.GetFiles(Dir, "*new-tmp*"));
    }

    [Fact]
    public void An_existing_project_is_backed_up_and_replaced_never_written_into()
    {
        var target = Project("Other.acly", drawing: "theirs");       // someone else's project with a drawing and take-off
        string otherId;
        using (var other = OdpFile.Open(target)) { other.SetProjectDoc("{\"name\":\"theirs\"}"); otherId = other.Meta().ProjectId; }

        var r = ProjectFirstSave.Write(target, "Mine", "{\"name\":\"mine\"}", NobodyHasIt);

        using (var now = OdpFile.Open(target))
        {
            Assert.Equal("{\"name\":\"mine\"}", now.ProjectDoc());
            Assert.Empty(now.DrawingNames());                        // their drawing did not come with it
            Assert.Empty(now.TakeoffRows(0));
            Assert.NotEqual(otherId, now.Meta().ProjectId);
        }
        Assert.NotNull(r.ReplacedBackup);
        Assert.Contains("before-replace", Path.GetFileName(r.ReplacedBackup));
        using var backup = OdpFile.Open(r.ReplacedBackup!);
        Assert.Equal(otherId, backup.Meta().ProjectId);
        Assert.Equal("{\"name\":\"theirs\"}", backup.ProjectDoc());
        Assert.Equal(new[] { "a.dxf" }, backup.DrawingNames());
    }

    [Fact]
    public void An_existing_file_open_elsewhere_is_refused_and_untouched()
    {
        var target = Project("Other.acly");
        var ex = Assert.Throws<ProjectSaveException>(() => ProjectFirstSave.Write(target, "Mine", "{}", _ => new OpenElsewhereResult(true, "AORMS-Works drafting")));
        Assert.Equal(SavePart.File, ex.Part);
        using var still = OdpFile.Open(target);
        Assert.Equal(new[] { "a.dxf" }, still.DrawingNames());
        Assert.Empty(Directory.GetFiles(Dir, "*new-tmp*"));
        Assert.False(Directory.Exists(ProjectDatabase.BackupFolder(target)) && Directory.GetFiles(ProjectDatabase.BackupFolder(target)).Length > 0);
    }

    [Fact]
    public void A_document_that_is_not_json_leaves_the_existing_file()
    {
        var target = Project("Other.acly");
        var ex = Assert.Throws<ProjectSaveException>(() => ProjectFirstSave.Write(target, "Mine", "{nope", NobodyHasIt));
        Assert.Equal(SavePart.Document, ex.Part);
        using var still = OdpFile.Open(target);
        Assert.Equal(new[] { "a.dxf" }, still.DrawingNames());
        Assert.Empty(Directory.GetFiles(Dir, "*new-tmp*"));
    }
}
