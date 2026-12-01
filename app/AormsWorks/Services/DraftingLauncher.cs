// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

namespace AormsWorks.Services;

/// <summary>The outcome of <see cref="DraftingLauncher.OpenAsync"/>.</summary>
public enum CadLaunch
{
    /// <summary>The project's drawing is open on the Drafting page (and the drawing was imported, when one was given).</summary>
    Started,
    /// <summary>The drawing could not be opened or the import failed; see the message.</summary>
    Failed,
}

public sealed record CadLaunchResult(CadLaunch Outcome, string Message);

/// <summary>
/// AORMS-Works has no separate CAD program to start: the drawing is the Drafting page of this window (<see cref="ProjectDrafting"/>). This opens the
/// project's drawing there, waits until the engine has it, and optionally imports a DWG/DXF into it with the engine's <c>import</c> command (the
/// drawing is stored inside the project file; nothing is written beside the source).
/// </summary>
public sealed class DraftingLauncher
{
    /// <summary>Shows the Drafting page; the main window sets it when it is created (null until then).</summary>
    public static Action? ShowDrafting { get; set; }

    /// <summary>How long the open may take before it is reported as failed (a large drawing is opened by a worker with progress).</summary>
    public static TimeSpan OpenTimeout { get; set; } = TimeSpan.FromMinutes(3);

    /// <summary>Show <paramref name="project"/>'s drawing on the Drafting page; with <paramref name="import"/>, import that file into it.</summary>
    public async Task<CadLaunchResult> OpenAsync(string project, string? import = null, CancellationToken ct = default)
    {
        if (ShowDrafting is not { } show) return new CadLaunchResult(CadLaunch.Failed, "The main window is not ready.");
        var drafting = ProjectDrafting.Current;
        show();
        var until = DateTime.UtcNow + OpenTimeout;
        while (!(drafting.BoundTo(project) && drafting.Ready))
        {
            if (ct.IsCancellationRequested) return new CadLaunchResult(CadLaunch.Failed, "Cancelled.");
            if (DateTime.UtcNow >= until)
                return new CadLaunchResult(CadLaunch.Failed, "The drawing did not open. The Drafting page says why and offers Retry.");
            if (drafting.Failure is { } failure) return new CadLaunchResult(CadLaunch.Failed, failure);
            await Task.Delay(100, CancellationToken.None);
        }
        if (import is null) return new CadLaunchResult(CadLaunch.Started, "The drawing is open on the Drafting page.");
        var error = drafting.Import(import);
        return error is null
            ? new CadLaunchResult(CadLaunch.Started, $"Imported {Path.GetFileName(import)} into the project's drawing. Save to keep it.")
            : new CadLaunchResult(CadLaunch.Failed, error);
    }
}
