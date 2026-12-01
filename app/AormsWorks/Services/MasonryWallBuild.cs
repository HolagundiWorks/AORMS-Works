// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

namespace AormsWorks.Services;

/// <summary>Combined wall unit + thickness; auto block size for ACC / cement blocks.</summary>
public static class MasonryWallBuild
{
    public sealed record Option(string Label, string UnitType, string ThicknessMm, string? BlockSize);

    public static IReadOnlyList<Option> Catalog { get; } = new Option[]
    {
        new("Brick · 230 mm", "Brick", "230", null),
        new("Brick · 110 mm", "Brick", "110", null),
        new("ACC · 100 mm", "ACC Block", "100", "600x200x100"),
        new("ACC · 150 mm", "ACC Block", "150", "600x200x150"),
        new("ACC · 200 mm", "ACC Block", "200", "600x200x200"),
        new("Cement block · 100 mm", "Cement Block", "100", "600x200x100"),
        new("Cement block · 150 mm", "Cement Block", "150", "600x200x150"),
        new("Cement block · 200 mm", "Cement Block", "200", "600x200x200"),
    };

    public static string[] Labels => Catalog.Select(o => o.Label).ToArray();

    public static string DefaultLabel => Catalog[0].Label;

    public static void Apply(Dictionary<string, string> row, string wallBuild)
    {
        var opt = Find(wallBuild) ?? Catalog[0];
        row["wall_build"] = opt.Label;
        row["unit_type"] = opt.UnitType;
        row["thickness"] = opt.ThicknessMm;
        if (string.IsNullOrEmpty(opt.BlockSize))
            row.Remove("block_size");
        else
            row["block_size"] = opt.BlockSize;
    }

    public static string FromRow(Dictionary<string, string> row)
    {
        string unit = row.TryGetValue("unit_type", out var u) ? u.Trim() : "Brick";
        string thick = row.TryGetValue("thickness", out var t) ? t.Trim() : "230";
        if (row.TryGetValue("wall_build", out var wb) && !string.IsNullOrWhiteSpace(wb)
            && Find(wb) is not null)
            return wb.Trim();

        foreach (var o in Catalog)
        {
            if (o.UnitType.Equals(unit, StringComparison.OrdinalIgnoreCase)
                && o.ThicknessMm.Equals(thick, StringComparison.OrdinalIgnoreCase))
                return o.Label;
        }

        // Nearest thickness match for same unit family
        foreach (var o in Catalog)
        {
            if (o.UnitType.Equals(unit, StringComparison.OrdinalIgnoreCase))
                return o.Label;
        }
        return DefaultLabel;
    }

    /// <summary>
    /// Give a row its "Wall build" label when it is read or made. A row without a thickness gets the build its label or unit names (or the
    /// default). A row with a thickness keeps it, and its unit, as they are (an imported wall is measured, AORMS-Works docs/AORMS-Works.md, rule 7): the label
    /// is the build that matches them, or none when no build in <see cref="Catalog"/> does. Only choosing a build (<see cref="Apply"/>) changes the
    /// thickness.
    /// </summary>
    public static void EnsureWallBuild(Dictionary<string, string> row)
    {
        if (!(row.TryGetValue("thickness", out var t)
              && double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var mm) && mm > 0))
        {
            Apply(row, FromRow(row));
            return;
        }
        if (!row.TryGetValue("unit_type", out var u) || string.IsNullOrWhiteSpace(u)) row["unit_type"] = u = "Brick";
        var match = Catalog.FirstOrDefault(o => o.UnitType.Equals(u.Trim(), StringComparison.OrdinalIgnoreCase)
            && double.TryParse(o.ThicknessMm, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var c)
            && Math.Abs(c - mm) < 0.5);
        if (match is null)
        {
            row.Remove("wall_build");
            return;
        }
        row["wall_build"] = match.Label;
        if (!string.IsNullOrEmpty(match.BlockSize) && (!row.TryGetValue("block_size", out var b) || string.IsNullOrWhiteSpace(b))) row["block_size"] = match.BlockSize;
    }

    public static Option? Find(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return null;
        return Catalog.FirstOrDefault(o => o.Label.Equals(label.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
