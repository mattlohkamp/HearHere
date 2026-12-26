using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace HearHere
{
    // A small log on this PC, for problem reports. It never holds names or folders of the user's files, and
    // goes nowhere unless the user posts it.
    public static class Log
    {
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Program.Id);
        public static readonly string File = Path.Combine(Folder, "log.txt");
        const int MaxBytes = 200000;
        const string Closed = "Closed";
        static readonly object gate = new object();
        static readonly HashSet<string> seen = new HashSet<string>();

        public static void Write(string text)
        {
            try
            {
                lock (gate)
                {
                    Directory.CreateDirectory(Folder);
                    FileInfo f = new FileInfo(File);
                    if (f.Exists && f.Length > MaxBytes)             // keep the newer half
                    {
                        string all = System.IO.File.ReadAllText(File);
                        System.IO.File.WriteAllText(File, all.Substring(all.IndexOf('\n', all.Length / 2) + 1));
                    }
                    System.IO.File.AppendAllText(File, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss  ", CultureInfo.InvariantCulture) + Clean(text) + "\r\n");
                }
            }
            catch { }                                                // a log must never be the problem
        }

        // For things that can repeat many times a second.
        public static void Once(string text)
        {
            lock (gate) if (seen.Count > 500 || !seen.Add(text)) return;
            Write(text);
        }

        static string Clean(string s)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return home.Length > 3 ? Replace(s, home, "<user folder>") : s;
        }

        static string Replace(string s, string what, string with)
        {
            for (int i; (i = s.IndexOf(what, StringComparison.OrdinalIgnoreCase)) >= 0; ) s = s.Substring(0, i) + with + s.Substring(i + what.Length);
            return s;
        }

        // Why a file would not load, without saying which.
        public static void LoadFailed(string path, Exception e)
        {
            string text = Replace(Replace(e.GetType().Name + ": " + e.Message, path, "<file>"), Path.GetFileName(path), "<file>");
            Once("Could not load a " + Path.GetExtension(path).ToLowerInvariant() + " file. " + text);
        }

        public static void Start(string[] args)
        {
            string last = Tail(1);
            if (last != "" && !last.EndsWith(Closed) && !last.EndsWith("HearHere restarts"))
                Write("The last run ended without closing: a crash, a forced stop, or Windows shutting down");
            string build = "", net = "";
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    build = k.GetValue("EditionID") + " " + k.GetValue("DisplayVersion") + " build " + k.GetValue("CurrentBuildNumber") + "." + k.GetValue("UBR");
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full")) net = k.GetValue("Version") as string;
            }
            catch { }
            Write("HearHere " + App.Version + " started" + (args.Length > 0 ? " " + string.Join(" ", args) : "") + " | Windows " + build + " | .NET " + net
                + " | " + CultureInfo.InstalledUICulture.Name + " | " + Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE")
                + " | " + Screen.AllScreens.Length + " screens, main " + Screen.PrimaryScreen.Bounds.Width + "x" + Screen.PrimaryScreen.Bounds.Height);
        }

        public static void Stop() { Write(Closed); }

        public static string Tail(int lines)
        {
            try
            {
                string[] all = System.IO.File.ReadAllLines(File);
                int from = Math.Max(0, all.Length - lines);
                return string.Join("\r\n", all, from, all.Length - from);
            }
            catch { return ""; }
        }

        public static void Show()
        {
            try { Process.Start("notepad.exe", "\"" + File + "\""); } catch { }
        }

        // Opens a new issue in the browser, with the end of the log on the clipboard: it is too long for a link.
        public static void Report(bool crash)
        {
            try { Clipboard.SetText("```\r\n" + Tail(150) + "\r\n```"); } catch { }
            string body = "**What happened?**\n\n\n**What were you doing at the time?**\n\n\n**Log** (already copied: click below and press Ctrl+V. Please look it over before posting.)\n\n";
            string url = "https://github.com/mattlohkamp/HearHere/issues/new?title=" + Uri.EscapeDataString(crash ? "Crash in " + App.Version + ": " : App.Version + ": ")
                + "&body=" + Uri.EscapeDataString(body);
            try { Process.Start(url); } catch (Exception e) { Write("Could not open the browser. " + e.Message); }
        }
    }
}
