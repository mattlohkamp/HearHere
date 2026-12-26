using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace HearHere
{
    // Shared look: one column of controls that sizes the window to fit.
    public class PlainWindow : Form
    {
        protected readonly TableLayoutPanel Body = new TableLayoutPanel();
        protected const int Wide = 380;

        protected PlainWindow(string title)
        {
            Text = title;
            Font = new Font("Segoe UI", 9.75f);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            BackColor = Color.White;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Body.AutoSize = true;
            Body.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Body.ColumnCount = 1;
            Body.Padding = new Padding(20, 16, 20, 16);
            Controls.Add(Body);
        }

        protected Label Line(string text, int above)
        {
            Label l = new Label { Text = text, AutoSize = true, MaximumSize = new Size(Wide, 0), Margin = new Padding(0, above, 0, 0), UseMnemonic = false };
            Body.Controls.Add(l);
            return l;
        }

        protected CheckBox Check(string text, int above, Action<bool> changed)
        {
            CheckBox c = new CheckBox { Text = text, AutoSize = true, Margin = new Padding(0, above, 0, 0) };
            c.Click += delegate { changed(c.Checked); };
            Body.Controls.Add(c);
            return c;
        }

        protected static Button MakeButton(string text, Action click)
        {
            Button b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(88, 30), Margin = new Padding(8, 0, 0, 0), UseVisualStyleBackColor = true };
            b.Click += delegate { click(); };
            return b;
        }

        protected void Buttons(params Button[] all)          // right to left
        {
            FlowLayoutPanel p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Anchor = AnchorStyles.Right, Margin = new Padding(0, 18, 0, 0), WrapContents = false };
            p.Controls.AddRange(all);
            Body.Controls.Add(p);
            AcceptButton = all[0];
            CancelButton = all[0];
        }
    }

    // Opens beside the clock, on top but without taking the keyboard, or whatever the user is typing could change a setting.
    public class TrayWindow : PlainWindow
    {
        protected TrayWindow() : base("HearHere") { StartPosition = FormStartPosition.Manual; }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8; return p; }      // topmost; Form.TopMost would activate it
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ActiveControl = (Control)AcceptButton;
            Rectangle a = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(a.Right - Width - 12, a.Bottom - Height - 12);
        }
    }

    // Shown when HearHere has started itself again after a crash.
    public sealed class CrashWindow : TrayWindow
    {
        public CrashWindow(App app)
        {
            Line("HearHere crashed, and has restarted", 0).Font = new Font("Segoe UI Semibold", 13f);
            Line("Reporting it on GitHub helps get it fixed. Your browser opens with the log copied, ready to paste. "
                + "Nothing is sent until you post it.", 8);
            Buttons(MakeButton("Close", Close), MakeButton("Report on GitHub", delegate { Log.Report(true); Close(); }), MakeButton("Show log", Log.Show));
        }
    }

    // Shown the first time only, since a program with just a tray icon otherwise seems not to have started.
    public sealed class WelcomeWindow : TrayWindow
    {
        public WelcomeWindow(App app)
        {
            Line("HearHere is running in the system tray", 0).Font = new Font("Segoe UI Semibold", 13f);
            Line("Press " + app.KeysName + " or click the icon, then select a sound file to hear it.", 8);
            CheckBox start = Check("Start with Windows", 16, delegate(bool on) { app.StartWithWindows = on; });
            start.Checked = app.StartWithWindows;
            Buttons(MakeButton("OK", Close), MakeButton("Settings", delegate { app.ShowSettings(); Close(); }));
        }
    }

    // Shows the current key binding, then whichever combination is pressed, until saved or canceled.
    public sealed class KeysWindow : PlainWindow
    {
        readonly App app;
        readonly Label title, keys, hint;
        readonly Button save;
        int chosen;

        public KeysWindow(App a) : base("Choose key binding")
        {
            app = a;
            title = Line("Current key binding", 0);
            keys = Line(app.KeysName, 4);
            keys.Font = new Font("Segoe UI Semibold", 18f);
            hint = Line("Press a new key combination.", 6);
            Line("If Windows or another program already uses it, HearHere overrides that while it's running.", 12).ForeColor = Color.DimGray;
            save = MakeButton("Save", delegate { app.KeyBinding = chosen; Close(); });
            save.Enabled = false;
            Button cancel = MakeButton("Cancel", Close);
            Buttons(cancel, save);
            AcceptButton = save;
            StartPosition = FormStartPosition.CenterParent;
        }

        void Pressed(int s)
        {
            bool ok = Shortcut.Allowed(s);
            title.Text = "New key binding";
            keys.Text = Shortcut.Name(s);
            hint.Text = ok ? "Save it, or press another." : "That would get in the way of typing. Add Win, Ctrl or Alt.";
            chosen = s;
            save.Enabled = ok;
        }

        // Listens only while this window is in front. The hook has its own thread, so hand over to this one.
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            app.CaptureKeys(delegate(int s) { try { BeginInvoke((Action)delegate { Pressed(s); }); } catch (InvalidOperationException) { } });
        }

        protected override void OnDeactivate(EventArgs e) { app.CaptureKeys(null); base.OnDeactivate(e); }
        protected override void OnFormClosed(FormClosedEventArgs e) { app.CaptureKeys(null); base.OnFormClosed(e); }
    }

    // Every change applies at once.
    public sealed class SettingsWindow : PlainWindow
    {
        readonly App app;
        readonly CheckBox play, velocity, start;
        readonly ComboBox output, device, octave, fade;
        readonly Label status, keys;
        readonly Timer refresh = new Timer { Interval = 500 };
        List<KeyValuePair<string, string>> devices, outputs;
        static readonly int[] ms = { 20, 150, 600, 2000 };

        public SettingsWindow(App a) : base("HearHere settings")
        {
            app = a;
            play = Check("Play a file when it's selected", 0, delegate(bool on) { app.AutoPlay = on; });
            keys = Line("", 14);
            Button choose = MakeButton("Choose key binding...", delegate
            {
                using (KeysWindow w = new KeysWindow(app)) w.ShowDialog(this);
                ShowKeys();
            });
            choose.Margin = new Padding(0, 6, 0, 0);
            Body.Controls.Add(choose);
            Line("Audio output", 14);
            output = Pick();
            output.DropDown += delegate { FillOutputs(); };
            output.SelectionChangeCommitted += delegate
            {
                KeyValuePair<string, string> d = outputs[output.SelectedIndex];
                if (d.Key != app.OutputDevice) app.SetOutput(d.Key, d.Value);
            };
            Line("MIDI keyboard", 12);
            device = Pick();
            device.DropDown += delegate { FillDevices(); };
            device.SelectionChangeCommitted += delegate { app.MidiDevice = devices[device.SelectedIndex].Key; };
            Line("Octave shift", 12);
            octave = Pick();
            for (int i = 4; i >= -4; i--)
                octave.Items.Add(i == 0 ? "None" : i.ToString("+0;-0") + (Math.Abs(i) == 1 ? " octave" : " octaves"));
            octave.SelectionChangeCommitted += delegate { app.Octaves = 4 - octave.SelectedIndex; };
            velocity = Check("Play softer notes more quietly (key velocity)", 12, delegate(bool on) { app.UseVelocity = on; });
            Line("Fade after key release", 14);
            fade = Pick();
            fade.Items.AddRange(new object[] { "Short (20 ms)", "Normal (150 ms)", "Long (600 ms)", "Very long (2 s)" });
            fade.SelectionChangeCommitted += delegate { app.ReleaseMs = ms[fade.SelectedIndex]; };
            start = Check("Start with Windows", 18, delegate(bool on) { app.StartWithWindows = on; });
            status = Line("", 16);
            status.ForeColor = Color.DimGray;
            LinkLabel link = new LinkLabel { Text = "HearHere " + App.Version + " on GitHub", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
            link.LinkClicked += delegate { try { Process.Start("https://github.com/mattlohkamp/HearHere"); } catch { } };
            Body.Controls.Add(link);
            LinkLabel report = new LinkLabel { Text = "Report a problem", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
            report.LinkClicked += delegate { Log.Report(false); };
            Body.Controls.Add(report);
            LinkLabel log = new LinkLabel { Text = "Show log", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
            log.LinkClicked += delegate { Log.Show(); };
            Body.Controls.Add(log);
            Buttons(MakeButton("Close", Hide));
            refresh.Tick += delegate { status.Text = app.Status; };
            VisibleChanged += delegate { refresh.Enabled = Visible; };
            StartPosition = FormStartPosition.CenterScreen;
        }

        ComboBox Pick()
        {
            ComboBox c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Wide, Margin = new Padding(0, 4, 0, 0) };
            Body.Controls.Add(c);
            return c;
        }

        void FillDevices()
        {
            devices = app.Devices();
            device.Items.Clear();
            foreach (KeyValuePair<string, string> d in devices) device.Items.Add(d.Value);
            device.SelectedIndex = devices.FindIndex(delegate(KeyValuePair<string, string> d) { return d.Key == app.MidiDevice; });
        }

        void ShowKeys() { keys.Text = "Turn audition mode on or off:  " + app.KeysName; }

        void FillOutputs()
        {
            outputs = app.Outputs();
            output.Items.Clear();
            foreach (KeyValuePair<string, string> d in outputs) output.Items.Add(d.Value);
            output.SelectedIndex = outputs.FindIndex(delegate(KeyValuePair<string, string> d) { return d.Key == app.OutputDevice; });
        }

        public void Open()
        {
            ShowKeys();
            FillOutputs();
            FillDevices();
            octave.SelectedIndex = 4 - app.Octaves;
            velocity.Checked = app.UseVelocity;
            play.Checked = app.AutoPlay;
            fade.SelectedIndex = Array.IndexOf(ms, app.ReleaseMs);
            start.Checked = app.StartWithWindows;
            status.Text = app.Status;
            Show();
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }       // kept for next time
            base.OnFormClosing(e);
        }
    }
}
