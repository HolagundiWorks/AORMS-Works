// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Office.Shared;

namespace AormsWorks.Services;

/// <summary>Why the drafting view could not start or open (the message is the sentence to show).</summary>
internal sealed class DraftingException(string message) : Exception(message);

/// <summary>
/// The one CAD host of the window: created by the Drafting view, kept while the window lives so navigation
/// keeps the drawing, and bound either to the open project file (managed mode, the CAD lease held by this process) or to a scratch drawing when
/// there is no project file. The view embeds and renders it; the shell asks it whether the drawing is unsaved and has it saved as part of Save.
/// Everything here runs on the UI thread.
/// </summary>
internal sealed class ProjectDrafting
{
    public static ProjectDrafting Current { get; } = new();

    nint _host;
    ProjectLease? _lease;
    DateTime _lastConfigPoll;

    /// <summary>The host, or 0 when there is none.</summary>
    public nint Host => _host;

    /// <summary>The project file the host is bound to; null for a scratch drawing or no host.</summary>
    public string? Project { get; private set; }

    /// <summary>True while the project's drawing is being opened.</summary>
    public bool Opening { get; private set; }

    /// <summary>True once the project's drawing (or the scratch drawing) is ready to draw on.</summary>
    public bool Ready { get; private set; }

    /// <summary>What the configuration poll last reported that the user should see (waiting, update, failed), or empty.</summary>
    public string ConfigStatus { get; private set; } = "";

    /// <summary>The project file the Drafting view should show now: the session's project file when it is online and exists; null for scratch.</summary>
    public static string? WantedProject() =>
        OpsProject.Session is { Online: true } s && ProjectFiles.IsOdp(s.Path) && File.Exists(s.Path) ? s.Path : null;

    /// <summary>True when the host is bound to <paramref name="project"/> (null: scratch).</summary>
    public bool BoundTo(string? project) =>
        _host != 0 && (project is null ? Project is null : Project is not null && ProjectDatabase.SamePath(Project, project));

    /// <summary>True when the host holds drawing edits that are not in the project file.</summary>
    public bool IsDirty
    {
        get
        {
            if (_host == 0 || Project is null || !Ready) return false;
            try
            {
                return JsonNode.Parse(Native.Text(_host, 1)) is JsonObject chrome && chrome["documents"] is JsonArray docs
                    && docs.OfType<JsonObject>().Any(d => d["dirty"] is JsonValue v && v.TryGetValue<bool>(out var dirty) && dirty);
            }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException) { return false; }
        }
    }

    /// <summary>Create the host (unbound). Throws <see cref="DraftingException"/>, or the loader's exception when the library is missing.</summary>
    public nint CreateHost()
    {
        if (_host != 0) return _host;
        _host = Native.aorms_cad_host_create(0);
        if (_host == 0) throw new DraftingException("Could not create the CAD session.");
        Ready = false;
        return _host;
    }

    /// <summary>
    /// Bind the created host to <paramref name="project"/> and open its drawing, reporting the open worker's stage. The CAD lease is taken first, so
    /// a standalone AORMS-Works drafting cannot open the project meanwhile; a AORMS-Works drafting that already has it is refused here. On failure the host is released.
    /// </summary>
    public async Task OpenProjectAsync(string project, IProgress<string>? progress = null)
    {
        if (_host == 0) throw new DraftingException("The drafting view has no CAD session yet.");
        if (Project is not null || Opening) throw new DraftingException("The drafting view already has a drawing.");
        if (ProjectLease.IsHeldByOther(project, ProjectLease.AppCad))
            throw new DraftingException("AORMS-Works drafting has this project open in its own window. Close it there, then try again.");
        _lease = ProjectLease.TryAcquire(project, ProjectLease.AppCad)
            ?? throw new DraftingException("The project could not be taken for drafting (another program holds it).");
        Opening = true;
        try
        {
            if (Native.SetManaged(_host, project, (uint)Environment.ProcessId) != 0)
                throw new DraftingException("The project file cannot be drafted" + Reason());
            if (Native.aorms_cad_host_open_managed_start(_host) != 0)
                throw new DraftingException("The drawing could not be opened" + Reason());
            int state;
            var shown = "";
            while ((state = Native.aorms_cad_host_open_poll(_host)) == 1)
            {
                var stage = Native.Read(Native.aorms_cad_host_open_progress, _host);
                if (stage.Length > 0 && stage != shown) progress?.Report(shown = stage);
                await Task.Delay(30);
            }
            if (state != 2) throw new DraftingException("The drawing could not be opened" + Reason());
            Project = project;
            Ready = true;
            PollConfig(first: true);
        }
        catch
        {
            Close();
            throw;
        }
        finally { Opening = false; }
    }

    /// <summary>The scratch drawing is ready (no project file).</summary>
    public void MarkScratchReady() => Ready = _host != 0 && Project is null;

    /// <summary>
    /// Apply the project configuration AORMS-Works published when the drawing is behind it (<c>project.config.poll</c>, as AORMS-Works drafting's managed shell does),
    /// at most every three seconds unless <paramref name="first"/>.
    /// </summary>
    public void PollConfig(bool first = false)
    {
        if (_host == 0 || Project is null || (!first && DateTime.UtcNow - _lastConfigPoll < TimeSpan.FromSeconds(3))) return;
        _lastConfigPoll = DateTime.UtcNow;
        try
        {
            if (Native.App(_host, "project.config.poll", "{\"idle\":true}") != 0) return;
            if (JsonNode.Parse(Native.Read(Native.aorms_cad_host_result, _host)) is not JsonObject r) return;
            var state = r["state"]?.GetValue<string>() ?? "";
            ConfigStatus = state is "waiting" or "update" or "unreadable" or "failed" or "unadopted" ? r["text"]?.GetValue<string>() ?? "" : "";
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or FormatException) { }
    }

    /// <summary>
    /// Write the drawing into the project file (the engine's own save: a AORMS-Works drafting transaction with its backup). Returns null when saved or when there was
    /// nothing to save, otherwise why it failed.
    /// </summary>
    public async Task<string?> SaveAsync()
    {
        if (_host == 0 || Project is null || !Ready || !IsDirty) return null;
        if (Native.aorms_cad_host_save_start(_host, 0) != 0) return "the drawing could not be saved" + Reason();
        int state;
        while ((state = Native.aorms_cad_host_save_poll(_host)) == 1) await Task.Delay(30);
        return state == 2 ? null : "the drawing could not be saved" + Reason();
    }

    /// <summary>Why the Drafting page could not show the drawing (it shows Retry); null while it can. Set by the page, cleared by Retry.</summary>
    public string? Failure { get; set; }

    /// <summary>
    /// Import a DWG/DXF into the open drawing (the engine's <c>import</c>; the result is part of the project file once saved). Returns null when
    /// imported, otherwise why not.
    /// </summary>
    public string? Import(string path)
    {
        if (_host == 0 || !Ready || Project is null) return "No project drawing is open on the Drafting page.";
        var args = new System.Text.Json.Nodes.JsonObject { ["path"] = path }.ToJsonString();
        return Native.aorms_cad_host_execute(_host, "import", args) == 0 ? null : $"{Path.GetFileName(path)} could not be imported" + Reason();
    }

    /// <summary>Undo the last drawing edit (the engine's <c>undo</c>). Returns null when done, otherwise why not. Estimate rows are not touched.</summary>
    public string? Undo()
    {
        if (_host == 0 || !Ready) return "No drawing is open in the Drafting tab.";
        return Native.aorms_cad_host_execute(_host, "undo", "{}") == 0 ? null : "Nothing was undone" + Reason();
    }

    /// <summary>Cancel the command running in the drawing (Escape in the canvas).</summary>
    public void Cancel()
    {
        if (_host != 0) Native.aorms_cad_host_cancel(_host);
    }

    /// <summary>Destroy the host and let go of the project. Unsaved drawing edits are lost: the shell asks before it calls this for a dirty drawing.</summary>
    public void Close()
    {
        var h = _host;
        _host = 0;
        Project = null;
        Ready = false;
        ConfigStatus = "";
        if (h != 0)
        {
            try { Native.aorms_cad_host_destroy(h); }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) { }
        }
        _lease?.Dispose();
        _lease = null;
    }

    /// <summary>The engine's message for the last failure, as " (…)" with a full stop, or ".".</summary>
    public string Reason()
    {
        if (_host == 0) return ".";
        try
        {
            var text = Native.Read(Native.aorms_cad_host_last_error, _host).Trim();
            return text.Length == 0 ? "." : " (" + text + ").";
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) { return "."; }
    }

    /// <summary>The host ABI (AORMS-Works drafting crates/cad-host/src/ffi.rs) the shell uses.</summary>
    internal static class Native
    {
        const string Library = "aorms_cad_host.dll";
        public delegate int Reader(nint host, byte[] buf, uint len);

        [DllImport(Library)] internal static extern nint aorms_cad_host_create(int sample);
        [DllImport(Library)] internal static extern void aorms_cad_host_destroy(nint host);
        [DllImport(Library)] internal static extern int aorms_cad_host_embed(nint host, nint parent, int x, int y, uint width, uint height);
        [DllImport(Library)] internal static extern int aorms_cad_host_move(nint host, int x, int y, uint width, uint height);
        [DllImport(Library)] internal static extern int aorms_cad_host_pump(nint host);
        [DllImport(Library)] internal static extern int aorms_cad_host_canvas(nint host, int visible);
        [DllImport(Library)] internal static extern int aorms_cad_host_cancel(nint host);
        [DllImport(Library, ExactSpelling = true)] internal static extern int aorms_cad_host_execute(nint host, [MarshalAs(UnmanagedType.LPUTF8Str)] string command, [MarshalAs(UnmanagedType.LPUTF8Str)] string parameters);
        [DllImport(Library, ExactSpelling = true)] internal static extern int aorms_cad_host_cmdline(nint host, [MarshalAs(UnmanagedType.LPUTF8Str)] string command);
        [DllImport(Library)] internal static extern int aorms_cad_host_last_error(nint host, byte[] buf, uint len);
        [DllImport(Library)] internal static extern int aorms_cad_host_result(nint host, byte[] buf, uint len);
        [DllImport(Library)] internal static extern int aorms_cad_host_open_progress(nint host, byte[] buf, uint len);
        [DllImport(Library)] static extern int aorms_cad_host_text(nint host, int slot, byte[] buf, uint len);
        [DllImport(Library)] static extern int aorms_cad_host_set_managed(nint host, [MarshalAs(UnmanagedType.LPUTF8Str)] string project, uint opsPid);
        [DllImport(Library)] internal static extern int aorms_cad_host_open_managed_start(nint host);
        [DllImport(Library)] internal static extern int aorms_cad_host_open_poll(nint host);
        [DllImport(Library)] internal static extern int aorms_cad_host_save_start(nint host, nint path);
        [DllImport(Library)] internal static extern int aorms_cad_host_save_poll(nint host);
        [DllImport(Library)] static extern int aorms_cad_host_app(nint host, [MarshalAs(UnmanagedType.LPUTF8Str)] string method, [MarshalAs(UnmanagedType.LPUTF8Str)] string parameters);

        public static int SetManaged(nint host, string project, uint pid) => aorms_cad_host_set_managed(host, project, pid);
        public static int App(nint host, string method, string parameters) => aorms_cad_host_app(host, method, parameters);

        /// <summary>A UTF-8 buffer from the host: tried at 4 KiB, then at the size the host asked for (at most 16 MiB).</summary>
        public static string Read(Reader read, nint host)
        {
            var buf = new byte[4096];
            var n = read(host, buf, (uint)buf.Length);
            if (n < 0 && -n <= 16 * 1024 * 1024)
            {
                buf = new byte[-n];
                n = read(host, buf, (uint)buf.Length);
            }
            return n <= 0 ? "" : System.Text.Encoding.UTF8.GetString(buf, 0, Math.Min(n, buf.Length));
        }

        public static string Text(nint host, int slot) => Read((h, b, l) => aorms_cad_host_text(h, slot, b, l), host);
    }
}
