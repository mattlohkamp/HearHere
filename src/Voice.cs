using System;

namespace HearHere
{
    public sealed class Voice
    {
        const int Zeros = 8, Res = 1024;
        static readonly float[] Kernel = MakeKernel();

        readonly Sample s;
        public readonly int Note;
        const float Gain = 0.6f;     // leaves headroom for chords
        readonly float level = 1;
        double pos;
        int end;                     // frames available to this Mix; grows or shrinks while a file is still loading
        bool looped;                 // forward loop has wrapped at least once
        double env = 1;
        double envMul = 1;
        public bool KeyDown = true, Releasing, Done;
        public readonly bool Preview;    // plays by itself, at the file's own pitch
        double secondsLeft = double.MaxValue;

        public Voice(Sample sample, int note, float level)
        {
            s = sample;
            this.level = level;
            Note = note;
        }

        public Voice(Sample sample)
        {
            s = sample;
            Note = -1;
            Preview = true;
            // Unlooped files stop by themselves. Looped ones get one full pass, or 2 s if they are tiny.
            if (s.Loop != LoopKind.None) secondsLeft = Math.Max(2.0, (double)s.Frames / s.Rate);
        }

        static float[] MakeKernel()
        {
            float[] k = new float[Zeros * Res + 2];
            double norm = Bessel(8.0);
            for (int i = 0; i < Zeros * Res; i++)
            {
                double x = (double)i / Res, r = x / Zeros;
                double sinc = i == 0 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);
                k[i] = (float)(sinc * Bessel(8.0 * Math.Sqrt(1 - r * r)) / norm);
            }
            return k;
        }

        static double Bessel(double x)
        {
            double sum = 1, t = 1;
            for (int i = 1; i < 40; i++) { t *= x * x / (4.0 * i * i); sum += t; }
            return sum;
        }

        public void Release(double seconds, int rate)
        {
            Releasing = true;
            envMul = Math.Exp(-6.9 / (Math.Max(0.002, seconds) * rate));
        }

        // Which source frame the playhead reads at position k, or -1 for silence.
        int Map(long k)
        {
            if (s.Loop == LoopKind.None) return k >= 0 && k < end ? (int)k : -1;
            long a = s.LoopStart, b = s.LoopEnd, len = b - a + 1;
            if (s.Loop == LoopKind.Forward)
            {
                if (looped || k > b) { long m = (k - a) % len; if (m < 0) m += len; return (int)(a + m); }
                return k >= 0 ? (int)k : -1;
            }
            if (k < 0) return -1;
            if (k <= b) return (int)k;
            if (s.Loop == LoopKind.PingPong)
            {
                long p = (k - a) % (2 * len - 2);
                return (int)(p < len ? a + p : a + 2 * len - 2 - p);
            }
            return (int)(b - (k - b - 1) % len);   // backward
        }

        public void Mix(float[] outL, float[] outR, int frames, int rate, double bend)
        {
            double step = (double)s.Rate / rate * Math.Pow(2, ((Preview ? 0 : Note - s.Root) + bend) / 12.0);
            // When pitching up, widen the filter so it also removes what would alias.
            double scale = Math.Min(16, Math.Max(1, step));
            double half = Zeros * scale, tab = Res / scale;
            float[] L = s.L, R = s.R, K = Kernel;
            end = Math.Min(L.Length, R.Length);
            bool stereo = !object.ReferenceEquals(L, R);
            bool fwd = s.Loop == LoopKind.Forward;
            double loopLen = s.LoopEnd - s.LoopStart + 1;

            secondsLeft -= (double)frames / rate;
            if (secondsLeft <= 0 && !Releasing) Release(0.3, rate);

            for (int n = 0; n < frames; n++)
            {
                long lo = (long)Math.Ceiling(pos - half), hi = (long)Math.Floor(pos + half);
                long okLo = fwd && looped ? s.LoopStart : 0;
                long okHi = s.Loop == LoopKind.None ? end - 1 : s.LoopEnd;
                bool direct = lo >= okLo && hi <= okHi;
                float sl = 0, sr = 0;
                for (long k = lo; k <= hi; k++)
                {
                    int i = direct ? (int)k : Map(k);
                    if (i < 0) continue;
                    double d = Math.Abs(k - pos) * tab;
                    int di = (int)d;
                    float f = (float)(d - di);
                    float w = K[di] + (K[di + 1] - K[di]) * f;
                    sl += L[i] * w;
                    if (stereo) sr += R[i] * w;
                }
                if (!stereo) sr = sl;
                float g = (float)(Gain * level * env / scale);
                outL[n] += sl * g;
                outR[n] += sr * g;

                pos += step;
                if (Releasing)
                {
                    env *= envMul;
                    if (env < 0.001) { Done = true; return; }
                }
                if (s.Loop == LoopKind.None) { if (pos >= end) { Done = true; return; } }
                else if (fwd && pos >= s.LoopEnd + 1.0)
                {
                    pos = s.LoopStart + (pos - s.LoopStart) % loopLen;
                    looped = true;
                }
            }
        }
    }
}
