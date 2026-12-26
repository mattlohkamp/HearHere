using System;
using System.IO;
using System.Text;

namespace HearHere
{
    // WAV, with the root note and loop points from its "smpl", "inst" and "acid" chunks.
    public static class Wav
    {
        public static Sample Load(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                       FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            {
                BinaryReader br = new BinaryReader(fs);
                if (fs.Length < 12 || Tag(br) != "RIFF") throw new InvalidDataException("not a RIFF WAV file");
                br.ReadUInt32();
                if (Tag(br) != "WAVE") throw new InvalidDataException("not a WAV file");

                int fmt = 0, ch = 0, bits = 0, align = 0, rate = 0;
                long dataPos = -1, dataLen = 0;
                byte[] smpl = null, inst = null, acid = null;

                while (fs.Position + 8 <= fs.Length)
                {
                    string id = Tag(br);
                    long len = br.ReadUInt32();
                    long start = fs.Position;
                    long have = Math.Min(len, fs.Length - start);
                    if (id == "fmt " && have >= 16)
                    {
                        byte[] f = br.ReadBytes((int)Math.Min(have, 64));
                        fmt = BitConverter.ToUInt16(f, 0);
                        ch = BitConverter.ToUInt16(f, 2);
                        rate = BitConverter.ToInt32(f, 4);
                        align = BitConverter.ToUInt16(f, 12);
                        bits = BitConverter.ToUInt16(f, 14);
                        if (fmt == 0xFFFE && f.Length >= 26) fmt = BitConverter.ToUInt16(f, 24);
                    }
                    else if (id == "data" && dataPos < 0) { dataPos = start; dataLen = have; }
                    else if (id == "smpl") smpl = br.ReadBytes((int)Math.Min(have, 65536));
                    else if (id == "inst") inst = br.ReadBytes((int)Math.Min(have, 64));
                    else if (id == "acid") acid = br.ReadBytes((int)Math.Min(have, 64));
                    long next = start + len + (len & 1);
                    if (next > fs.Length) break;
                    fs.Position = next;
                }

                if (dataPos < 0 || ch < 1 || rate < 1) throw new InvalidDataException("no audio data found");
                bool pcm = fmt == 1 && (bits == 8 || bits == 16 || bits == 24 || bits == 32);
                bool flt = fmt == 3 && (bits == 32 || bits == 64);
                if (!pcm && !flt) throw new InvalidDataException("compressed WAV (format " + fmt + ") is not supported");
                int bps = bits / 8;
                if (align < bps * ch) align = bps * ch;
                long frames = dataLen / align;
                if (frames < 1) throw new InvalidDataException("the file has no audio");
                if (frames > Sample.MaxFrames) throw new InvalidDataException("too long to audition");

                Sample s = new Sample();
                s.Path = path;
                s.Rate = rate;
                s.L = new float[frames];
                s.R = ch > 1 ? new float[frames] : s.L;
                fs.Position = dataPos;
                byte[] buf = new byte[align * 8192];
                int n = 0;
                while (n < frames)
                {
                    int want = (int)Math.Min(8192, frames - n) * align, got = 0;
                    while (got < want)
                    {
                        int r = fs.Read(buf, got, want - got);
                        if (r <= 0) throw new EndOfStreamException("file ended early");
                        got += r;
                    }
                    for (int o = 0; o < want; o += align, n++)
                    {
                        s.L[n] = Sample.Decode(buf, o, bits, flt);
                        if (ch > 1) s.R[n] = Sample.Decode(buf, o + bps, bits, flt);
                    }
                }

                // Root note: smpl first, then inst, then acid.
                if (smpl != null && smpl.Length >= 36)
                {
                    uint note = BitConverter.ToUInt32(smpl, 12);
                    if (note <= 127)
                    {
                        s.Root = note + BitConverter.ToUInt32(smpl, 16) / 4294967296.0;
                        s.RootFromFile = true;
                    }
                    uint loops = BitConverter.ToUInt32(smpl, 28);
                    if (loops > 0 && smpl.Length >= 60)
                    {
                        uint type = BitConverter.ToUInt32(smpl, 40);
                        long a = BitConverter.ToUInt32(smpl, 44), b = BitConverter.ToUInt32(smpl, 48);
                        if (b > frames - 1) b = frames - 1;
                        if (a < b)
                        {
                            s.LoopStart = (int)a;
                            s.LoopEnd = (int)b;
                            s.Loop = type == 1 ? LoopKind.PingPong : type == 2 ? LoopKind.Backward : LoopKind.Forward;
                        }
                    }
                }
                else if (inst != null && inst.Length >= 2 && inst[0] <= 127)
                {
                    s.Root = inst[0] - (sbyte)inst[1] / 100.0;
                    s.RootFromFile = true;
                }
                else if (acid != null && acid.Length >= 6 && (acid[0] & 2) != 0 && acid[4] <= 127)
                {
                    s.Root = acid[4];
                    s.RootFromFile = true;
                }
                return s;
            }
        }

        static string Tag(BinaryReader br) { return Encoding.ASCII.GetString(br.ReadBytes(4)); }
    }
}
