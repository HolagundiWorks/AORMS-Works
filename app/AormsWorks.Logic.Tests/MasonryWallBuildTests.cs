// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using AormsWorks.Services;
using Xunit;

namespace AormsWorks.Logic.Tests;

/// <summary>A measured wall thickness is never changed by reading the project (AORMS-Works docs/AORMS-Works.md, rule 7).</summary>
public sealed class MasonryWallBuildTests
{
    static Dictionary<string, string> Row(params (string K, string V)[] kv) => kv.ToDictionary(p => p.K, p => p.V, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void A_thickness_with_no_matching_build_is_kept_and_has_no_label()
    {
        var row = Row(("unit_type", "Brick"), ("thickness", "200"), ("wall_build", "Brick · 230 mm"));
        MasonryWallBuild.EnsureWallBuild(row);
        Assert.Equal("200", row["thickness"]);
        Assert.Equal("Brick", row["unit_type"]);
        Assert.False(row.ContainsKey("wall_build"));
    }

    [Fact]
    public void A_thickness_that_matches_a_build_gets_its_label()
    {
        var row = Row(("unit_type", "ACC Block"), ("thickness", "150"));
        MasonryWallBuild.EnsureWallBuild(row);
        Assert.Equal("ACC · 150 mm", row["wall_build"]);
        Assert.Equal("600x200x150", row["block_size"]);
        Assert.Equal("150", row["thickness"]);
    }

    [Fact]
    public void A_row_without_a_thickness_gets_the_build_its_label_names_or_the_default()
    {
        var labelled = Row(("wall_build", "Cement block · 200 mm"));
        MasonryWallBuild.EnsureWallBuild(labelled);
        Assert.Equal("200", labelled["thickness"]);
        Assert.Equal("Cement Block", labelled["unit_type"]);

        var bare = Row(("mark", "MW9"));
        MasonryWallBuild.EnsureWallBuild(bare);
        Assert.Equal("230", bare["thickness"]);
        Assert.Equal(MasonryWallBuild.DefaultLabel, bare["wall_build"]);
    }

    [Fact]
    public void Choosing_a_build_still_sets_the_thickness()
    {
        var row = Row(("unit_type", "Brick"), ("thickness", "200"));
        MasonryWallBuild.Apply(row, "Brick · 110 mm");
        Assert.Equal("110", row["thickness"]);
    }
}
