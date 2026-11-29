// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aqc.CadImport;
using BBSApp.Services;
using Xunit;

namespace BBSApp.Logic.Tests;

/// <summary>
/// The comparison set (MynaWorks docs/IMPLEMENTATION.md, task 1.7): the small-house take-off imported into an empty project and estimated; every
/// civil, material and steel line (code, element, description, unit, quantity, level, mark) must equal <c>Baselines/small-house-estimate.json</c>.
/// A change in the import, the quantity rules or the engine shows up here as a diff. To accept a deliberate change, run with
/// <c>MYNAWORKS_UPDATE_BASELINE=1</c>, which rewrites the file in the source tree, and review the diff before committing it.
/// </summary>
[Collection("project store")]
public sealed class EstimateBaselineTests : IDisposable
{
    readonly ProjectStore _store = ProjectStore.Current;

    public void Dispose() => _store.Reset();

    static string SourceDir([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    static JsonArray Lines(IEnumerable<EstimateLine> lines) => new(lines.Select(l => (JsonNode)new JsonObject
    {
        ["code"] = l.Code, ["category"] = l.Category, ["description"] = l.Description, ["unit"] = l.Unit,
        ["qty"] = Math.Round(l.Qty, 3).ToString("0.000", CultureInfo.InvariantCulture), ["level"] = l.Level, ["mark"] = l.Mark,
    }).ToArray());

    [Fact]
    public void The_small_house_estimate_matches_its_reference()
    {
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "bbs_engine.dll")),
            "The native engine is needed for the steel lines. Build it once: cmake -S MynaOPS/BBSDesktop -B MynaOPS/BBSDesktop/build && cmake --build MynaOPS/BBSDesktop/build");

        _store.Reset(withSamples: false);
        var file = BridgeFile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "small-house.json")));
        var prepared = CadImportService.Prepare(file);
        CadImportService.Apply(prepared);
        var estimate = EstimateCalculator.Build(_store, new RateBookVersion { Id = "baseline", Name = "No rates (quantities only)" });

        var actual = new JsonObject
        {
            ["fixture"] = "AQC.CadImport.Tests/fixtures/small-house.json",
            ["import"] = prepared.Plan.Summary,
            ["civil"] = Lines(estimate.Civil),
            ["materials"] = Lines(estimate.Materials),
            ["steel"] = Lines(estimate.Steel),
        };
        var text = actual.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
        var reference = Path.Combine(SourceDir(), "Baselines", "small-house-estimate.json");
        if (Environment.GetEnvironmentVariable("MYNAWORKS_UPDATE_BASELINE") == "1")
        {
            File.WriteAllText(reference, text);
            return;
        }
        Assert.True(File.Exists(reference), "No reference yet: run once with MYNAWORKS_UPDATE_BASELINE=1 and review the file.");
        Assert.Equal(File.ReadAllText(reference).ReplaceLineEndings("\n"), text);
    }
}
