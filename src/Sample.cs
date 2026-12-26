using System;

namespace HearHere
{
    public enum LoopKind { None, Forward, PingPong, Backward }

    public sealed class Sample
    {
        public string Path;
        public string Key;
        public float[] L, R;
        public int Rate;
        public double Root = 60;           // MIDI note, may be fractional
        public bool RootFromFile;
        public LoopKind Loop = LoopKind.None;
        public int LoopStart, LoopEnd;     // LoopEnd is inclusive, as in the smpl chunk
        public int Frames { get { return L.Length; } }
        public bool IsVgm;
        public Action<Func<bool>> Finish;  // renders the rest after playback may start; stops when told to

        public const long MaxFrames = 60000000;   // about 20 minutes at 48 kHz

        public static float Decode(byte[] b, int o, int bits, bool flt)
        {
            float v;
            if (flt) v = bits == 32 ? BitConverter.ToSingle(b, o) : (float)BitConverter.ToDouble(b, o);
            else if (bits == 16) v = (short)(b[o] | b[o + 1] << 8) / 32768f;
            else if (bits == 24) v = (b[o] << 8 | b[o + 1] << 16 | b[o + 2] << 24) / 2147483648f;
            else if (bits == 32) v = BitConverter.ToInt32(b, o) / 2147483648f;
            else v = (b[o] - 128) / 128f;
            return float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;
        }
    }
}
