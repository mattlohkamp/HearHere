// Loads every file in a folder made by make_audio_fixtures.py and checks length, pitch, level and channels.
// Exits with the number of failures. "FormatLoad au 0 3" runs the first third, so parts can run side by side.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using HearHere;

class FormatLoad
{
    // Level of one frequency over a second in the middle, where 1 is full scale.
    static double Tone(float[] x, int rate, double hz)
    {
        double a = 0, b = 0;
        int from = x.Length / 2, n = Math.Min(rate, x.Length - from);
        for (int i = 0; i < n; i++) { a += x[from + i] * Math.Cos(2 * Math.PI * hz * i / rate); b += x[from + i] * Math.Sin(2 * Math.PI * hz * i / rate); }
        return 2 * Math.Sqrt(a * a + b * b) / n;
    }

    static string Test(string f, out string info)
    {
        string name = Path.GetFileName(f);
        bool bad = name.StartsWith("bad"), mono = name.Contains("mono"), isLong = name.StartsWith("long"), loop = name.StartsWith("loop");
        Stopwatch w = Stopwatch.StartNew();
        info = "";
        Sample s;
        try { s = Formats.Load(f); }
        catch (Exception e) { info = e.Message; return bad ? null : "did not load"; }
        long ready = w.ElapsedMilliseconds;
        if (s.Finish != null)                            // as in the app: played while the rest loads
        {
            Engine en = new Engine();
            en.Rate = 44100;
            en.Preview(s);
            en.NoteOn(s, 96);
            bool done = false;
            string crash = null;
            Thread t = new Thread(delegate()
            {
                float[] l = new float[441], r = new float[441];
                try { while (!Volatile.Read(ref done)) en.Render(l, r, 441); } catch (Exception e) { crash = e.ToString(); }
            });
            t.Start();
            s.Finish(delegate { return false; });
            Volatile.Write(ref done, true);
            t.Join();
            if (crash != null) return "crashed while loading: " + crash;
        }
        info = s.Frames + " frames at " + s.Rate + ", ready " + ready + " ms, all " + w.ElapsedMilliseconds + " ms";
        try { using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } } catch (IOException) { return "file left open"; }
        if (s.L.Length != s.R.Length) return "channels differ in length";
        if (bad) return null;
        if (loop)
        {
            LoopKind k = name.Contains("ping") ? LoopKind.PingPong : LoopKind.Forward;
            return s.Loop == k && s.LoopStart == 1000 && s.LoopEnd == 1999 && Math.Abs(s.Root - 56.75) < 1e-9 && s.Rate == 44100 ? null : "wrong loop or root";
        }
        double want = isLong ? 480 : 10, secs = (double)s.Frames / s.Rate;
        if (Math.Abs(secs - want) > 0.15) return "lasts " + secs.ToString("0.00") + " s";
        double left = Tone(s.L, s.Rate, 441), right = Tone(s.R, s.Rate, mono ? 441 : 882), leak = mono ? 0 : Tone(s.L, s.Rate, 882);
        if (Math.Abs(left - 0.5) > 0.03 || Math.Abs(right - 0.5) > 0.03 || leak > 0.01) return "levels " + left.ToString("0.000") + " " + right.ToString("0.000") + ", leak " + leak.ToString("0.000");
        return null;
    }

    static int Main(string[] a)
    {
        int failed = 0, n = 0, seen = 0, part = a.Length > 2 ? int.Parse(a[1]) : 0, parts = a.Length > 2 ? int.Parse(a[2]) : 1;
        Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        foreach (string f in Directory.GetFiles(a[0]))
        {
            if (seen++ % parts != part) continue;
            string info, e = Test(f, out info);
            n++;
            if (e != null) failed++;
            Console.WriteLine((e == null ? "pass  " : "FAIL  ") + Path.GetFileName(f) + ": " + (e == null ? "" : e + ". ") + info);
        }
        Console.WriteLine(n + " files, " + failed + " failed");
        return failed;
    }
}
