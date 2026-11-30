// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Office.Shared;
using Xunit;

namespace Office.Shared.Tests;

/// <summary>Saves run one at a time and the unsaved state clears only for the edits a save read (docs/PROJECT-FILE.md, "Save").</summary>
public sealed class ProjectSaveCoordinatorTests
{
    [Fact]
    public async Task Two_requests_run_one_at_a_time()
    {
        var c = new ProjectSaveCoordinator();
        var running = 0;
        var most = 0;
        var release = new TaskCompletionSource();
        async Task<SaveOutcome> Body(SaveTicket t)
        {
            most = Math.Max(most, Interlocked.Increment(ref running));
            await release.Task;
            Interlocked.Decrement(ref running);
            return SaveOutcome.Ok();
        }
        c.MarkEdited();
        var first = c.SaveAsync(Body);
        Assert.True(c.IsSaving);
        c.MarkEdited();                                  // an edit after the first save read: the second request must save it
        var second = c.SaveAsync(Body);
        await Task.Delay(50);
        Assert.False(second.IsCompleted);                // waits for the first
        release.SetResult();
        var r = await Task.WhenAll(first, second);
        Assert.Equal(1, most);
        Assert.All(r, o => Assert.False(o.Coalesced));
        Assert.False(c.IsDirty);
    }

    [Fact]
    public async Task A_request_the_running_save_covers_is_not_saved_again()
    {
        var c = new ProjectSaveCoordinator();
        var calls = 0;
        var release = new TaskCompletionSource();
        async Task<SaveOutcome> Body(SaveTicket t)
        {
            calls++;
            await release.Task;
            return SaveOutcome.Ok(revision: 7);
        }
        c.MarkEdited();
        var first = c.SaveAsync(Body);
        var second = c.SaveAsync(Body);                  // no edit in between: the first save takes everything
        release.SetResult();
        var (a, b) = (await first, await second);
        Assert.Equal(1, calls);
        Assert.False(a.Coalesced);
        Assert.True(b.Coalesced);
        Assert.Equal(7, b.Revision);
        Assert.False(c.IsDirty);
    }

    [Fact]
    public async Task An_edit_made_while_saving_keeps_the_project_unsaved()
    {
        var c = new ProjectSaveCoordinator();
        c.MarkEdited();
        var outcome = await c.SaveAsync(async t =>
        {
            t.Capture();                                 // the values are read here
            c.MarkEdited();                              // the user types while the file is written
            await Task.Yield();
            return SaveOutcome.Ok();
        });
        Assert.True(outcome.Saved);
        Assert.True(c.IsDirty);
    }

    [Fact]
    public async Task A_failed_or_cancelled_save_keeps_the_project_unsaved()
    {
        var c = new ProjectSaveCoordinator();
        c.MarkEdited();
        var failed = await c.SaveAsync(_ => Task.FromResult(SaveOutcome.Failed(new ProjectSaveException(SavePart.Configuration, "Nothing was saved: two levels have one name."))));
        Assert.False(failed.Saved);
        Assert.Equal(SavePart.Configuration, failed.FailedPart);
        Assert.True(c.IsDirty);
        var cancelled = await c.SaveAsync(_ => Task.FromResult(SaveOutcome.Cancelled));
        Assert.Equal(SavePart.Cancelled, cancelled.FailedPart);
        Assert.True(c.IsDirty);
    }

    [Fact]
    public async Task A_save_body_that_throws_releases_the_gate()
    {
        var c = new ProjectSaveCoordinator();
        c.MarkEdited();
        await Assert.ThrowsAsync<InvalidOperationException>(() => c.SaveAsync(_ => throw new InvalidOperationException("defect")));
        Assert.False(c.IsSaving);
        Assert.True(c.IsDirty);
        Assert.True((await c.SaveAsync(_ => Task.FromResult(SaveOutcome.Ok()))).Saved);
        Assert.False(c.IsDirty);
    }

    [Fact]
    public async Task An_edit_after_a_finished_save_is_saved_by_the_next_request()
    {
        var c = new ProjectSaveCoordinator();
        c.MarkEdited();
        await c.SaveAsync(_ => Task.FromResult(SaveOutcome.Ok(revision: 1)));
        c.MarkEdited();
        var calls = 0;
        var r = await c.SaveAsync(_ => { calls++; return Task.FromResult(SaveOutcome.Ok(revision: 2)); });
        Assert.Equal(1, calls);
        Assert.Equal(2, r.Revision);
    }

    [Fact]
    public void Opening_a_project_marks_it_clean()
    {
        var c = new ProjectSaveCoordinator();
        c.MarkEdited();
        c.MarkEdited();
        Assert.True(c.IsDirty);
        c.MarkClean();
        Assert.False(c.IsDirty);
    }

    [Fact]
    public async Task A_request_that_must_run_is_not_answered_by_the_running_save()
    {
        var c = new ProjectSaveCoordinator();
        var calls = 0;
        var release = new TaskCompletionSource();
        async Task<SaveOutcome> Body(SaveTicket t)
        {
            calls++;
            await release.Task;
            return SaveOutcome.Ok();
        }
        c.MarkEdited();
        var save = c.SaveAsync(Body);
        var saveAs = c.SaveAsync(Body, coalesce: false);   // Save as while a Save runs: it writes another file, so it runs
        release.SetResult();
        await Task.WhenAll(save, saveAs);
        Assert.Equal(2, calls);
        Assert.False(saveAs.Result.Coalesced);
    }
}
