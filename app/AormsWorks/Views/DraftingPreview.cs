// SPDX-License-Identifier: AGPL-3.0-or-later
using AormsWorks.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Native = AormsWorks.Services.ProjectDrafting.Native;

namespace AormsWorks.Views;

/// <summary>
/// The Drafting workspace: the CAD host embedded in the main window, on the open project's drawing when the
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
    // The command line (task 3.3): the host's prompt and recent history, and a box whose line goes to aorms_cad_host_cmdline on Enter.
    private readonly TextBlock history = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.75, MaxLines = 3 };
    private readonly TextBlock prompt = new() { VerticalAlignment = VerticalAlignment.Center, Text = "Command:" };
    private readonly TextBox command = new() { PlaceholderText = "Type a command (for example: line, wall, takeoff.record) and press Enter" };
    private int chromeTick;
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
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        tools.Children.Add(draw);
        tools.Children.Add(retry);
        tools.Children.Add(status);
        layout.Children.Add(tools);
        Grid.SetRow(surface, 1);
        layout.Children.Add(surface);
        var line = new Grid { ColumnSpacing = 8 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.Children.Add(prompt);
        Grid.SetColumn(command, 1);
        line.Children.Add(command);
        var commandRow = new StackPanel { Spacing = 4, Padding = new Thickness(0, 6, 0, 0) };
        commandRow.Children.Add(history);
        commandRow.Children.Add(line);
        Grid.SetRow(commandRow, 2);
        layout.Children.Add(commandRow);
        Content = layout;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(command, "Drawing command line");
        command.KeyDown += (_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Enter || drafting.Host == 0 || !drafting.Ready) return;
            e.Handled = true;
            var text = command.Text;
            command.Text = "";
            // Enter on an empty line finishes or repeats, as at AORMS-Works drafting's command line.
            if (Native.aorms_cad_host_cmdline(drafting.Host, text) != 0) history.Text = "The command was not accepted" + drafting.Reason();
            chromeTick = 0;
        };
        draw.Click += (_, _) =>
        {
            if (drafting.Host == 0) return;
            if (Native.aorms_cad_host_cmdline(drafting.Host, "line 0,0 10,10") != 0 ||
                Native.aorms_cad_host_cmdline(drafting.Host, "zoom e") != 0)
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
            if (embedded && drafting.Host != 0) Native.aorms_cad_host_canvas(drafting.Host, 0);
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
            if (embedded && bounds.HasValue) Native.aorms_cad_host_canvas(drafting.Host, 0);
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
                    if (Native.aorms_cad_host_canvas(host, 1) != 0)
                        throw new DraftingException("Could not show the drawing" + drafting.Reason());
                    result = Native.aorms_cad_host_move(host, next.X, next.Y, next.Width, next.Height);
                }
                else
                {
                    result = Native.aorms_cad_host_embed(host, WinRT.Interop.WindowNative.GetWindowHandle(window), next.X, next.Y, next.Width, next.Height);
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
            if (Native.aorms_cad_host_pump(host) != 0) throw new DraftingException("CAD rendering failed" + drafting.Reason());
            if (drafting.Project is not null)
            {
                drafting.PollConfig();
                var name = Path.GetFileName(drafting.Project);
                status.Text = drafting.ConfigStatus.Length > 0 ? $"{name} • {drafting.ConfigStatus}" : name + (drafting.IsDirty ? " • unsaved drawing changes (Ctrl+S saves the project)" : "");
            }
            draw.IsEnabled = drafting.Ready;
            command.IsEnabled = drafting.Ready;
            if (drafting.Ready && chromeTick-- <= 0)
            {
                chromeTick = 8;      // about four times a second
                ShowCommandLine();
            }
        }
        catch (DllNotFoundException)
        {
            Fail("The CAD engine (aorms_cad_host.dll) is not installed beside AORMS-Works.");
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or BadImageFormatException)
        {
            Fail("The CAD engine beside AORMS-Works does not match this version (" + ex.Message + ").");
        }
        catch (DraftingException ex)
        {
            Fail(ex.Message);
        }
    }

    /// <summary>The host's prompt and its last three history lines (chrome text, slot 1).</summary>
    private void ShowCommandLine()
    {
        try
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(Native.Text(drafting.Host, 1)) is not System.Text.Json.Nodes.JsonObject chrome) return;
            var p = chrome["prompt"]?.GetValue<string>();
            prompt.Text = string.IsNullOrWhiteSpace(p) ? "Command:" : p.Trim();
            if (chrome["history"] is System.Text.Json.Nodes.JsonArray lines)
                history.Text = string.Join("\n", lines.Select(l => l?.GetValue<string>() ?? "").Where(l => l.Length > 0).TakeLast(3));
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or FormatException) { }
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
        catch (DllNotFoundException) { Fail("The CAD engine (aorms_cad_host.dll) is not installed beside AORMS-Works."); }
        catch (Exception ex) when (ex is EntryPointNotFoundException or BadImageFormatException)
        {
            Fail("The CAD engine beside AORMS-Works does not match this version (" + ex.Message + ").");
        }
    }

    /// <summary>The host failed: stop drawing, let go of it, and show why with Retry. The project and the rest of the window are not touched.</summary>
    private void Fail(string message)
    {
        failed = true;
        drafting.Failure = message;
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
        drafting.Failure = null;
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
