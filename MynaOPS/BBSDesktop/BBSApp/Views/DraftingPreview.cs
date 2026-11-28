// SPDX-License-Identifier: AGPL-3.0-or-later
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace BBSApp.Views;

internal sealed class DraftingPreview : UserControl, IDisposable
{
    private readonly Window window;
    private readonly Border surface = new();
    private readonly TextBlock status = new() { Text = "Scratch drawing • separate from the open project" };
    private readonly Button draw = new() { Content = "Draw test line" };
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(32) };
    private nint host;
    private bool embedded;
    private bool disposed;
    private (int X, int Y, uint Width, uint Height)? bounds;

    internal DraftingPreview(Window window)
    {
        this.window = window;
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        tools.Children.Add(draw);
        tools.Children.Add(status);
        layout.Children.Add(tools);
        Grid.SetRow(surface, 1);
        layout.Children.Add(surface);
        Content = layout;
        draw.IsEnabled = false;
        draw.Click += (_, _) =>
        {
            if (Native.aad_host_cmdline(host, "line 0,0 10,10") != 0 ||
                Native.aad_host_cmdline(host, "zoom e") != 0)
                status.Text = "The CAD engine could not complete the test line command.";
        };
        Loaded += (_, _) => { if (!disposed) timer.Start(); };
        Unloaded += (_, _) =>
        {
            timer.Stop();
            if (embedded) Native.aad_host_canvas(host, 0);
            bounds = null;
        };
        timer.Tick += (_, _) => RenderFrame();
    }

    private void RenderFrame()
    {
        if (disposed || XamlRoot is null || window.Content is not UIElement root) return;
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
                        throw new InvalidOperationException("Could not show the drawing.");
                    result = Native.aad_host_move(host, next.X, next.Y, next.Width, next.Height);
                }
                else
                {
                    result = Native.aad_host_embed(host, WinRT.Interop.WindowNative.GetWindowHandle(window),
                        next.X, next.Y, next.Width, next.Height);
                }
                if (result != 0) throw new InvalidOperationException("Could not position the CAD viewport.");
                embedded = true;
                bounds = next;
            }
            if (Native.aad_host_pump(host) != 0) throw new InvalidOperationException("CAD rendering failed.");
            draw.IsEnabled = true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or InvalidOperationException)
        {
            Dispose();
            status.Text = ex.Message;
        }
    }

    public void Dispose()
    {
        disposed = true;
        timer.Stop();
        draw.IsEnabled = false;
        embedded = false;
        if (host != 0) Native.aad_host_destroy(host);
        host = 0;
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
    }
}
