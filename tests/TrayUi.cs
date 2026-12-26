// Runs the app and clicks its tray icon with real window messages. Saves pictures of its windows in the current
// folder, and exits with the number of failures. Set HEARHERE_TEST=Test first, to stay apart from an installed copy.
using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using HearHere;

class TrayUi
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    static int failed;
    static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o); }
    static void Wait(int ms) { for (int i = 0; i < ms / 10; i++) { Application.DoEvents(); Thread.Sleep(10); } }
    static void Is(string what, bool ok) { Console.WriteLine((ok ? "pass  " : "FAIL  ") + what); if (!ok) failed++; }
    static void Shot(Form f, string name)
    {
        using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(name); }
    }

    [STAThread]
    static int Main()
    {
        if (Program.Id == "HearHere") { Console.WriteLine("Set HEARHERE_TEST=Test first"); return 1; }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + Program.Id, false);
        var reg = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\" + Program.Id);
        App app = new App(false, false);
        Form w = (Form)F(app, "welcome");
        Is("first run shows the window", w != null && w.Visible && reg.GetValue("Welcomed") != null);
        NotifyIcon tray = (NotifyIcon)F(app, "tray");
        IntPtr h = ((NativeWindow)F(tray, "window")).Handle;
        Action<int> send = delegate(int m) { SendMessage(h, 0x800, IntPtr.Zero, (IntPtr)m); };
        Func<bool> on = delegate { return (bool)F(app, "audition"); };
        Form settings = (Form)F(app, "settings");
        Wait(300);
        Is("window is on top but leaves the keyboard alone", GetForegroundWindow() != w.Handle && !w.ContainsFocus && (GetWindowLong(w.Handle, -20) & 8) != 0);
        Is("OK is the default control", w.ActiveControl is Button && w.ActiveControl.Text == "OK");
        Is("window is on screen", Screen.PrimaryScreen.WorkingArea.Contains(w.Bounds));
        w.Refresh(); Shot(w, "welcome.png");
        w.Close();
        Is("starts off", !on());
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
        {
            object before = k.GetValue(Program.Id);
            string mine = "\"" + Application.ExecutablePath + "\" --at-sign-in", other = "\"" + Environment.SystemDirectory + "\\notepad.exe\"";
            Action move = delegate { typeof(App).GetMethod("FollowMove", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(app, null); };
            try
            {
                app.StartWithWindows = true;
                Is("start with Windows is stored", (string)k.GetValue(Program.Id) == mine && app.StartWithWindows);
                k.SetValue(Program.Id, "\"C:\\no such folder\\HearHere.exe\" --at-sign-in"); move();
                Is("follows a moved folder", (string)k.GetValue(Program.Id) == mine);
                k.SetValue(Program.Id, other); move();
                Is("leaves another copy's entry alone", (string)k.GetValue(Program.Id) == other && !app.StartWithWindows);
                app.StartWithWindows = false; move();
                Is("stays off when turned off", k.GetValue(Program.Id) == null);
            }
            finally { if (before == null) k.DeleteValue(Program.Id, false); else k.SetValue(Program.Id, before); }
        }
        send(0x201); send(0x202); Wait(100);
        Is("click turns audition on", on() && tray.Text.Contains("mode on"));
        send(0x201); send(0x202); Wait(100);
        Is("click turns it off", !on());
        foreach (bool start in new[] { false, true })
        {
            if (start) { send(0x201); send(0x202); Wait(100); }
            send(0x201); send(0x202); Wait(80); send(0x203); send(0x202); Wait(200);
            Is("double-click opens settings, audition stays " + (start ? "on" : "off"), settings.Visible && on() == start);
            if (!start) { settings.Refresh(); Shot(settings, "settings.png"); }
            settings.Close(); Wait(50);
            Is("settings closes and app keeps running", !settings.Visible && !settings.IsDisposed);
        }
        // The same file must play each time audition mode comes on, but not after a double-click. The file is silent.
        string wav = System.IO.Path.GetFullPath("silent.wav");
        using (var b = new System.IO.BinaryWriter(System.IO.File.Create(wav)))
        {
            b.Write(new[] { 'R', 'I', 'F', 'F' }); b.Write(36 + 176400); b.Write("WAVEfmt ".ToCharArray()); b.Write(16);
            b.Write((short)1); b.Write((short)1); b.Write(44100); b.Write(88200); b.Write((short)2); b.Write((short)16);
            b.Write("data".ToCharArray()); b.Write(176400); b.Write(new byte[176400]);
        }
        Engine en = (Engine)F(app, "engine");
        Func<bool> plays = delegate          // selects the file, as Tick does, and sees whether it starts
        {
            typeof(App).GetMethod("Select", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(app, new object[] { wav });
            for (int i = 0; i < 30; i++) { if (en.Active) return true; Thread.Sleep(10); }
            return false;
        };
        if (!on()) { send(0x201); send(0x202); }
        Wait(500);
        Is("selected file plays", plays());
        Wait(700);
        Is("and only once while it stays selected", !plays());
        send(0x201); send(0x202); Wait(700); send(0x201); send(0x202); Wait(100);
        Is("turning audition off and on plays it again", plays());
        Wait(700);
        send(0x201); send(0x202); Wait(80); send(0x203); send(0x202); Wait(700);
        Is("a double-click doesn't", on() && !plays());
        settings.Close();

        // A file still playing must stop. It is 2 s long, so it would not have ended by itself.
        MethodInfo select = typeof(App).GetMethod("Select", BindingFlags.NonPublic | BindingFlags.Instance);
        if (!on()) { send(0x201); send(0x202); Wait(100); }
        select.Invoke(app, new object[] { null });
        bool began = plays();
        select.Invoke(app, new object[] { null }); Thread.Sleep(100);
        Is("selecting something else stops a playing file", began && !((System.Collections.Generic.List<Voice>)F(en, "voices")).Exists(delegate(Voice v) { return !v.Releasing; }));
        Wait(500);
        began = plays();
        send(0x201); send(0x202); Wait(500);
        Is("turning audition off stops a playing file", began && !on() && !en.Active);
        send(0x201); send(0x202); Wait(100);

        plays(); Wait(300);

        // Notes arrive as from a keyboard. Nothing pumps messages here, so the target window stays as set.
        FieldInfo target = typeof(App).GetField("target", BindingFlags.NonPublic | BindingFlags.Instance);
        var voices = (System.Collections.Generic.List<Voice>)F(en, "voices");
        MethodInfo midi = typeof(App).GetMethod("OnMidi", BindingFlags.NonPublic | BindingFlags.Instance);
        Func<int, int, string> key = delegate(int note, int vel)
        {
            lock (F(en, "gate")) voices.Clear();
            target.SetValue(app, GetForegroundWindow().ToInt64());
            midi.Invoke(app, new object[] { 0x90, note, vel });
            string r = voices.Count == 0 ? "nothing" : voices[0].Note + " at " + ((float)F(voices[0], "level")).ToString("0.00");
            midi.Invoke(app, new object[] { 0x80, note, 0 });
            if (voices.Count > 0 && voices[0].KeyDown) r += ", stuck";
            return r;
        };
        Is("plain note: " + key(60, 64), key(60, 64) == "60 at 1.00");
        app.UseVelocity = true;
        Is("velocity: " + key(60, 64) + ", " + key(60, 127), key(60, 64) == "60 at 0.25" && key(60, 127) == "60 at 1.00");
        app.UseVelocity = false;
        app.Octaves = -2;
        Is("two octaves down: " + key(60, 100), key(60, 100) == "36 at 1.00");
        Is("below the lowest note: " + key(5, 100), key(5, 100) == "nothing");
        app.Octaves = 0;

        // Keys go straight to the hook's function, with made-up modifiers, so that nothing is typed into other programs.
        Hotkey hk = (Hotkey)F(app, "hotkey");
        var held = new System.Collections.Generic.HashSet<int>();
        typeof(Hotkey).GetField("down", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(hk, (Func<int, bool>)held.Contains);
        UnhookWindowsHookEx((IntPtr)F(hk, "hook"));                  // or real typing would join in
        MethodInfo onKey = typeof(Hotkey).GetMethod("OnKey", BindingFlags.NonPublic | BindingFlags.Instance);
        IntPtr mem = Marshal.AllocHGlobal(32);
        Func<int, int[], bool> press = delegate(int vk, int[] mods)       // true if kept from Windows
        {
            held.Clear();
            foreach (int k in mods) held.Add(k);
            Marshal.WriteInt32(mem, vk);
            bool eaten = (IntPtr)onKey.Invoke(hk, new object[] { 0, (IntPtr)0x100, mem }) == (IntPtr)1;
            bool upEaten = (IntPtr)onKey.Invoke(hk, new object[] { 0, (IntPtr)0x101, mem }) == (IntPtr)1;
            held.Clear();
            Is("key up matches key down", eaten == upEaten);
            Wait(100);
            return eaten;
        };
        const int WIN = 0x5B, CTRL = 0x11, SHIFT = 0x10;
        bool was = on();
        Is("Win+A toggles", press(0x41, new[] { WIN }) && on() != was);
        Is("A and Win+Shift+A pass through", !press(0x41, new int[0]) && !press(0x41, new[] { WIN, SHIFT }) && on() != was);
        KeysWindow kw = new KeysWindow(app);
        kw.Show(); Wait(100);
        typeof(KeysWindow).GetMethod("OnActivated", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(kw, new object[] { EventArgs.Empty });
        kw.Refresh(); Shot(kw, "keys1.png");
        Button save = (Button)F(kw, "save");
        Label shown = (Label)F(kw, "keys");
        Is("shows the current binding, nothing to save yet", shown.Text == "Win+A" && !save.Enabled);
        was = on();
        Is("a plain letter is refused", press(0x4B, new int[0]) && shown.Text == "K" && !save.Enabled);
        Is("Win+A isn't acted on while choosing", press(0x41, new[] { WIN }) && on() == was);
        Is("Enter, Esc and Tab still work the window", !press(0x0D, new int[0]) && !press(0x1B, new int[0]) && !press(9, new int[0]));
        Is("Ctrl+Shift+F9 is shown and can be saved", press(0x78, new[] { CTRL, SHIFT }) && shown.Text == "Ctrl+Shift+F9" && save.Enabled);
        kw.Refresh(); Shot(kw, "keys2.png");
        kw.Close();
        Is("closing changes nothing", app.KeysName == "Win+A" && press(0x41, new[] { WIN }));
        kw = new KeysWindow(app);
        kw.Show(); Wait(100);
        typeof(KeysWindow).GetMethod("OnActivated", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(kw, new object[] { EventArgs.Empty });
        press(0x78, new[] { CTRL, SHIFT });
        ((Button)F(kw, "save")).PerformClick(); Wait(100);
        was = on();
        Is("saved: Ctrl+Shift+F9 toggles", press(0x78, new[] { CTRL, SHIFT }) && on() != was);
        Is("and Win+A is Windows' again", !press(0x41, new[] { WIN }) && tray.Text.EndsWith("(Ctrl+Shift+F9)") && (int)reg.GetValue("KeyBinding") == app.KeyBinding);
        app.KeyBinding = HearHere.Shortcut.Default;
        if (!on()) { send(0x201); send(0x202); Wait(100); }

        AudioOut audio = (AudioOut)F(app, "audio");
        var outs = app.Outputs();
        Is("output is the Windows default at first", app.OutputDevice == "" && outs[0].Value == "Windows default");
        string normal = audio.Info;
        Console.WriteLine("      default: " + normal);
        for (int i = 1; i < outs.Count; i++)
        {
            app.SetOutput(outs[i].Key, outs[i].Value);
            for (int t = 0; t < 30 && !(audio.Error == null && audio.Info.StartsWith(outs[i].Value + ",")); t++) Wait(100);
            Is("switches to " + audio.Info + " " + audio.Error, audio.Error == null && audio.Info.StartsWith(outs[i].Value + ","));
        }
        app.SetOutput("{0.0.0.00000000}.{no-such-device}", "Old headphones");
        for (int t = 0; t < 30 && audio.Info != normal; t++) Wait(100);
        outs = app.Outputs();
        Is("a missing device falls back to the default", audio.Info == normal && audio.Error == null && outs[outs.Count - 1].Value == "Old headphones (not connected)");
        app.SetOutput("", "Windows default");
        string items = "";
        foreach (ToolStripItem i in tray.ContextMenuStrip.Items) items += i.Text + "|";
        Is("menu: " + items, items == "Audition mode|MIDI keyboard|Settings...||Exit|");
        tray.ContextMenuStrip.Show(100, 100); Wait(200);
        Is("menu opens, audition ticked", ((ToolStripMenuItem)tray.ContextMenuStrip.Items[0]).Checked);
        foreach (ToolStripItem i in ((ToolStripMenuItem)tray.ContextMenuStrip.Items[1]).DropDownItems) Console.WriteLine("      keyboard: " + i.Text);
        tray.ContextMenuStrip.Close();
        EventWaitHandle.OpenExisting(Program.ShowName).Set(); Wait(300);
        Is("second start opens settings", settings.Visible);
        settings.Close();
        bool exited = false;
        app.ThreadExit += delegate { exited = true; };
        EventWaitHandle.OpenExisting(Program.ExitName).Set(); Wait(300);
        Is("exit signal closes the app", exited);
        Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + Program.Id, false);
        Console.WriteLine(failed + " failed");
        return failed;
    }
}
