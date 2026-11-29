// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

namespace Office.Shared;

// Reads for TakeoffFreshness: when the take-off and the drawing were last written.
public sealed partial class OdpFile
{
    /// <summary>The revision of the last logged change of <paramref name="table"/> / <paramref name="key"/>; null when none is logged.</summary>
    public long? LastChangeRevision(string table, string key)
    {
        using var cmd = Command("SELECT max(revision) FROM change WHERE tbl = $t AND key = $k", ("$t", table), ("$k", key));
        return cmd.ExecuteScalar() is long r ? r : null;
    }

    /// <summary>The revision at which a drawing's bytes were last written (the latest of all drawings); null when the file has no drawing.</summary>
    public long? LatestDrawingRevision()
    {
        using var cmd = Command("SELECT max(revision) FROM drawing");
        return cmd.ExecuteScalar() is long r ? r : null;
    }
}
