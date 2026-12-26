// Crashes the app on purpose, to check that it restarts and offers to report it. "Crash ui" fails on the main thread,
// "Crash back" on another. Set HEARHERE_TEST=Test first. Close it with "Crash --exit".
using System;
using System.Reflection;
using System.Threading;
using HearHere;

class Crash
{
    static void Boom() { throw new InvalidOperationException("made up, for a test"); }

    [STAThread]
    static void Main(string[] a)
    {
        if (a.Length > 0 && a[0] == "back") new Thread(delegate() { Thread.Sleep(1500); Boom(); }).Start();
        DateTime began = DateTime.UtcNow;
        if (a.Length > 0 && a[0] == "ui")
            System.Windows.Forms.Application.Idle += delegate { if ((DateTime.UtcNow - began).TotalSeconds > 1.5) Boom(); };
        typeof(Program).GetMethod("Main", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { a });
    }
}
