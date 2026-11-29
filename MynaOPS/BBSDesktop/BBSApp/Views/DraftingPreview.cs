// SPDX-License-Identifier: AGPL-3.0-or-later
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace BBSApp.Views;

/// <summary>
/// The scratch drafting viewport (MynaWorks ROADMAP, milestone 1): a CAD host embedded in the main window. When the host cannot be created, placed
/// or rendered, the preview keeps its place in the window, shows why (with the engine's own message when it has one) and offers Retry; the rest of
/// the program and the open project stay usable (MynaWorks docs/IMPLEMENTATION.md, task 1.5).
/// </summary>
internal sealed class DraftingPreview : UserControl, IDisposable
{
    const string Ready = "Scratch drawing • separate from the open project";

    private readonly Window window;
    private readonly Border surface = new();
    private readonly TextBlock status = new() { Text = Ready, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button draw = new() { Content = "Draw test line" };
    private readonly Button retry = new() { Content = "Retry", Visibility = Visibility.Collapsed };
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(32) };
    private nint host;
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
        draw.IsEnabled = false;
        draw.Click += (_, _) =>
        {
            if (host == 0) return;
            if (Native.aad_host_cmdline(host, "line 0,0 10,10") != 0 ||
                Native.aad_host_cmdline(host, "zoom e") != 0)
                status.Text = "The CAD engine could not complete the test line command." + Reason(host);
        };
        retry.Click += (_, _) => Retry();
        Loaded += (_, _) => { if (!disposed && !failed) timer.Start(); };
        Unloaded += (_, _) =>
        {
            timer.Stop();
            if (embedded && host != 0) Native.aad_host_canvas(host, 0);
            bounds = null;
        };
        timer.Tick += (_, _) => RenderFrame();
    }

    private void RenderFrame()
    {
        if (disposed || failed || XamlRoot is null || window.Content is not UIElement root) return;
        var rect = surface.TransformToVisual(root).TransformBounds(
            new Rect(0, 0, surface.ActualWidth, surface.ActualHeight));
        double scale = XamlRoot.RasterizationScale;
        var next = (X: (int)Math.Round(rect.X * scale), Y: (int)Math.Round(rect.Y * scale),
            Width: (uint)Math.Round(rect.Width * scale), Height: (uint)Math.Round(rect.Height * scale));
        if (next.Width == 0 || next.Height == 0)
        {
            if (embedded && bounds.HasValue) Native.aad_host_canvas(host, 0);
            bounds = null;
            return;
        }
        try
        {
            if (host == 0) host = Native.aad_host_create(0);
            if (host == 0) throw new InvalidOperationException("Could not create the CAD session.");
            if (next != bounds)
            {
                int result;
                if (embedded)
                {
                    if (Native.aad_host_canvas(host, 1) != 0)
                        throw new InvalidOperationException("Could not show the drawing." + Reason(host));
                    result = Native.aad_host_move(host, next.X, next.Y, next.Width, next.Height);
                }
                else
                {
                    result = Native.aad_host_embed(host, WinRT.Interop.WindowNative.GetWindowHandle(window),
                        next.X, next.Y, next.Width, next.Height);
                }
                if (result != 0) throw new InvalidOperationException("Could not position the CAD viewport." + Reason(host));
                embedded = true;
                bounds = next;
            }
            if (Native.aad_host_pump(host) != 0) throw new InvalidOperationException("CAD rendering failed." + Reason(host));
            draw.IsEnabled = true;
        }
        catch (DllNotFoundException)
        {
            Fail("The CAD engine (aad_host.dll) is not installed beside MynaOps.");
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or BadImageFormatException)
        {
            Fail("The CAD engine beside MynaOps does not match this version (" + ex.Message + ").");
        }
        catch (InvalidOperationException ex)
        {
            Fail(ex.Message);
        }
    }

    /// <summary>The host failed: stop drawing, let go of it, and show why with Retry. The project and the rest of the window are not touched.</summary>
    private void Fail(string message)
    {
        failed = true;
        timer.Stop();
        ReleaseHost();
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
        status.Text = Ready;
        bounds = null;
        if (IsLoaded) timer.Start();
    }

    private void ReleaseHost()
    {
        draw.IsEnabled = false;
        embedded = false;
        bounds = null;
        var h = host;
        host = 0;
        if (h == 0) return;
        try { Native.aad_host_destroy(h); }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) { }
    }

    /// <summary>The engine's own message for the last failure, as " (…)", or empty.</summary>
    private static string Reason(nint h)
    {
        if (h == 0) return "";
        try
        {
            var buf = new byte[512];
            int n = Native.aad_host_last_error(h, buf, (uint)buf.Length);
            if (n <= 0) return "";
            var text = System.Text.Encoding.UTF8.GetString(buf, 0, Math.Min(n, buf.Length)).Trim();
            return text.Length == 0 ? "" : " (" + text + ")";
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) { return ""; }
    }

    public void Dispose()
    {
        disposed = true;
        timer.Stop();
        ReleaseHost();
    }

    private static class Native
    {
        private const string Library = "aad_host.dll";
        [DllImport(Library)] internal static extern nint aad_host_create(int sample);
        [DllImport(Library)] internal static extern void aad_host_destroy(nint host);
        [DllImport(Library)] internal static extern int aad_host_embed(nint host, nint parent, int x, int y, uint width, uint height);
        [DllImport(Library)] internal static extern int aad_host_move(nint host, int x, int y, uint width, uint height);
        [DllImport(Library)] internal static extern int aad_host_pump(nint host);
        [DllImport(Library)] internal static extern int aad_host_canvas(nint host, int visible);
        [DllImport(Library, ExactSpelling = true)] internal static extern int aad_host_cmdline(nint host, [MarshalAs(UnmanagedType.LPUTF8Str)] string command);
        [DllImport(Library)] internal static extern int aad_host_last_error(nint host, byte[] buf, uint len);
    }
}
