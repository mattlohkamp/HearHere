using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace HearHere
{
    public sealed class App : ApplicationContext
    {
        static readonly string RegKey = @"Software\" + Program.Id;
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string Version = "1.0.0";   // semver; the only place it is set. See CHANGELOG.md

        readonly Engine engine = new Engine();
        readonly AudioOut audio;
        readonly MidiIn midi = new MidiIn();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Hud hud = new Hud();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

        // Shared between the UI, loader and MIDI threads; guarded by "sync".
        readonly object sync = new object();
        Sample current;
        string wantKey, loadError, loadingName;
        bool loading;
        readonly Dictionary<int, float> waiting = new Dictionary<int, float>();   // notes held while loading, and their levels
        volatile bool useVelocity;
        volatile int octaves;            // added to every note from the keyboard

        volatile bool autoPlay = true;   // play a file as soon as it is selected
        long target;                     // window being auditioned in, or 0; written by Tick
        volatile bool audition;          // the Win+A mode; off at launch
        bool shownAudition;
        DateTime flashUntil;
        readonly Hotkey hotkey;
        readonly Icon iconOff = MakeIcon(false), iconOn = MakeIcon(true);
        int bendRange = 2;
        int selFails;
        string selError;
        DateTime awaySince = DateTime.MaxValue;

        readonly EventWaitHandle showSignal, exitSignal;     // set by a second copy; see Program
        readonly SettingsWindow settings;
        WelcomeWindow welcome;
        bool quiet;                      // the next change of mode shows no label

        public App(bool quietly, bool crashed)
        {
            showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowName);
            exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ExitName);
            audio = new AudioOut(engine);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
            {
                autoPlay = Convert.ToInt32(k.GetValue("PlayOnSelect", 1)) != 0;
                midi.Device = k.GetValue("MidiDevice", "") as string;
                useVelocity = Convert.ToInt32(k.GetValue("UseVelocity", 0)) != 0;
                octaves = Math.Max(-4, Math.Min(4, Convert.ToInt32(k.GetValue("Octaves", 0))));
                audio.Device = k.GetValue("OutputDevice", "") as string;
                engine.ReleaseSeconds = Convert.ToInt32(k.GetValue("ReleaseMs", 150)) / 1000.0;
            }
            midi.Message = OnMidi;
            tray.Icon = iconOff;
            tray.ContextMenuStrip = BuildMenu();
            tray.Visible = true;
            audio.Start();
            hotkey = new Hotkey(Toggle);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
            {
                int keys = Convert.ToInt32(k.GetValue("KeyBinding", Shortcut.Default));
                if (Shortcut.Allowed(keys)) hotkey.Keys = keys;
            }
            hotkey.Start();
            NameTray();
            timer.Interval = 60;
            timer.Tick += delegate { try { Tick(); } catch (Exception ex) { Log.Once("Tick: " + ex); } };
            timer.Start();
            tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Toggle(); };
            tray.MouseDoubleClick += delegate(object o, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                quiet = true;
                Toggle();                // Windows reports a double-click's first click by itself, so undo it
                ShowSettings();
            };
            try { FollowMove(); } catch (Exception ex) { Log.Write("Start with Windows: " + ex.Message); }
            settings = new SettingsWindow(this);
            if (!quietly) Welcome();
            if (crashed) new CrashWindow(this).Show();
        }

        void Toggle() { audition = !audition; }    // from the hotkey or UI thread; Tick does the rest

        // ---- MIDI thread
        void OnMidi(int status, int a, int b)
        {
            int cmd = status & 0xF0;
            if (cmd == 0x80 || cmd == 0x90)
            {
                a += octaves * 12;
                if (a < 0 || a > 127) return;
            }
            if (cmd == 0x90 && b > 0)
            {
                long t = Interlocked.Read(ref target);
                if (!audition || t == 0 || Native.GetForegroundWindow().ToInt64() != t) return;
                float level = useVelocity ? b * b / (127f * 127f) : 1;
                lock (sync)
                {
                    if (loading) waiting[a] = level;
                    else if (current != null) engine.NoteOn(current, a, level);
                }
            }
            else if (cmd == 0x80 || cmd == 0x90)
            {
                lock (sync) waiting.Remove(a);
                engine.NoteOff(a);
            }
            else if (cmd == 0xB0 && a == 64) engine.Pedal(b >= 64);
            else if (cmd == 0xB0 && (a == 120 || a == 123)) engine.AllOff();
            else if (cmd == 0xE0) engine.Bend(((b << 7 | a) - 8192) / 8192.0 * bendRange);
        }

        // ---- UI thread
        void Tick()
        {
            if (exitSignal.WaitOne(0)) { Quit(); return; }
            if (showSignal.WaitOne(0)) ShowSettings();
            DateTime now = DateTime.UtcNow;
            bool on = audition;
            if (on != shownAudition)
            {
                shownAudition = on;
                tray.Icon = on ? iconOn : iconOff;
                NameTray();
                if (on && !quiet) Select(null);      // forget the last file, so that it plays again if still selected
                flashUntil = quiet ? now : now.AddMilliseconds(1200);
                quiet = false;
            }
            IntPtr top = Native.GetForegroundWindow(), win = IntPtr.Zero;
            bool open = false;
            if (on && top != IntPtr.Zero)
            {
                if (OpenWindow.ClassOf(top) == "CabinetWClass") win = top;
                else if (OpenWindow.Is(top)) { win = top; open = true; }
            }
            Interlocked.Exchange(ref target, win.ToInt64());
            if (win == IntPtr.Zero)
            {
                // Let go of the keyboard so a DAW can use it. The short wait ignores brief focus changes.
                if (awaySince == DateTime.MaxValue) awaySince = now;
                if (!on || (now - awaySince).TotalMilliseconds > 200) { engine.AllOff(); midi.Hold(false); }
                if (now < flashUntil && top != IntPtr.Zero)
                    hud.Present(top, "Audition mode " + (on ? "on" : "off"), on ? "Select a sound file in Explorer or an Open window" : KeysName + " turns it back on", Rectangle.Empty);
                else if (hud.Visible) hud.Hide();
                return;
            }
            awaySince = DateTime.MaxValue;
            midi.Hold(true);
            // A single failure just means Explorer was busy: keep the last answer. Report it if it persists.
            try { Select(open ? OpenWindow.Selected() : Explorer.Selected(win)); selFails = 0; }
            catch (Exception ex)
            {
                selFails++;
                selError = (ex.InnerException ?? ex).Message;
                if (selFails == 16) Log.Once("Could not read the selection in " + (open ? "an Open window. " : "Explorer. ") + (ex.InnerException ?? ex));
            }
            string a, b;
            Describe(out a, out b);
            hud.Present(win, a, b, open ? OpenWindow.NameBox() : Rectangle.Empty);
        }

        void Describe(out string a, out string b)
        {
            a = "Audition mode on";
            b = "Select a sound file";
            if (selFails > 15) { a = "HearHere can't read the selection"; b = selError; return; }
            lock (sync)
            {
                if (wantKey == null) { }
                else if (loading) { a = loadingName; b = "Loading..."; }
                else if (loadError != null) { a = loadingName; b = "Can't play this one: " + loadError; }
                else if (current != null)
                {
                    Sample s = current;
                    a = System.IO.Path.GetFileName(s.Path);
                    b = s.IsVgm ? "VGM   C5 plays it at normal speed   "
                        : "Root " + NoteName(s.Root) + (s.RootFromFile ? "" : " (assumed)") + "   ";
                    b += s.Loop == LoopKind.None ? "No loop" :
                        (s.Loop == LoopKind.PingPong ? "Ping-pong loop " : s.Loop == LoopKind.Backward ? "Reverse loop " : "Loop ")
                        + ((double)s.LoopStart / s.Rate).ToString("0.00") + " to "
                        + ((s.LoopEnd + 1.0) / s.Rate).ToString("0.00") + " s";
                }
            }
            if (audio.Error != null) b = audio.Error;
            else if (midi.Status != "") b += "   (" + midi.Status + ")";
        }

        // FL Studio numbering: MIDI 60 is C5.
        static string NoteName(double root)
        {
            string[] n = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            int m = (int)Math.Round(root);
            int cents = (int)Math.Round((root - m) * 100);
            return n[(m % 12 + 12) % 12] + m / 12 + (cents == 0 ? "" : cents.ToString(" +0; -0") + " cents");
        }

        void Select(string path)
        {
            string key = null;
            if (path != null && Formats.CanPlay(path))
            {
                FileInfo fi = new FileInfo(path);
                if (fi.Exists) key = path + "|" + fi.LastWriteTimeUtc.Ticks + "|" + fi.Length;   // re-reads after a re-export
            }
            lock (sync)
            {
                if (key == wantKey) return;
                wantKey = key;
                current = null;
                loadError = null;
                waiting.Clear();
                loading = key != null;
                engine.Preview(null);
                Vgm.Cancel();
                if (key == null) return;
                loadingName = System.IO.Path.GetFileName(path);
            }
            ThreadPool.QueueUserWorkItem(delegate { LoadNow(path, key); });
        }

        void LoadNow(string path, string key)
        {
            lock (sync) if (wantKey != key) return;     // already moved on
            Sample s = null;
            string err = null;
            try { s = Formats.Load(path); } catch (Exception ex) { err = ex.Message; Log.LoadFailed(path, ex); }
            lock (sync)
            {
                if (wantKey != key)
                {
                    if (s != null && s.Finish != null) s.Finish(delegate { return true; });
                    return;
                }
                loading = false;
                current = s;
                loadError = err;
                if (s != null) 
                {
                    if (waiting.Count == 0 && audition && autoPlay) engine.Preview(s);
                    foreach (KeyValuePair<int, float> n in waiting) engine.NoteOn(s, n.Key, n.Value);
                }
                waiting.Clear();
            }
            if (s != null && s.Finish != null)
                s.Finish(delegate { lock (sync) return wantKey != key; });
        }

        // ---- settings, shared by the menu and the settings window
        public bool AutoPlay
        {
            get { return autoPlay; }
            set { autoPlay = value; Save("PlayOnSelect", value ? 1 : 0); }
        }

        public int ReleaseMs
        {
            get { return (int)Math.Round(engine.ReleaseSeconds * 1000); }
            set { engine.ReleaseSeconds = value / 1000.0; Save("ReleaseMs", value); }
        }

        public string MidiDevice
        {
            get { return midi.Device; }
            set { engine.AllOff(); midi.Device = value; Save("MidiDevice", value); }
        }

        void NameTray() { tray.Text = "HearHere: audition mode " + (shownAudition ? "on" : "off") + " (" + KeysName + ")"; }

        public string KeysName { get { return Shortcut.Name(hotkey.Keys); } }

        public int KeyBinding
        {
            get { return hotkey.Keys; }
            set { hotkey.Keys = value; Save("KeyBinding", value); NameTray(); }
        }

        // Sends each key combination there instead of acting on it, until set to null.
        public void CaptureKeys(Action<int> to) { hotkey.Capture = to; }

        public bool UseVelocity
        {
            get { return useVelocity; }
            set { useVelocity = value; Save("UseVelocity", value ? 1 : 0); }
        }

        public int Octaves
        {
            get { return octaves; }
            set { engine.AllOff(); octaves = value; Save("Octaves", value); }
        }

        public string OutputDevice { get { return audio.Device; } }

        public void SetOutput(string id, string name)
        {
            audio.Device = id;
            Save("OutputDevice", id);
            Save("OutputDeviceName", name);      // to show while it is unplugged
        }

        // The outputs to offer: id, and text to show.
        public List<KeyValuePair<string, string>> Outputs()
        {
            var list = AudioOut.Connected();
            list.Insert(0, new KeyValuePair<string, string>("", "Windows default"));
            string id = audio.Device;
            if (!list.Exists(delegate(KeyValuePair<string, string> d) { return d.Key == id; }))
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
                    list.Add(new KeyValuePair<string, string>(id, k.GetValue("OutputDeviceName", "Chosen device") + NotConnected));
            return list;
        }

        public const string NotConnected = " (not connected)";

        // True only if Windows starts this very copy, since there may be an installed and a portable one.
        public bool StartWithWindows
        {
            get { return string.Equals(StartupPath(), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase); }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue(Program.Id, "\"" + Application.ExecutablePath + "\" " + Program.SignInArg);
                    else k.DeleteValue(Program.Id, false);
            }
        }

        // The program Windows starts at sign-in, or null.
        static string StartupPath()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                string v = k == null ? null : k.GetValue(Program.Id) as string;
                return v == null || !v.StartsWith("\"") || v.IndexOf('"', 1) < 0 ? null : v.Substring(1, v.IndexOf('"', 1) - 1);
            }
        }

        // If the program was moved to another folder, keep starting it with Windows from there.
        void FollowMove()
        {
            string p = StartupPath();
            if (p != null && !File.Exists(p)) StartWithWindows = true;
        }

        // What is wrong, or else how sound is being played.
        public string Status { get { return audio.Error ?? hotkey.Error ?? (audio.Info == "" ? "" : "Audio: " + audio.Info); } }

        // The keyboards to offer: name, and text to show. The first means all of them.
        public List<KeyValuePair<string, string>> Devices()
        {
            var list = new List<KeyValuePair<string, string>>();
            list.Add(new KeyValuePair<string, string>("", "All connected keyboards"));
            List<string> names = MidiIn.Connected();
            foreach (string n in names) list.Add(new KeyValuePair<string, string>(n, n));
            if (midi.Device != "" && !names.Contains(midi.Device))
                list.Add(new KeyValuePair<string, string>(midi.Device, midi.Device + NotConnected));
            return list;
        }

        public void ShowSettings() { settings.Open(); }

        // Shown once, the first time the program is run. Uninstalling clears the record.
        void Welcome()
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey)) if (k.GetValue("Welcomed") != null) return;
            Save("Welcomed", 1);
            welcome = new WelcomeWindow(this);
            welcome.Show();
        }

        void Quit()
        {
            timer.Stop();
            midi.Close();
            Vgm.Cancel();
            audio.Stop();
            tray.Visible = false;
            ExitThread();
        }

        // ---- tray
        ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripMenuItem aud = new ToolStripMenuItem("Audition mode");
                        aud.Click += delegate { Toggle(); };
            ToolStripMenuItem dev = new ToolStripMenuItem("MIDI keyboard");
            ToolStripMenuItem set = new ToolStripMenuItem("Settings...");
            set.Click += delegate { ShowSettings(); };
            ToolStripMenuItem exit = new ToolStripMenuItem("Exit");
            exit.Click += delegate { Quit(); };
            m.Items.AddRange(new ToolStripItem[] { aud, dev, set, new ToolStripSeparator(), exit });
            FillDevices(dev);
            m.Opening += delegate { aud.Checked = audition; aud.ShortcutKeyDisplayString = KeysName; FillDevices(dev); };
            return m;
        }

        void FillDevices(ToolStripMenuItem menu)
        {
            menu.DropDownItems.Clear();
            foreach (KeyValuePair<string, string> d in Devices())
            {
                string name = d.Key;
                ToolStripMenuItem it = new ToolStripMenuItem(d.Value.Replace("&", "&&"));
                it.Checked = midi.Device == name;
                it.Click += delegate { MidiDevice = name; };
                menu.DropDownItems.Add(it);
                if (name == "") menu.DropDownItems.Add(new ToolStripSeparator());
            }
            if (menu.DropDownItems.Count == 2) menu.DropDownItems.Add(new ToolStripMenuItem("None connected") { Enabled = false });
        }

        static void Save(string name, object v)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey)) k.SetValue(name, v);
        }

        static Icon MakeIcon(bool on)
        {
            using (Bitmap b = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.Clear(Color.FromArgb(32, 32, 36));
                    for (int i = 0; i < 4; i++) g.FillRectangle(Brushes.White, 2 + i * 7, 4, 6, 24);
                    g.FillRectangle(on ? Brushes.OrangeRed : Brushes.DimGray, 6, 4, 5, 14);
                    g.FillRectangle(on ? Brushes.OrangeRed : Brushes.DimGray, 20, 4, 5, 14);
                }
                return Icon.FromHandle(b.GetHicon());
            }
        }
    }
}
