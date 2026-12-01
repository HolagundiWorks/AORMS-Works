// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

namespace Office.Shared;

/// <summary>What one save request ended with.</summary>
/// <param name="Saved">The edits the save read are in the file (true also when <see cref="FailedPart"/> is <see cref="SavePart.Adoption"/>).</param>
/// <param name="FailedPart">What failed; <see cref="SavePart.None"/> when nothing did.</param>
/// <param name="Message">The sentence to show for a failure; empty otherwise.</param>
/// <param name="Coalesced">This request did not save itself: a save already running when it was made committed every edit made before it.</param>
public sealed record SaveOutcome(bool Saved, SavePart FailedPart, string Message, long Revision = 0, ConfigWritten? Config = null, bool Coalesced = false)
{
    public static SaveOutcome Ok(long revision = 0, ConfigWritten? config = null) => new(true, SavePart.None, "", revision, config);
    public static SaveOutcome Cancelled { get; } = new(false, SavePart.Cancelled, "");
    public static SaveOutcome Failed(ProjectSaveException ex) => new(false, ex.Part, ex.Message);
    public static SaveOutcome Failed(SavePart part, string message) => new(false, part, message);
}

/// <summary>
/// Handed to the save body. <see cref="Capture"/> marks the moment the body reads the project's values: the edits made up to then are what a
/// successful save clears. A body that never calls it captures when it starts.
/// </summary>
public sealed class SaveTicket
{
    readonly ProjectSaveCoordinator _owner;
    internal long Generation;

    internal SaveTicket(ProjectSaveCoordinator owner)
    {
        _owner = owner;
        Generation = owner.Generation;
    }

    public void Capture() => Generation = _owner.Generation;
}

/// <summary>
/// One save at a time for the open project (AORMS-Works docs/WRITE-OWNERSHIP.md, gap 4; MynaOps docs/PROJECT-FILE.md, "Save"), and the project's
/// unsaved state. Edits raise a generation (<see cref="MarkEdited"/>); a successful save records the generation it read (<see cref="SaveTicket.Capture"/>),
/// so an edit made while a save runs keeps the project unsaved. A request made while a save runs waits for it; when that save committed every edit made
/// before the request, the request returns its outcome without saving again. A failed or cancelled save leaves the unsaved state as it was.
/// </summary>
public sealed class ProjectSaveCoordinator
{
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly object _lock = new();
    long _edits;          // raised by every edit
    long _saved;          // the generation the last successful save read
    long _completed;      // successful saves so far
    SaveOutcome? _last;

    /// <summary>The edit generation now.</summary>
    public long Generation { get { lock (_lock) return _edits; } }

    /// <summary>True when there are edits no successful save has read.</summary>
    public bool IsDirty { get { lock (_lock) return _edits != _saved; } }

    /// <summary>True while a save body runs.</summary>
    public bool IsSaving => _gate.CurrentCount == 0;

    /// <summary>An edit was made.</summary>
    public void MarkEdited() { lock (_lock) _edits++; }

    /// <summary>The project as it is now matches the file (it was just opened, reset or replaced from the file).</summary>
    public void MarkClean() { lock (_lock) _saved = _edits; }

    /// <summary>
    /// Run <paramref name="save"/> when no other save is running. An exception the body throws propagates (and leaves the unsaved state as it was);
    /// the next request runs normally. With <paramref name="coalesce"/> false the body always runs (Save as: a plain save that covered the edits did
    /// not write the new file).
    /// </summary>
    public async Task<SaveOutcome> SaveAsync(Func<SaveTicket, Task<SaveOutcome>> save, bool coalesce = true, CancellationToken ct = default)
    {
        long requested, completedBefore;
        lock (_lock) { requested = _edits; completedBefore = _completed; }
        await _gate.WaitAsync(ct).ConfigureAwait(true);      // the caller's context: the shell runs saves on its UI thread
        try
        {
            lock (_lock)
            {
                // a save finished while this request waited, and it read every edit made before the request
                if (coalesce && _completed != completedBefore && _saved >= requested && _last is { } last)
                    return last with { Coalesced = true };
            }
            var ticket = new SaveTicket(this);
            var outcome = await save(ticket).ConfigureAwait(true);
            if (outcome.Saved)
            {
                lock (_lock)
                {
                    if (ticket.Generation > _saved) _saved = ticket.Generation;
                    _completed++;
                    _last = outcome;
                }
            }
            return outcome;
        }
        finally { _gate.Release(); }
    }
}
