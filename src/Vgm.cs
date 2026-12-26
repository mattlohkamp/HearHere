using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace HearHere
{
    // Optional: VGM files are only offered when vgmrender.exe is in the same folder. See native/README.md.
    public static class Vgm
    {
        static readonly string Renderer = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vgmrender.exe");
        public static readonly bool Available = File.Exists(Renderer);

        static Process renderer;             // at most one at a time matters: the newest

        // Ends a render that is no longer wanted, even one stuck on a damaged file.
        public static void Cancel()
        {
            Process p = Interlocked.Exchange(ref renderer, null);
            if (p != null) Kill(p);
        }

        static void Kill(Process p) { try { p.Kill(); } catch { } }

        static int ReadFully(Stream st, byte[] b, int want)
        {
            int got = 0, n;
            while (got < want && (n = st.Read(b, got, want - got)) > 0) got += n;
            return got;
        }

        public static Sample Load(string path)
        {
            const int rate = 44100, first = rate / 4, cap = rate * 480;   // at most 8 minutes in memory
            byte[] data;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (fs.Length > 64 << 20) throw new InvalidDataException("file is too big");
                data = new byte[fs.Length];
                ReadFully(fs, data, data.Length);
            }
            ProcessStartInfo si = new ProcessStartInfo(Renderer);
            si.UseShellExecute = false;
            si.CreateNoWindow = true;
            si.RedirectStandardInput = si.RedirectStandardOutput = true;
            // .NET writes this encoding's byte order mark into the pipe first, which spoils the file when Windows
            // is set to UTF-8. This one has no mark, and unlike UTF-8 can be set without a console.
            Console.InputEncoding = new UnicodeEncoding(false, false);
            Process proc = Process.Start(si);
            Process old = Interlocked.Exchange(ref renderer, proc);
            if (old != null) Kill(old);
            try
            {
                Stream audio = proc.StandardOutput.BaseStream;
                byte[] buf = new byte[4096 * 8];
                try
                {
                    proc.StandardInput.BaseStream.Write(data, 0, data.Length);
                    proc.StandardInput.Close();
                }
                catch (IOException) { }              // it gave up early; the check below reports it
                if (ReadFully(audio, buf, 12) < 12 || Encoding.ASCII.GetString(buf, 0, 4) != "VGMR")
                    throw new InvalidDataException("not a playable VGM file");
                int total = BitConverter.ToInt32(buf, 4), loop = BitConverter.ToInt32(buf, 8), frames = total;
                Sample s = new Sample();
                if (total > cap) frames = cap;
                else if (total > 0 && loop > 1 && loop <= total)
                {
                    // Render the loop twice and repeat the second pass, so notes ringing over the seam are kept.
                    bool twice = (long)total + loop <= cap;
                    frames = twice ? total + loop : total;
                    s.Loop = LoopKind.Forward;
                    s.LoopStart = frames - loop;
                    s.LoopEnd = frames - 1;
                }
                if (frames < 1) throw new InvalidDataException("the file has no audio");
                s.Path = path;
                s.Rate = rate;
                s.IsVgm = true;
                s.L = new float[frames];
                s.R = new float[frames];
                int pos = 0;
                Func<int, bool> read = delegate(int upTo)        // false when there is no more
                {
                    while (pos < upTo)
                    {
                        int want = Math.Min(4096, frames - pos), n = ReadFully(audio, buf, want * 8) / 8;
                        // VGM output leaves a lot of headroom; +6 dB puts it nearer to typical WAVs.
                        for (int i = 0; i < n; i++)
                        {
                            s.L[pos + i] = BitConverter.ToSingle(buf, i * 8) * 2;
                            s.R[pos + i] = BitConverter.ToSingle(buf, i * 8 + 4) * 2;
                        }
                        pos += n;
                        if (n < want) return false;
                    }
                    return true;
                };
                Action end = delegate
                {
                    Kill(proc);
                    Interlocked.CompareExchange(ref renderer, null, proc);
                    proc.Dispose();
                    Smooth(s.L, s);
                    Smooth(s.R, s);
                };
                if (!read(Math.Min(first, frames)) || pos >= frames) end();
                else s.Finish = delegate(Func<bool> stop)
                {
                    while (pos < frames && !stop() && read(Math.Min(frames, pos + 16384))) { }
                    end();
                };
                return s;
            }
            catch
            {
                Kill(proc);
                Interlocked.CompareExchange(ref renderer, null, proc);
                proc.Dispose();
                throw;
            }
        }

        // Chips do not restart in phase, so blend the last 10 ms of a loop into the audio that leads up to
        // its start. Without a loop, fade the last 5 ms, since files may stop in mid-note.
        static void Smooth(float[] x, Sample s)
        {
            int n = x.Length;
            if (s.Loop == LoopKind.None)
            {
                int f = Math.Min(220, n);
                for (int i = 0; i < f; i++) x[n - 1 - i] *= (float)i / f;
                return;
            }
            int c = Math.Min(441, Math.Min((s.LoopEnd - s.LoopStart + 1) / 2, s.LoopStart));
            for (int i = 0; i < c; i++)
            {
                float w = (i + 1f) / (c + 1f);
                int o = s.LoopEnd + 1 - c + i;
                x[o] = x[o] * (1 - w) + x[s.LoopStart - c + i] * w;
            }
        }
    }
}
