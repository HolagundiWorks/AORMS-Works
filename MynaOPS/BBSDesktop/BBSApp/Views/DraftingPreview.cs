// SPDX-License-Identifier: AGPL-3.0-or-later
using BBSApp.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Native = BBSApp.Services.ProjectDrafting.Native;

namespace BBSApp.Views;

/// <summary>
/// The Drafting workspace (MynaWorks docs/DRAFTING-WORKSPACE.md): the CAD host embedded in the main window, on the open project's drawing when the
/// session holds a project file, otherwise on a scratch drawing. The host itself is <see cref="ProjectDrafting.Current"/>, so it outlives this page
/// between visits. When the host cannot be created, opened, placed or rendered, the page shows why and offers Retry; the rest of the program and the
/// open project stay usable (task 1.5).
/// </summary>
internal sealed class DraftingPreview : UserControl, IDisposable
{
    const string ScratchText = "Scratch drawing • open or create a project to draft in it";

    private readonly Window window;
    private readonly Border surface = new();
    private readonly TextBlock status = new() { Text = "", TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button draw = new() { Content = "Draw test line", Visibility = Visibility.Collapsed };
    private readonly Button retry = new() { Content = "Retry", Visibility = Visibility.Collapsed };
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(32) };
    private readonly ProjectDrafting drafting = ProjectDrafting.Current;
    private bool embedded;
    private bool failed;          // the host failed: nothing is drawn until Retry
    private bool disposed;        // the window is closing: never again
    private (int X, int Y, uint Width, uint Height)? bounds;

    internal DraftingPreview(Window window)
    {
        this.window = window;
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        tools.Children.Add(draw);
        tools.Children.Add(retry);
        tools.Children.Add(status);
        layout.Children.Add(tools);
        Grid.SetRow(surface, 1);
        layout.Children.Add(surface);
        Content = layout;
        draw.Click += (_, _) =>
        {
            if (drafting.Host == 0) return;
            if (Native.aad_host_cmdline(drafting.Host, "line 0,0 10,10") != 0 ||
                Native.aad_host_cmdline(drafting.Host, "zoom e") != 0)
                status.Text = "The CAD engine could not complete the test line command" + drafting.Reason();
        };
        retry.Click += (_, _) => Retry();
        // Escape cancels the command running in the drawing (task 3.3); other keys go to the focused control as usual.
        KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Escape && drafting.Host != 0 && drafting.Ready)
            {
                drafting.Cancel();
                e.Handled = true;
            }
        };
        Loaded += (_, _) => { if (!disposed && !failed) timer.Start(); };
        Unloaded += (_, _) =>
        {
            timer.Stop();
            if (embedded && drafting.Host != 0) Native.aad_host_canvas(drafting.Host, 0);
            bounds = null;
        };
        timer.Tick += (_, _) => RenderFrame();
    }

    private void RenderFrame()
    {
        if (disposed || failed || drafting.Opening || XamlRoot is null || window.Content is not UIElement root) return;
        // The session changed project (opened, closed, Save as, offline): the shell has already dealt with unsaved drawing edits.
        var wanted = ProjectDrafting.WantedProject();
        if (drafting.Host != 0 && !drafting.BoundTo(wanted) && !drafting.IsDirty)
        {
            drafting.Close();
            embedded = false;
            bounds = null;
        }
        var rect = surface.TransformToVisual(root).TransformBounds(new Rect(0, 0, surface.ActualWidth, surface.ActualHeight));
        double scale = XamlRoot.RasterizationScale;
        var next = (X: (int)Math.Round(rect.X * scale), Y: (int)Math.Round(rect.Y * scale),
            Width: (uint)Math.Round(rect.Width * scale), Height: (uint)Math.Round(rect.Height * scale));
        if (next.Width == 0 || next.Height == 0)
        {
            if (embedded && bounds.HasValue) Native.aad_host_canvas(drafting.Host, 0);
            bounds = null;
            return;
        }
        try
        {
            var host = drafting.Host;
            bool fresh = host == 0;
            if (fresh) host = drafting.CreateHost();
            if (next != bounds)
            {
                int result;
                if (embedded)
                {
                    if (Native.aad_host_canvas(host, 1) != 0)
                        throw new DraftingException("Could not show the drawing" + drafting.Reason());
                    result = Native.aad_host_move(host, next.X, next.Y, next.Width, next.Height);
                }
                else
                {
                    result = Native.aad_host_embed(host, WinRT.Interop.WindowNative.GetWindowHandle(window), next.X, next.Y, next.Width, next.Height);
                }
                if (result != 0) throw new DraftingException("Could not position the CAD viewport" + drafting.Reason());
                embedded = true;
                bounds = next;
            }
            if (fresh)
            {
                if (wanted is not null) _ = OpenProjectAsync(wanted);
                else
                {
                    drafting.MarkScratchReady();
                    status.Text = ScratchText;
                    draw.Visibility = Visibility.Visible;
                }
            }
            if (Native.aad_host_pump(host) != 0) throw new DraftingException("CAD rendering failed" + drafting.Reason());
            if (drafting.Project is not null)
            {
                drafting.PollConfig();
                var name = Path.GetFileName(drafting.Project);
                status.Text = drafting.ConfigStatus.Length > 0 ? $"{name} • {drafting.ConfigStatus}" : name + (drafting.IsDirty ? " • unsaved drawing changes (Ctrl+S saves the project)" : "");
            }
            draw.IsEnabled = drafting.Ready;
        }
        catch (DllNotFoundException)
        {
            Fail("The CAD engine (aad_host.dll) is not installed beside MynaOps.");
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or BadImageFormatException)
        {
            Fail("The CAD engine beside MynaOps does not match this version (" + ex.Message + ").");
        }
        catch (DraftingException ex)
        {
            Fail(ex.Message);
        }
    }

    private async Task OpenProjectAsync(string project)
    {
        draw.Visibility = Visibility.Collapsed;
        status.Text = "Opening " + Path.GetFileName(project) + "…";
        try
        {
            await drafting.OpenProjectAsync(project, new Progress<string>(stage => status.Text = stage));
            status.Text = Path.GetFileName(project);
        }
        catch (DraftingException ex) { Fail(ex.Message); }
        catch (DllNotFoundException) { Fail("The CAD engine (aad_host.dll) is not installed beside MynaOps."); }
        catch (Exception ex) when (ex is EntryPointNotFoundException or BadImageFormatException)
        {
            Fail("The CAD engine beside MynaOps does not match this version (" + ex.Message + ").");
        }
    }

    /// <summary>The host failed: stop drawing, let go of it, and show why with Retry. The project and the rest of the window are not touched.</summary>
    private void Fail(string message)
    {
        failed = true;
        timer.Stop();
        // A drawing with unsaved edits is never thrown away here: it stays (hidden) until the shell saves or the user discards it.
        if (!drafting.IsDirty) drafting.Close();
        embedded = false;
        bounds = null;
        draw.IsEnabled = false;
        status.Text = message + " The project is not affected; you can keep working and try again.";
        retry.Visibility = Visibility.Visible;
        retry.IsEnabled = true;
    }

    /// <summary>Start again with a new CAD session (the failed one was released).</summary>
    private void Retry()
    {
        if (disposed) return;
        failed = false;
        retry.Visibility = Visibility.Collapsed;
        status.Text = "";
        bounds = null;
        if (IsLoaded) timer.Start();
    }

    /// <summary>The window is closing: the shell has asked about unsaved work, so the drawing goes.</summary>
    public void Dispose()
    {
        disposed = true;
        timer.Stop();
        drafting.Close();
        embedded = false;
    }
}
