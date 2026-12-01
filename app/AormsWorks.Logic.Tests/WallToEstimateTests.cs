// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Text.Json.Nodes;
using AormsWorks.Takeoff;
using AormsWorks.Services;
using AormsWorks.Services.Odp;
using Microsoft.Data.Sqlite;
using Office.Shared;
using Xunit;

namespace AormsWorks.Logic.Tests;

/// <summary>
/// a wall measured in AORMS-Works drafting, recorded in the project file, imported, approved and priced in AORMS-Works.
/// The take-off is written the way AORMS-Works drafting records it (<c>takeoff_header</c>, <c>takeoff_row</c>) and read back through the shell's own adapter.
/// </summary>
[Collection("project store")]          // ProjectStore.Current is one instance: these tests run one at a time
public sealed class WallToEstimateTests : IDisposable
{
    const string Drawing = "7a4f0c2e-9b1d-4e55-8a60-wall-to-estimate";
    const double Rate = 5000;
    readonly string _dir = Path.Combine(Path.GetTempPath(), "wall-estimate-" + Guid.NewGuid().ToString("N"));
    readonly ProjectStore _store = ProjectStore.Current;

    public WallToEstimateTests()
    {
        Directory.CreateDirectory(_dir);
        ResetWithoutSamples(_store);
        _store.Levels.Clear();
        _store.Levels.Add(new LevelDef { Id = "Lvl0", Name = "Plinth", HeightMm = 3200, SlabThicknessMm = 150, BeamDepthMm = 450 });
        _store.Levels.Add(new LevelDef { Id = "Lvl1", Name = "Ground", HeightMm = 3000, SlabThicknessMm = 150, BeamDepthMm = 450 });
        _store.IsDirty = false;
    }

    /// <summary>The import measured alone: an empty project without the sample member rows (R6).</summary>
    static void ResetWithoutSamples(ProjectStore store)
    {
        store.Reset(withSamples: false);
        store.IsDirty = false;
    }

    public void Dispose()
    {
        _store.Reset();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // ---- the take-off, as AORMS-Works drafting records it

    static JsonObject Wall(string reference, double lengthMm, double heightMm = 3000, double thicknessMm = 200) => new()
    {
        ["ref"] = reference, ["level"] = "Ground", ["length_mm"] = lengthMm, ["height_mm"] = heightMm, ["thickness_mm"] = thicknessMm,
        ["material"] = "brick", ["layer"] = "A-WALL",
    };

    /// <summary>Record a drawing's take-off into the project file: one header and its rows, replacing what was there for that drawing.</summary>
    static void Record(string path, string drawingId, IEnumerable<JsonObject> walls, IEnumerable<JsonObject>? openings = null, string units = "mm")
    {
        var slot = AclyTakeoff.SlotFor(drawingId);
        var header = new JsonObject
        {
            ["format"] = AclyTakeoff.HeaderFormatWire, ["version"] = AclyTakeoff.Version, ["units"] = units, ["state"] = "complete",
            ["source"] = new JsonObject { ["app"] = "AORMS-Works drafting", ["drawing"] = drawingId + ".dxf", ["drawing_id"] = drawingId, ["exported"] = "2026-11-29T10:00:00Z" },
            ["levels"] = new JsonArray(new JsonObject { ["name"] = "Ground", ["height_mm"] = 3000, ["slab_thickness_mm"] = 150, ["beam_depth_mm"] = 450 }),
        };
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "DELETE FROM takeoff_row WHERE slot = $s; INSERT INTO takeoff_header (slot, state, json) VALUES ($s, 'complete', $j) " +
                              "ON CONFLICT(slot) DO UPDATE SET state = 'complete', json = $j";
            cmd.Parameters.AddWithValue("$s", (long)slot);
            cmd.Parameters.AddWithValue("$j", header.ToJsonString());
            cmd.ExecuteNonQuery();
        }
        using var odp = OdpFile.Open(path);
        uint n = 1;
        foreach (var w in walls) odp.SetTakeoffRow(slot, AclyTakeoff.KindWall, n++, w.ToJsonString());
        foreach (var o in openings ?? Array.Empty<JsonObject>()) odp.SetTakeoffRow(slot, AclyTakeoff.KindOpening, n++, o.ToJsonString());
    }

    string NewProject()
    {
        var path = Path.Combine(_dir, "House.acly");
        using (OdpFile.Create(path, "House")) { }
        _store.FilePath = path;
        return path;
    }

    // ---- AORMS-Works: read, preview, approve, price

    static CadImportService.Prepared Preview(string path, string drawingId = Drawing)
    {
        var records = OdpTakeoffAdapter.Records(path);
        var read = AclyTakeoff.Read(records.Where(r => AclyTakeoff.SlotOf(r.Id) == AclyTakeoff.SlotFor(drawingId) && AclyTakeoff.IsTakeoffRecord(r.Id)), AclyTakeoff.SlotFor(drawingId));
        return CadImportService.Prepare(read.File);
    }

    static RateBookVersion RateBook() => new()
    {
        Id = "test", Name = "Test rates",
        Items = { new RateItem { Code = "MSN-BRICK-M3", Category = "Masonry", Description = "Brick masonry", Unit = "m³", Rate = Rate } },
    };

    /// <summary>The priced masonry lines of the estimate.</summary>
    List<EstimateLine> MasonryLines() =>
        EstimateCalculator.Build(_store, RateBook()).Civil.Where(l => l.Category == "Masonry" && l.Unit == "m³").ToList();

    // ---- the worked acceptance case

    [Fact]
    public void A_four_metre_wall_is_two_point_four_cubic_metres_and_twelve_thousand()
    {
        var path = NewProject();
        Record(path, Drawing, new[] { Wall("W1", 4000) });

        var p = Preview(path);
        Assert.Equal(1, p.Plan.Count(PlanAction.Add));
        CadImportService.Apply(p);

        var line = Assert.Single(MasonryLines());
        Assert.Equal(2.40, line.Qty, 3);
        Assert.Equal(Rate, line.Rate);
        Assert.Equal(12000, line.Amount, 2);
        var row = Assert.Single(_store.MasonryWalls);
        Assert.Equal(CadImporter.SourceTag(Drawing), row["source"]);
        Assert.Equal("W1", row["source_ref"]);
    }

    [Fact]
    public void Lengthening_to_five_metres_updates_the_one_line_to_fifteen_thousand_and_undo_returns_twelve()
    {
        var path = NewProject();
        Record(path, Drawing, new[] { Wall("W1", 4000) });
        CadImportService.Apply(Preview(path));
        Assert.Equal(12000, Assert.Single(MasonryLines()).Amount, 2);

        // the wall is changed in AORMS-Works drafting and recorded again
        Record(path, Drawing, new[] { Wall("W1", 5000) });
        var p = Preview(path);
        var update = Assert.Single(p.Plan.Items, i => i.Action == PlanAction.Update);           // the preview: the existing item changes
        Assert.Equal("W1", update.Ref);
        Assert.Equal("5000", update.Row!["length"]);
        Assert.Equal(0, p.Plan.Count(PlanAction.Add));
        CadImportService.Apply(p);                                                              // approved once

        var line = Assert.Single(MasonryLines());
        Assert.Equal(3.00, line.Qty, 3);
        Assert.Equal(Rate, line.Rate);                                                          // at the original rate
        Assert.Equal(15000, line.Amount, 2);

        // the same import again: nothing changes
        var again = Preview(path);
        Assert.False(again.Plan.HasChanges);
        CadImportService.Apply(again);
        Assert.Equal(15000, Assert.Single(MasonryLines()).Amount, 2);
        Assert.Single(_store.MasonryWalls);

        // undo the approved update: the previous estimate, while the drawing's take-off stays revised
        CadImportService.Undo();
        Assert.Equal(12000, Assert.Single(MasonryLines()).Amount, 2);
        using var odp = OdpFile.Open(path);
        var recorded = JsonNode.Parse(odp.TakeoffRows(AclyTakeoff.SlotFor(Drawing)).Single(r => r.Kind == AclyTakeoff.KindWall).Json)!;
        Assert.Equal(5000, recorded["length_mm"]!.GetValue<double>());
    }

    [Fact]
    public void The_priced_line_survives_save_and_reopen_as_one_line()
    {
        var path = NewProject();
        Record(path, Drawing, new[] { Wall("W1", 5000) });
        CadImportService.Apply(Preview(path));

        using (var odp = OdpFile.Open(path))
            ProjectSave.Commit(odp, _store.ToJson().ToJsonString(), new StoreDetails("House", "", "", "", "", "Project Manager"), Array.Empty<StoreLevel>());
        ResetWithoutSamples(_store);
        Assert.Empty(MasonryLines());
        Assert.True(ProjectFiles.OpenInto(_store, path, out var error), error);

        var line = Assert.Single(MasonryLines());
        Assert.Equal(15000, line.Amount, 2);
        var after = Preview(path).Plan;                                                         // imported again after reopening: still one line,
        Assert.False(after.HasChanges);
        Assert.Equal(0, after.Count(PlanAction.Flagged));                                       // and the wall is not taken for one edited in AORMS-Works
        Assert.Equal("200", Assert.Single(_store.MasonryWalls)["thickness"]);
    }

    [Fact]
    public void The_import_undo_says_what_it_undoes_and_a_repeated_import_leaves_it()
    {
        var path = NewProject();
        Record(path, Drawing, new[] { Wall("W1", 4000), Wall("W2", 2000) });
        CadImportService.Apply(Preview(path));
        Assert.Equal($"Undo import of {Drawing}.dxf (estimate rows: 2 added)", CadImportService.UndoLabel);

        Record(path, Drawing, new[] { Wall("W1", 5000), Wall("W2", 2000) });
        CadImportService.Apply(Preview(path));
        Assert.Equal($"Undo import of {Drawing}.dxf (estimate rows: 1 updated)", CadImportService.UndoLabel);

        CadImportService.Apply(Preview(path));                          // nothing changes: the label (and the step) stay
        Assert.Equal($"Undo import of {Drawing}.dxf (estimate rows: 1 updated)", CadImportService.UndoLabel);

        CadImportService.Undo();
        Assert.Null(CadImportService.UndoLabel);
        Assert.False(CadImportService.CanUndo);
    }

    // ---- the plan's further cases

    [Fact]
    public void A_second_drawing_with_the_same_local_reference_is_its_own_item_and_each_update_reaches_only_its_own()
    {
        var path = NewProject();
        const string other = "c1d2e3f4-0000-4000-8000-second-drawing";
        Record(path, Drawing, new[] { Wall("W1", 4000) });
        Record(path, other, new[] { Wall("W1", 2000) });                 // the same local reference in another drawing
        CadImportService.Apply(Preview(path, Drawing));
        CadImportService.Apply(Preview(path, other));
        Assert.Equal(2, _store.MasonryWalls.Count);
        Assert.Equal(new[] { 1.20, 2.40 }, MasonryLines().Select(l => Math.Round(l.Qty, 3)).OrderBy(q => q).ToArray());

        Record(path, other, new[] { Wall("W1", 3000) });                 // only the second drawing's wall changes
        var p = Preview(path, other);
        Assert.Equal(1, p.Plan.Count(PlanAction.Update));
        CadImportService.Apply(p);

        Assert.Equal(new[] { 1.80, 2.40 }, MasonryLines().Select(l => Math.Round(l.Qty, 3)).OrderBy(q => q).ToArray());
        var first = _store.MasonryWalls.Single(r => r["source"] == CadImporter.SourceTag(Drawing));
        Assert.Equal("4000", first["length"]);
    }

    [Fact]
    public void A_wall_deleted_in_the_drawing_is_reported_and_its_row_is_kept()
    {
        var path = NewProject();
        Record(path, Drawing, new[] { Wall("W1", 4000), Wall("W2", 2000) });
        CadImportService.Apply(Preview(path));
        Assert.Equal(2, MasonryLines().Count);

        Record(path, Drawing, new[] { Wall("W1", 4000) });               // W2 deleted in AORMS-Works drafting
        var p = Preview(path);
        var gone = Assert.Single(p.Plan.Items, i => i.Action == PlanAction.NoLongerInDrawing);
        Assert.Equal("W2", gone.Ref);
        CadImportService.Apply(p);

        Assert.Equal(2, _store.MasonryWalls.Count);                      // never deleted by an import: the user decides
        Assert.Equal(2, MasonryLines().Count);
    }

    [Fact]
    public void A_take_off_not_in_millimetres_is_refused_never_misread()
    {
        var path = NewProject();
        Record(path, Drawing, new[] { Wall("W1", 4) }, units: "m");      // a writer that did not convert to millimetres
        var ex = Assert.ThrowsAny<Exception>(() => Preview(path));
        Assert.Contains("units", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_store.MasonryWalls);
    }

    [Fact]
    public void A_door_in_the_wall_deducts_its_area_once()
    {
        var path = NewProject();
        var door = new JsonObject
        {
            ["ref"] = "D1-ref", ["kind"] = "Door", ["mark"] = "D1", ["level"] = "Ground", ["width_mm"] = 1000, ["height_mm"] = 2100, ["sill_mm"] = 0,
            ["wall_ref"] = "W1",
        };
        Record(path, Drawing, new[] { Wall("W1", 4000) }, new[] { door });
        CadImportService.Apply(Preview(path));

        // 4 x 3 = 12 m² less the 1.0 x 2.1 = 2.1 m² door, 0.20 m thick: 1.98 m³, priced once
        var line = Assert.Single(MasonryLines());
        Assert.Equal(1.98, line.Qty, 3);
        Assert.Equal(9900, line.Amount, 2);

        CadImportService.Apply(Preview(path));                           // imported again: the door is not deducted twice
        Assert.Equal(1.98, Assert.Single(MasonryLines()).Qty, 3);
    }
}
