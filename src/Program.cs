using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace HearHere
{
    static class Program
    {
        // Names everything kept outside the program. Tests set the variable, to stay apart from an installed copy.
        public static readonly string Id = "HearHere" + Environment.GetEnvironmentVariable("HEARHERE_TEST");
        public static readonly string ShowName = Id + ".Show", ExitName = Id + ".Exit";
        public const string SignInArg = "--at-sign-in", CrashArg = "--after-crash";

        // Only one copy runs. Starting another opens the first one's settings, or with --exit, closes it.
        [STAThread]
        static void Main(string[] args)
        {
            bool crashed = Array.IndexOf(args, CrashArg) >= 0;
            bool exit = Array.IndexOf(args, "--exit") >= 0, first;
            using (Mutex one = new Mutex(true, Id + ".SingleInstance", out first))
            {
                if (!first && crashed) try { first = one.WaitOne(5000); } catch (AbandonedMutexException) { first = true; }
                if (!first)
                {
                    try { EventWaitHandle.OpenExisting(exit ? ExitName : ShowName).Set(); }
                    catch (WaitHandleCannotBeOpenedException) { }
                    if (exit) try { one.WaitOne(5000); } catch (AbandonedMutexException) { }     // until it has closed
                    return;
                }
                if (exit) return;
                try { Native.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);     // all go to Crashed
                DateTime began = DateTime.UtcNow;
                AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e)
                {
                    // Start again and offer to report it, unless that would go round in circles.
                    bool again = !crashed || (DateTime.UtcNow - began).TotalSeconds > 60;
                    Log.Write("CRASH " + e.ExceptionObject + (again ? "\r\nHearHere restarts" : "\r\nCrashed again soon after, so HearHere stays closed"));
                    if (again) try { Process.Start(Application.ExecutablePath, CrashArg); } catch { }
                    Environment.Exit(1);
                };
                Log.Start(args);
                Application.Run(new App(crashed || Array.IndexOf(args, SignInArg) >= 0, crashed));
                Log.Stop();
            }
        }
    }
}
