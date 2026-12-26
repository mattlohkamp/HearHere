using System;
using System.IO;
using System.Text;

namespace HearHere
{
    // AIFF and uncompressed AIFF-C, with the root note and sustain loop from the "INST" chunk.
    public static class Aiff
    {
        static int U16(byte[] b, int o) { return b[o] << 8 | b[o + 1]; }
        static long U32(byte[] b, int o) { return (long)U16(b, o) << 16 | (uint)U16(b, o + 2); }

        // The sample rate is stored as an 80-bit float.
        static double Extended(byte[] b, int o)
        {
            int e = U16(b, o) & 0x7FFF;
            return (U32(b, o + 2) * 4294967296.0 + U32(b, o + 6)) * Math.Pow(2, e - 16383 - 63);
        }

        public static Sample Load(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            {
                BinaryReader br = new BinaryReader(fs);
                byte[] h = br.ReadBytes(12);
                string form = h.Length < 12 ? "" : Encoding.ASCII.GetString(h, 0, 4) + Encoding.ASCII.GetString(h, 8, 4);
                if (form != "FORMAIFF" && form != "FORMAIFC") throw new InvalidDataException("not an AIFF file");

                byte[] comm = null, inst = null, mark = null;
                long dataPos = -1, dataLen = 0;
                while (fs.Position + 8 <= fs.Length)
                {
                    h = br.ReadBytes(8);
                    string id = Encoding.ASCII.GetString(h, 0, 4);
                    long len = U32(h, 4), start = fs.Position, have = Math.Min(len, fs.Length - start);
                    if (id == "COMM") comm = br.ReadBytes((int)Math.Min(have, 64));
                    else if (id == "INST") inst = br.ReadBytes((int)Math.Min(have, 64));
                    else if (id == "MARK") mark = br.ReadBytes((int)Math.Min(have, 65536));
                    else if (id == "SSND" && have >= 8 && dataPos < 0)
                    {
                        long offset = U32(br.ReadBytes(4), 0);
                        dataPos = start + 8 + offset;
                        dataLen = have - 8 - offset;
                    }
                    long next = start + len + (len & 1);
                    if (next > fs.Length) break;
                    fs.Position = next;
                }

                if (comm == null || comm.Length < 18 || dataPos < 0) throw new InvalidDataException("no audio data found");
                int ch = U16(comm, 0), bits = (U16(comm, 6) + 7) / 8 * 8;
                double rate = Extended(comm, 8);
                string kind = form == "FORMAIFC" && comm.Length >= 22 ? Encoding.ASCII.GetString(comm, 18, 4) : "NONE";
                bool flt = kind == "fl32" || kind == "FL32" || kind == "fl64" || kind == "FL64", little = kind == "sowt";
                if (flt) bits = kind.EndsWith("32") ? 32 : 64;
                if (!flt && !little && kind != "NONE" && kind != "twos" && kind != "in24" && kind != "in32")
                    throw new InvalidDataException("compressed AIFF (" + kind + ") is not supported");
                if (ch < 1 || !(rate >= 1 && rate < 10000000) || bits < 8 || (!flt && bits > 32)) throw new InvalidDataException("unusual audio format");
                int bytes = bits / 8, align = bytes * ch;
                long frames = Math.Min(U32(comm, 2), dataLen / align);
                if (frames < 1) throw new InvalidDataException("the file has no audio");
                if (frames > Sample.MaxFrames) throw new InvalidDataException("too long to audition");

                Sample s = new Sample();
                s.Path = path;
                s.Rate = (int)Math.Round(rate);
                s.L = new float[frames];
                s.R = ch > 1 ? new float[frames] : s.L;
                fs.Position = dataPos;
                for (int n = 0; n < frames; )
                {
                    byte[] buf = br.ReadBytes((int)Math.Min(8192, frames - n) * align);
                    if (buf.Length < align) throw new EndOfStreamException("file ended early");
                    if (!little)
                        for (int o = 0; o + bytes <= buf.Length; o += bytes) Array.Reverse(buf, o, bytes);
                    if (bits == 8)                       // signed here, unsigned in WAV
                        for (int o = 0; o < buf.Length; o++) buf[o] ^= 0x80;
                    for (int o = 0; o + align <= buf.Length; o += align, n++)
                    {
                        s.L[n] = Sample.Decode(buf, o, bits, flt);
                        if (ch > 1) s.R[n] = Sample.Decode(buf, o + bytes, bits, flt);
                    }
                }

                if (inst != null && inst.Length >= 14)
                {
                    if (inst[0] <= 127)
                    {
                        s.Root = inst[0] - (sbyte)inst[1] / 100.0;
                        s.RootFromFile = true;
                    }
                    // Markers sit between frames, so the last frame of the loop is the one before its end.
                    int mode = U16(inst, 8);
                    long a = Marker(mark, U16(inst, 10)), b = Marker(mark, U16(inst, 12)) - 1;
                    if (b > frames - 1) b = frames - 1;
                    if ((mode == 1 || mode == 2) && a >= 0 && a < b)
                    {
                        s.Loop = mode == 2 ? LoopKind.PingPong : LoopKind.Forward;
                        s.LoopStart = (int)a;
                        s.LoopEnd = (int)b;
                    }
                }
                return s;
            }
        }

        static long Marker(byte[] m, int id)
        {
            if (m == null || m.Length < 2) return -1;
            int count = U16(m, 0);
            for (int o = 2; count > 0 && o + 7 <= m.Length; count--)
            {
                if (U16(m, o) == id) return U32(m, o + 2);
                o += 6 + (m[o + 6] + 2) / 2 * 2;         // the name, padded to an even length
            }
            return -1;
        }
    }
}
