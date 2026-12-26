using System;
using System.Collections.Generic;
using System.Threading;

namespace HearHere
{
    public sealed class Engine
    {
        const int MaxVoices = 32;
        readonly object gate = new object();
        readonly List<Voice> voices = new List<Voice>();
        bool pedal;
        double bend;
        public volatile int Rate = 48000;
        public double ReleaseSeconds = 0.15;
        public readonly AutoResetEvent Wake = new AutoResetEvent(false);

        public void NoteOn(Sample s, int note) { NoteOn(s, note, 1); }

        public void NoteOn(Sample s, int note, float level)
        {
            lock (gate)
            {
                foreach (Voice v in voices)
                    if ((v.Note == note || v.Preview) && !v.Releasing) v.Release(0.03, Rate);
                if (voices.Count >= MaxVoices) voices.RemoveAt(0);
                voices.Add(new Voice(s, note, level));
            }
            Wake.Set();
        }

        // Stops the running preview and, unless s is null, starts the next one.
        public void Preview(Sample s)
        {
            lock (gate)
            {
                foreach (Voice v in voices)
                    if (v.Preview && !v.Releasing) v.Release(0.02, Rate);
                if (voices.Count >= MaxVoices) voices.RemoveAt(0);
                if (s != null) voices.Add(new Voice(s));
            }
            if (s != null) Wake.Set();
        }

        public void NoteOff(int note)
        {
            lock (gate)
                foreach (Voice v in voices)
                    if (v.Note == note && v.KeyDown)
                    {
                        v.KeyDown = false;
                        if (!pedal && !v.Releasing) v.Release(ReleaseSeconds, Rate);
                    }
        }

        public void Pedal(bool down)
        {
            lock (gate)
            {
                pedal = down;
                if (!down)
                    foreach (Voice v in voices)
                        if (!v.KeyDown && !v.Releasing) v.Release(ReleaseSeconds, Rate);
            }
        }

        public void Bend(double semitones) { lock (gate) bend = semitones; }

        public void AllOff()
        {
            lock (gate)
            {
                pedal = false;
                bend = 0;
                foreach (Voice v in voices)
                {
                    v.KeyDown = false;
                    if (!v.Releasing) v.Release(Math.Min(0.15, ReleaseSeconds), Rate);
                }
            }
        }

        public bool Active { get { lock (gate) return voices.Count > 0; } }

        public void Render(float[] l, float[] r, int frames)
        {
            Array.Clear(l, 0, frames);
            Array.Clear(r, 0, frames);
            lock (gate)
            {
                foreach (Voice v in voices) v.Mix(l, r, frames, Rate, bend);
                voices.RemoveAll(delegate(Voice v) { return v.Done; });
            }
            for (int i = 0; i < frames; i++) { l[i] = Limit(l[i]); r[i] = Limit(r[i]); }
        }

        // Untouched below 0.8, then bends smoothly so big chords never clip.
        static float Limit(float x)
        {
            float a = Math.Abs(x);
            if (a <= 0.8f) return x;
            float y = 0.8f + 0.2f * (float)Math.Tanh((a - 0.8f) / 0.2f);
            return x < 0 ? -y : y;
        }
    }
}
