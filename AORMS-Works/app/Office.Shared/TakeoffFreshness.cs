// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

namespace Office.Shared;

/// <summary>
/// Whether a drawing's take-off was recorded after the drawing's last save (AORMS-Works docs/IMPLEMENTATION.md, task 4.4): <see cref="Recorded"/> is the
/// revision of the last write of the drawing slot's take-off header, <see cref="DrawingSaved"/> the revision of the last write of the drawing. Both
/// apps log every committed change with its revision, so these are facts of the file. <see cref="Stale"/> when the drawing was saved later; unknown
/// (not stale) when the file has no log for the take-off.
/// </summary>
public sealed record TakeoffFreshness(uint Slot, long? Recorded, long? DrawingSaved)
{
    public bool Stale => Recorded is { } r && DrawingSaved is { } d && d > r;

    /// <summary>The freshness of every take-off in the file. A project holds one drawing in practice; with several, the latest drawing write counts.</summary>
    public static IReadOnlyList<TakeoffFreshness> Of(OdpFile odp)
    {
        var drawing = odp.LatestDrawingRevision();
        return odp.TakeoffHeaders().Select(h => new TakeoffFreshness(h.Slot, odp.LastChangeRevision("takeoff_header", h.Slot.ToString(System.Globalization.CultureInfo.InvariantCulture)), drawing)).ToList();
    }
}
