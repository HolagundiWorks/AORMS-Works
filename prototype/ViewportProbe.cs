using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class ViewportProbe : Form
{
    private const string Library = "aad_host.dll";
    [DllImport(Library)] private static extern IntPtr aad_host_create(int sample);
    [DllImport(Library)] private static extern void aad_host_destroy(IntPtr host);
    [DllImport(Library)] private static extern int aad_host_embed(IntPtr host, IntPtr parent, int x, int y, uint width, uint height);
    [DllImport(Library)] private static extern int aad_host_move(IntPtr host, int x, int y, uint width, uint height);
    [DllImport(Library)] private static extern int aad_host_pump(IntPtr host);
    [DllImport(Library, CharSet = CharSet.Ansi, ExactSpelling = true)] private static extern int aad_host_cmdline(IntPtr host, string asciiCommand);

    private readonly Panel canvas = new Panel { Dock = DockStyle.Fill };
    private readonly Timer frames = new Timer { Interval = 33 };
    private IntPtr host;
    private bool embedded;

    private ViewportProbe()
    {
        Text = "AORMS-Works viewport probe";
        Width = 960;
        Height = 640;
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var drafting = new TabPage("Drafting");
        var project = new TabPage("Project");
        project.Controls.Add(new Label { Text = "Return to Drafting to inspect the same drawing.", AutoSize = true });
        var draw = new Button { Text = "Draw test line", Dock = DockStyle.Top };
        drafting.Controls.Add(canvas);
        drafting.Controls.Add(draw);
        tabs.TabPages.Add(drafting);
        tabs.TabPages.Add(project);
        Controls.Add(tabs);
        draw.Click += delegate {
            if (embedded) Check(aad_host_cmdline(host, "line 0,0 10,10"), "Draw line");
            if (embedded) Check(aad_host_cmdline(host, "zoom e"), "Zoom extents");
        };
        canvas.SizeChanged += delegate {
            if (embedded && canvas.Width > 0 && canvas.Height > 0)
                Check(aad_host_move(host, 0, 0, (uint)canvas.Width, (uint)canvas.Height), "Resize");
        };
        frames.Tick += delegate {
            if (embedded && tabs.SelectedTab == drafting) Check(aad_host_pump(host), "Render frame");
        };
        Shown += delegate {
            try {
                host = aad_host_create(0);
                if (host == IntPtr.Zero) throw new InvalidOperationException("Could not create a CAD session.");
                if (Check(aad_host_embed(host, canvas.Handle, 0, 0, (uint)canvas.Width, (uint)canvas.Height), "Embed viewport")) {
                    embedded = true;
                    frames.Start();
                }
            } catch (Exception error) { Fail(error.Message); }
        };
        FormClosed += delegate {
            frames.Stop();
            frames.Dispose();
            embedded = false;
            if (host != IntPtr.Zero) aad_host_destroy(host);
        };
    }

    private bool Check(int result, string action)
    {
        if (result == 0) return true;
        Fail(action + " failed with CAD status " + result);
        return false;
    }

    private void Fail(string reason)
    {
        embedded = false;
        frames.Stop();
        MessageBox.Show(this, reason, Text);
        Close();
    }

    [STAThread]
    private static int Main(string[] args)
    {
        bool present = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Library));
        if (args.Length == 1 && args[0] == "--check-library-file") return present ? 0 : 2;
        if (!present) {
            MessageBox.Show("Place the Windows x64 aad_host.dll beside this executable.", "AORMS-Works viewport probe");
            return 2;
        }
        Application.EnableVisualStyles();
        Application.Run(new ViewportProbe());
        return 0;
    }
}
