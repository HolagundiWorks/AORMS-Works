// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Office.Shared;
using Xunit;

namespace Office.Shared.Tests;

/// <summary>The project file is .acly; a file with the earlier extension is imported as a .acly copy and never written (AORMS-Works docs/ACLY-PROJECT-FILE.md).</summary>
[Collection("ops-first")]
public sealed class AclyFileTests : OpsFirstTestBase
{
    static string Sha(string path)
    {
        SqliteConnection.ClearAllPools();
        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    }

    /// <summary>A project file with the earlier extension, as AORMS-Works wrote it before the .acly format: a project file with a drawing, take-off and a record.</summary>
    string LegacyProject(string name = "My House #1" + OdpFile.LegacyExtension)
    {
        var path = Project(name, drawing: "legacy drawing");
        using (var odp = OdpFile.Open(path)) { odp.SetProjectDoc("{\"name\":\"legacy\"}"); odp.Checkpoint(); }
        SqliteConnection.ClearAllPools();
        return path;
    }

    [Fact]
    public void The_project_extension_is_acly_and_an_earlier_file_is_not_a_project_path()
    {
        Assert.Equal(".acly", OdpFile.Extension);
        Assert.True(OdpFile.LooksLikeOdpPath(@"C:\p\House.acly"));
        Assert.False(OdpFile.LooksLikeOdpPath(@"C:\p\House" + OdpFile.LegacyExtension));
        Assert.True(OdpFile.LooksLikeLegacyPath(@"C:\p\House" + OdpFile.LegacyExtension.ToUpperInvariant()));
    }

    [Fact]
    public void An_earlier_file_is_imported_as_a_checked_acly_copy_and_left_byte_for_byte()
    {
        var earlier = LegacyProject();
        string id; long revision;
        using (var odp = OdpFile.Open(earlier)) { id = odp.Meta().ProjectId; revision = odp.Revision(); }
        SqliteConnection.ClearAllPools();
        var before = Sha(earlier);

        var acly = LegacyProjectImport.Import(earlier);

        Assert.Equal(Path.Combine(Dir, "My House #1.acly"), acly);   // a name with a space and a # (the URI the reader builds)
        Assert.Equal(before, Sha(earlier));                                    // the earlier file is never written
        Assert.False(File.Exists(earlier + "-wal") || File.Exists(earlier + "-shm"), "reading the earlier file left SQLite's files beside it");
        using var copy = OdpFile.Open(acly);
        Assert.Equal(id, copy.Meta().ProjectId);
        Assert.Equal(revision, copy.Revision());
        Assert.Equal("{\"name\":\"legacy\"}", copy.ProjectDoc());
        Assert.Equal(new[] { "a.dxf" }, copy.DrawingNames());
        Assert.Equal(3, copy.TakeoffRows(0).Count);
        Assert.Empty(Directory.GetFiles(Dir, "*import-tmp*"));
    }

    [Fact]
    public void Changes_still_only_in_the_earlier_files_log_are_imported_too()
    {
        var earlier = LegacyProject();
        using var writer = OdpFile.Open(earlier);                          // another program has it open
        writer.SetProjectDoc("{\"name\":\"only in the log\"}");          // committed, not yet folded into the file
        Assert.True(new FileInfo(earlier + "-wal").Length > 0);

        var acly = LegacyProjectImport.Import(earlier);

        using var copy = OdpFile.Open(acly);
        Assert.Equal("{\"name\":\"only in the log\"}", copy.ProjectDoc());
    }

    [Fact]
    public void An_acly_already_beside_it_is_offered_and_nothing_is_written()
    {
        var earlier = LegacyProject();
        var existing = Project("My House #1.acly", drawing: "the other one");
        var before = Sha(existing);

        var ex = Assert.Throws<LegacyImportException>(() => LegacyProjectImport.Import(earlier));

        Assert.Equal(existing, ex.Existing);
        Assert.Contains("Open it instead", ex.Message);
        Assert.Equal(before, Sha(existing));
    }

    [Fact]
    public void A_file_that_is_not_a_project_is_refused_with_nothing_written()
    {
        var earlier = Path.Combine(Dir, "Notes" + OdpFile.LegacyExtension);
        File.WriteAllText(earlier, "not a database");
        Assert.Throws<LegacyImportException>(() => LegacyProjectImport.Import(earlier));
        Assert.False(File.Exists(Path.Combine(Dir, "Notes.acly")));
        Assert.Empty(Directory.GetFiles(Dir, "*import-tmp*"));
    }

    [Fact]
    public void Backups_are_acly_and_an_older_earlier_file_backup_is_still_listed_and_restored()
    {
        var path = Project("House.acly", drawing: "now");
        var made = ProjectDatabase.Backup(path, "manual", new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc));
        Assert.EndsWith(".acly", made);

        // a backup an earlier version made, with the earlier extension, holding an older drawing
        var folder = ProjectDatabase.BackupFolder(path);
        var old = Path.Combine(folder, "House 20261001T090000Z save" + OdpFile.LegacyExtension);
        var src = Project("Old.acly", drawing: "october");
        SqliteConnection.ClearAllPools();
        File.Copy(src, old);

        var list = ProjectDatabase.ListBackups(path);
        Assert.Equal(2, list.Count);
        Assert.Contains(list, b => b.Name.EndsWith(" save" + OdpFile.LegacyExtension));

        ProjectDatabase.Restore(path, old, _ => OpenElsewhereResult.No);
        SqliteConnection.ClearAllPools();
        using var odp = OdpFile.Open(path);
        Assert.Equal("october", System.Text.Encoding.UTF8.GetString(odp.Drawing("a.dxf")!.Bytes));
    }

    [Fact]
    public void An_earlier_file_on_the_command_line_is_handed_to_the_window_for_import()
    {
        var earlier = LegacyProject();
        Assert.Equal(StartupKind.OpenProject, StartupRequest.Parse(new[] { earlier }).Kind);
        Assert.Equal(StartupKind.OpenProject, StartupRequest.Parse(new[] { Project("A.acly") }).Kind);
        var txt = Path.Combine(Dir, "x.txt");
        File.WriteAllText(txt, "");
        Assert.Equal(StartupKind.None, StartupRequest.Parse(new[] { txt }).Kind);
    }
}
