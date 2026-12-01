// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Microsoft.Data.Sqlite;
using Office.Shared;
using Xunit;

namespace Office.Shared.Tests;

/// <summary>A take-off recorded before the drawing's last save is stale.</summary>
[Collection("ops-first")]
public sealed class TakeoffFreshnessTests : OpsFirstTestBase
{
    /// <summary>Write the take-off header of a slot as AORMS-Works drafting's recorder does: one revision with its change row.</summary>
    static void RecordHeader(string path, uint slot)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        db.Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT CAST(value AS INTEGER) + 1 FROM meta WHERE key = 'revision'";
        var rev = (long)cmd.ExecuteScalar()!;
        cmd.CommandText = "INSERT INTO takeoff_header (slot, state, json) VALUES ($s, 'complete', '{}') ON CONFLICT(slot) DO UPDATE SET json = '{}';" +
                          "INSERT INTO change (revision, tbl, key, op) VALUES ($r, 'takeoff_header', $k, 'put');" +
                          "UPDATE meta SET value = $r WHERE key = 'revision'";
        cmd.Parameters.AddWithValue("$s", (long)slot);
        cmd.Parameters.AddWithValue("$r", rev);
        cmd.Parameters.AddWithValue("$k", slot.ToString());
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    [Fact]
    public void A_take_off_recorded_after_the_drawing_is_fresh_and_one_recorded_before_a_later_save_is_stale()
    {
        var path = Project();                                   // a drawing, then three take-off rows
        RecordHeader(path, 0);
        using (var odp = OdpFile.Open(path))
        {
            var f = Assert.Single(TakeoffFreshness.Of(odp));
            Assert.False(f.Stale);
            Assert.True(f.Recorded > f.DrawingSaved);
            odp.SetDrawing("a.dxf", "dxf", System.Text.Encoding.UTF8.GetBytes("edited and saved"));   // AORMS-Works drafting saves a changed drawing
            Assert.True(Assert.Single(TakeoffFreshness.Of(odp)).Stale);
            odp.SetProjectDoc("{}");                            // AORMS-Works saving its record changes nothing here
            Assert.True(Assert.Single(TakeoffFreshness.Of(odp)).Stale);
        }
        RecordHeader(path, 0);                                  // the take-off recorded again
        using (var odp = OdpFile.Open(path)) Assert.False(Assert.Single(TakeoffFreshness.Of(odp)).Stale);
    }

    [Fact]
    public void A_take_off_with_no_logged_record_is_not_called_stale()
    {
        var path = Project();
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "INSERT INTO takeoff_header (slot, state, json) VALUES (7, 'complete', '{}')";   // a writer that logs nothing
            cmd.ExecuteNonQuery();
        }
        using var odp = OdpFile.Open(path);
        var f = Assert.Single(TakeoffFreshness.Of(odp));
        Assert.Null(f.Recorded);
        Assert.False(f.Stale);
    }

    [Fact]
    public void A_file_cad_wrote_reads_as_recorded_after_its_drawing()
    {
        var path = Path.Combine(Dir, "small.acly");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "small.acly"), path);   // written by aorms-project-file (AORMS-Works drafting)
        using var odp = OdpFile.Open(path);
        var f = Assert.Single(TakeoffFreshness.Of(odp));
        Assert.Equal(1, f.DrawingSaved);
        Assert.Equal(2, f.Recorded);
        Assert.False(f.Stale);
    }
}
