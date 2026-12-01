// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Collections.ObjectModel;
using BBSApp.Services;
using Microsoft.Data.Sqlite;
using Office.Shared;
using Xunit;

namespace BBSApp.Logic.Tests;

/// <summary>A project made from a project file starts without sample member rows; the start state keeps them (AORMS-Works docs/IMPLEMENTATION.md, R6).</summary>
[Collection("project store")]
public sealed class SampleMembersTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "samples-" + Guid.NewGuid().ToString("N"));
    readonly ProjectStore _store = ProjectStore.Current;

    public SampleMembersTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        _store.Reset();
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static int MemberRows(ProjectStore s) => typeof(ProjectStore).GetProperties()
        .Where(p => p.PropertyType == typeof(ObservableCollection<Dictionary<string, string>>))
        .Sum(p => ((ObservableCollection<Dictionary<string, string>>)p.GetValue(s)!).Count);

    [Fact]
    public void The_start_state_keeps_its_samples()
    {
        _store.Reset();
        Assert.Contains(_store.MasonryWalls, r => r["mark"] == "MW1");
        Assert.NotEmpty(_store.Columns);
    }

    [Fact]
    public void A_reset_without_samples_has_no_member_rows_but_keeps_the_other_defaults()
    {
        _store.Reset(withSamples: false);
        Assert.Equal(0, MemberRows(_store));
        Assert.NotEmpty(_store.Levels);                    // the plinth and a floor, as before
        Assert.Equal("Lvl0", _store.Levels[0].Id);
    }

    [Fact]
    public void A_project_the_wizard_creates_starts_without_samples()
    {
        var made = NewProjectBuilder.Create(new NewProjectRequest
        {
            Folder = _dir, FileName = "New", Basements = 0, UpperFloors = 1, Terrace = false, FloorHeightMm = 3000,
            Project = new ConfigProject { Title = "New", Persona = "Project Manager" },
        });
        OpsProject.SeedStoreFromConfig(_store, ProjectConfig.Probe(made.Path).Read.Config);

        Assert.Equal(0, MemberRows(_store));
        Assert.Equal("New", _store.Name);
        Assert.Contains(_store.Levels, l => l.Name == "First Floor");
        var est = EstimateCalculator.Build(_store, new RateBookVersion { Id = "r", Name = "r" });
        Assert.Empty(est.Civil);                           // nothing priced that was not measured
    }

    [Fact]
    public void A_mynacad_file_without_a_mynaops_record_opens_without_samples()
    {
        var path = Path.Combine(_dir, "FromCad.acly");
        using (var odp = OdpFile.Create(path, "FromCad")) odp.SetDrawing("a.dxf", "dxf", System.Text.Encoding.UTF8.GetBytes("0\nEOF\n"));
        _store.Reset();                                    // the start state, with samples
        Assert.True(ProjectFiles.OpenInto(_store, path, out var error), error);
        Assert.Equal(0, MemberRows(_store));
    }
}
