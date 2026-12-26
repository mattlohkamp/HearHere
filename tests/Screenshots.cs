// Takes the README's pictures. Set HEARHERE_TEST=Test first. Usage: Screenshots <file in a demo folder> <output folder>
// Opens Explorer on the demo folder for a few seconds. Only the file list is kept, so no other folders show.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using HearHere;

class Screenshots
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, int flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, int flags);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Native.RECT r, int size);
    const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    static object F(object o, string n) { return o.GetType().GetField(n, Any).GetValue(o); }
    static object Call(object o, string n, params object[] a) { return o.GetType().GetMethod(n, Any).Invoke(o, a); }
    static void Wait(int ms) { for (int i = 0; i < ms / 10; i++) { Application.DoEvents(); Thread.Sleep(10); } }

    static Bitmap Take(IntPtr h, out Native.RECT r)
    {
        Native.GetWindowRect(h, out r);
        Bitmap b = new Bitmap(r.Right - r.Left, r.Bottom - r.Top);
        using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
        return b;
    }

    static void Save(Bitmap b, Rectangle part, string file)
    {
        part.Intersect(new Rectangle(0, 0, b.Width, b.Height));
        using (Bitmap c = b.Clone(part, PixelFormat.Format24bppRgb)) c.Save(file, ImageFormat.Png);
        Console.WriteLine(Path.GetFileName(file) + " " + part.Width + "x" + part.Height);
    }

    static List<IntPtr> Explorers()
    {
        var list = new List<IntPtr>();
        for (IntPtr h = IntPtr.Zero; (h = Native.FindWindowEx(IntPtr.Zero, h, "CabinetWClass", null)) != IntPtr.Zero; ) list.Add(h);
        return list;
    }

    [STAThread]
    static int Main(string[] a)
    {
        if (Program.Id == "HearHere") { Console.WriteLine("Set HEARHERE_TEST=Test first"); return 1; }
        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string outDir = a[1];
        App app = new App(true, false);
        app.AutoPlay = false;                            // silent
        ((System.Windows.Forms.Timer)F(app, "timer")).Stop();

        List<IntPtr> before = Explorers();
        Process.Start("explorer.exe", "/select,\"" + a[0] + "\"");
        IntPtr ex = IntPtr.Zero;
        for (int i = 0; i < 50 && ex == IntPtr.Zero; i++) { Wait(100); foreach (IntPtr h in Explorers()) if (!before.Contains(h)) ex = h; }
        if (ex == IntPtr.Zero) { Console.WriteLine("No new Explorer window"); return 1; }
        try
        {
            SetWindowPos(ex, IntPtr.Zero, 80, 80, 1100, 460, 0x14);
            Wait(1500);
            string sel = null;
            for (int i = 0; i < 40 && sel != a[0]; i++) { Wait(100); try { sel = Explorer.Selected(ex); } catch (Exception e) { sel = e.Message; } }
            Console.WriteLine("real selection read from Explorer: " + (sel == a[0]) + (sel == a[0] ? "" : ", got " + sel));
            if (sel != a[0]) return 1;
            Call(app, "Select", sel);
            Wait(500);
            object[] text = { null, null };
            Call(app, "Describe", text);
            Hud hud = (Hud)F(app, "hud");
            hud.Present(ex, (string)text[0], ((string)text[1]).Split('(')[0].TrimEnd(), Rectangle.Empty);
            Wait(100);
            Native.RECT r, v;
            IntPtr view = IntPtr.Zero;
            Native.EnumProc find = delegate(IntPtr c, IntPtr p) { if (OpenWindow.ClassOf(c) != "SHELLDLL_DefView") return true; view = c; return false; };
            Native.EnumChildWindows(ex, find, IntPtr.Zero);
            if (view == IntPtr.Zero) { Console.WriteLine("No file list"); return 1; }
            Native.GetWindowRect(view, out v);
            // The label sits in the middle of the window; the picture is only the file list, so center it there.
            Bitmap b = Take(ex, out r);
            Rectangle part = new Rectangle(v.Left - r.Left, v.Top - r.Top, Math.Min(480, v.Right - v.Left), v.Bottom - v.Top - 18);
            using (Graphics g = Graphics.FromImage(b)) using (Bitmap l = new Bitmap(hud.Width, hud.Height))
            {
                hud.DrawToBitmap(l, new Rectangle(0, 0, l.Width, l.Height));
                g.DrawImage(l, part.Left + (part.Width - l.Width) / 2, part.Bottom - l.Height - 14);
            }
            hud.Hide();
            Save(b, part, Path.Combine(outDir, "explorer.png"));
        }
        finally { PostMessage(ex, 0x10, IntPtr.Zero, IntPtr.Zero); }

        NotifyIcon tray = (NotifyIcon)F(app, "tray");
        foreach (string s in new[] { "Off", "On" })
            using (Bitmap i = ((Icon)F(app, "icon" + s)).ToBitmap()) Save(i, new Rectangle(0, 0, 32, 32), Path.Combine(outDir, "tray-" + s.ToLower() + ".png"));
        Call(app, "Toggle");
        ContextMenuStrip m = tray.ContextMenuStrip;
        m.Show(200, 200); Wait(300);
        using (Bitmap b = new Bitmap(m.Width, m.Height)) { m.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); Save(b, new Rectangle(0, 0, b.Width, b.Height), Path.Combine(outDir, "menu.png")); }
        m.Close();

        app.AutoPlay = true;
        Form w = (Form)F(app, "settings");
        app.ShowSettings(); Wait(300);
        ((System.Windows.Forms.Timer)F(w, "refresh")).Stop();
        ((Label)F(w, "status")).Text = "Audio: Speakers, 48000 Hz, 22 ms buffer";    // not this PC's device names
        Wait(100);
        Native.RECT o, d;
        using (Bitmap b = Take(w.Handle, out o))
        {
            DwmGetWindowAttribute(w.Handle, 9, out d, 16);       // without the invisible border
            Save(b, Rectangle.FromLTRB(d.Left - o.Left, d.Top - o.Top, d.Right - o.Left, d.Bottom - o.Top), Path.Combine(outDir, "settings.png"));
        }
        w.Close();
        Call(app, "Quit");
        Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + Program.Id, false);
        return 0;
    }
}
