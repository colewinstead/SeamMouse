using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal sealed class SeamMouse : NativeWindow, IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Window; }
    [StructLayout(LayoutKind.Sequential)]
    struct Packet
    {
        public uint Type, Size;
        public IntPtr Device, Param;
        public uint Flags, Buttons, RawButtons;
        public int X, Y;
        public uint Extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds { public int Left, Top, Right, Bottom; }
    delegate bool Visitor(IntPtr monitor, IntPtr dc, ref Bounds bounds, IntPtr data);
    [DllImport("user32")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, Visitor visit, IntPtr data);
    [DllImport("shcore")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    [DllImport("user32")] static extern bool RegisterRawInputDevices(ref Device device, uint count, uint size);
    [DllImport("user32")] static extern uint GetRawInputData(IntPtr input, uint command, out Packet packet, ref uint size, uint header);
    [DllImport("user32")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] static extern bool GetClipCursor(out Bounds clip);

    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenu menu = new ContextMenu();
    readonly MenuItem enable = new MenuItem("Enable"), disable = new MenuItem("Disable");
    readonly MenuItem displays = new MenuItem("Displays");
    readonly MenuItem status = new MenuItem();
    long packets, corrections;
    readonly uint packetSize = (uint)Marshal.SizeOf(typeof(Packet));
    Rectangle[] screens = new Rectangle[0];
    Alignment editor;
    int[,] offsets;

    void OpenAlignment(object sender, EventArgs e)
    {
        if (editor != null && !editor.IsDisposed) { editor.Activate(); return; }
        editor = new Alignment(screens, offsets);
        editor.Show();
    }
    Point previous;
    bool active, ready;

    SeamMouse()
    {
        CreateHandle(new CreateParams { Caption = "SeamMouse", Style = 0 });
        enable.Click += delegate { Toggle(true); };
        disable.Click += delegate { Toggle(false); };
        menu.MenuItems.Add("Align monitors...", OpenAlignment);
        tray.DoubleClick += OpenAlignment;
        menu.MenuItems.Add("-");
        menu.MenuItems.Add(enable);
        menu.MenuItems.Add(disable);
        menu.MenuItems.Add(displays);
        status.Enabled = false;
        menu.MenuItems.Add(status);
        menu.Popup += delegate {
            status.Text = String.Format("{0:N0} mouse events, {1:N0} corrections", packets, corrections);
        };
        menu.MenuItems.Add("-");
        menu.MenuItems.Add("Exit", delegate { Application.ExitThread(); });
        tray.ContextMenu = menu;
        tray.Icon = SystemIcons.Application;
        RefreshDisplays();
        Toggle(true);
        tray.Visible = true;
    }

    void RefreshDisplays()
    {
        ready = false;
        var list = new List<Rectangle>();
        displays.MenuItems.Clear();
        bool ok = EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
            delegate(IntPtr h, IntPtr dc, ref Bounds b, IntPtr data) {
                Rectangle r = Rectangle.FromLTRB(b.Left, b.Top, b.Right, b.Bottom);
                list.Add(r);
                uint x, y;
                string scale = GetDpiForMonitor(h, 0, out x, out y) == 0
                    ? Math.Round(x * 100.0 / 96) + "%" : "unknown DPI";
                displays.MenuItems.Add(String.Format("{0} x {1}   {2}   ({3}, {4})",
                    r.Width, r.Height, scale, r.Left, r.Top));
                return true;
            }, IntPtr.Zero);
        Rectangle[] next = ok ? list.ToArray() : new Rectangle[0];
        if (offsets == null || !System.Linq.Enumerable.SequenceEqual(screens, next))
        {
            if (editor != null && !editor.IsDisposed) editor.Close();
            screens = next;
            offsets = Alignment.LoadOffsets(screens);
        }
        ready = GetCursorPos(out previous);
    }

    void Toggle(bool on)
    {
        var mouse = new Device { Page = 1, Usage = 2, Flags = on ? 0x100u : 1u,
                                 Window = on ? Handle : IntPtr.Zero };
        active = RegisterRawInputDevices(ref mouse, 1, (uint)Marshal.SizeOf(typeof(Device))) && on;
        enable.Enabled = !active;
        disable.Enabled = active;
        tray.Text = "SeamMouse - " + (active ? "Enabled" : on ? "Mouse registration failed" : "Disabled");
        ready = active && GetCursorPos(out previous);
    }

    void MoveMouse(IntPtr input)
    {
        Packet p;
        uint size = packetSize;
        if (GetRawInputData(input, 0x10000003, out p, ref size, 24) != packetSize || p.Type != 0) return;
        packets++;
        Point now;
        if (!GetCursorPos(out now)) { ready = false; return; }
        Point before = previous;
        previous = now;
        if (!ready || (p.Flags & 1) != 0) { ready = true; return; }
        Point target;
        if (!Mapping.TryMap(screens, before, now, p.X, p.Y, out target, offsets)) return;
        Bounds clip;
        Point check;
        if (!GetClipCursor(out clip) || !GetCursorPos(out check)) return;
        if (!Mapping.RefreshTarget(screens, before, now, check, p.X, p.Y, offsets, ref target)) return;
        previous = check;
        if (target.X < clip.Left || target.X >= clip.Right ||
            target.Y < clip.Top || target.Y >= clip.Bottom) return;
        if (SetCursorPos(target.X, target.Y))
        {
            corrections++;
            previous = target;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0xFF && active && screens.Length > 1) MoveMouse(m.LParam);
        if (m.Msg == 0x7E || m.Msg == 0x2E0 || m.Msg == 0x1A) RefreshDisplays();
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        Toggle(false);
        if (editor != null) editor.Dispose();
        tray.Dispose();
        menu.Dispose();
        DestroyHandle();
    }

    [STAThread]
    static void Main(string[] args)
    {
        bool first;
        using (var instance = new Mutex(true, @"Local\SeamMouse.App", out first))
        {
            if (!first) return;
            Application.EnableVisualStyles();
            using (var app = new SeamMouse())
            {
                if (Array.IndexOf(args, "--align") >= 0) app.OpenAlignment(null, EventArgs.Empty);
                Application.Run();
            }
        }
    }
}
