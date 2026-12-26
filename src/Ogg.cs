using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HearHere
{
    // Windows can decode Vorbis, Opus and FLAC, but programs like this one can't get it to open Ogg files. This moves
    // the audio, unchanged, from an Ogg file to one in memory that Windows does open: Matroska, or plain FLAC.
    // Ogg: https://www.rfc-editor.org/rfc/rfc3533   Matroska: https://www.rfc-editor.org/rfc/rfc9559
    public sealed class Ogg
    {
        public byte[] Data;
        public string Name;                      // tells Windows what Data is
        public long Frames;                      // exact length, or 0 if unknown; decoders add a little padding
        public bool IsVorbis;

        int rate, channels, preSkip;
        string codec;
        byte[] setup;                            // what Matroska calls CodecPrivate
        readonly List<byte[]> headers = new List<byte[]>();
        readonly List<byte[]> packets = new List<byte[]>();
        readonly List<long> times = new List<long>();        // where each packet starts, in frames

        public static Ogg Open(string path, int maxSeconds)
        {
            byte[] f;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                f = new byte[Math.Min(fs.Length, 256 << 20)];
                int got = 0, n;
                while (got < f.Length && (n = fs.Read(f, got, f.Length - got)) > 0) got += n;
            }
            Ogg o = new Ogg();
            o.Read(f, maxSeconds);
            if (o.setup == null || o.packets.Count == 0) throw new InvalidDataException("not a playable Ogg file");
            if (o.codec == "A_FLAC") o.WriteFlac(); else o.WriteMatroska();
            return o;
        }

        static bool Has(byte[] b, int o, string tag)
        {
            if (o + tag.Length > b.Length) return false;
            for (int i = 0; i < tag.Length; i++) if (b[o + i] != tag[i]) return false;
            return true;
        }

        void Read(byte[] f, int maxSeconds)
        {
            int serial = 0;
            bool found = false;
            long first = -1, last = 0;           // positions, in frames, at the ends of pages
            MemoryStream part = new MemoryStream();
            bool partial = false;                // "part" holds the start of a packet
            for (int p = 0; p + 27 <= f.Length; )
            {
                if (!Has(f, p, "OggS")) { p++; continue; }
                int segs = f[p + 26], body = p + 27 + segs, size = 0;
                if (body > f.Length) break;
                for (int i = 0; i < segs; i++) size += f[p + 27 + i];
                if (body + size > f.Length) break;                   // cut off
                int id = BitConverter.ToInt32(f, p + 14);
                if (!found && (f[p + 5] & 2) != 0 && Identify(f, body, size)) { found = true; serial = id; }
                if (!found || id != serial) { p = body + size; continue; }

                if ((f[p + 5] & 1) == 0) { part.SetLength(0); partial = false; }
                bool drop = (f[p + 5] & 1) != 0 && !partial;         // the rest of a packet whose start is missing
                long at = BitConverter.ToInt64(f, p + 6);
                int before = packets.Count, o = body;
                for (int i = 0; i < segs; i++)
                {
                    int n = f[p + 27 + i];
                    part.Write(f, o, n);
                    o += n;
                    partial = true;
                    if (n == 255) continue;                          // carries on in the next segment
                    if (!drop) Packet(part.ToArray());
                    drop = false;
                    partial = false;
                    part.SetLength(0);
                }
                p = body + size;
                int added = packets.Count - before;
                if (added > 0 && at >= 0)
                {
                    if (first < 0) { first = at > rate * 5L ? at : 0; last = first; }    // a piece cut from a stream
                    if (at < last) at = last;
                    // Only page ends are timed, so spread the packets evenly; the decoders keep exact time themselves.
                    int have = times.Count, fresh = packets.Count - have;
                    for (int i = 0; i < fresh; i++) times.Add(last - first + (at - last) * i / fresh);
                    last = at;
                    if (last - first > (maxSeconds + 1L) * rate) break;
                }
            }
            while (times.Count < packets.Count) times.Add(Math.Max(0, last - first));
            Frames = first == 0 ? Math.Max(0, last - preSkip) : 0;
        }

        // Is this the first page of an audio stream we know?
        bool Identify(byte[] f, int o, int size)
        {
            if (Has(f, o, "\x01vorbis") && size >= 30)
            {
                codec = "A_VORBIS"; IsVorbis = true; channels = f[o + 11]; rate = BitConverter.ToInt32(f, o + 12);
            }
            else if (Has(f, o, "OpusHead") && size >= 19)
            {
                codec = "A_OPUS"; channels = f[o + 9]; preSkip = BitConverter.ToUInt16(f, o + 10); rate = 48000;
            }
            else if (Has(f, o, "\x7F" + "FLAC") && size >= 51)
            {
                codec = "A_FLAC"; rate = f[o + 27] << 12 | f[o + 28] << 4 | f[o + 29] >> 4; channels = (f[o + 29] >> 1 & 7) + 1;
            }
            return codec != null && rate > 0 && channels > 0;
        }

        void Packet(byte[] b)
        {
            if (b.Length == 0) return;
            if (setup != null)
            {
                if (codec == "A_OPUS" && Has(b, 0, "OpusTags")) return;
                if (codec == "A_FLAC" && b[0] != 0xFF) return;       // tags and pictures
                packets.Add(b);
                return;
            }
            headers.Add(b);
            if (codec == "A_OPUS") setup = b;
            else if (codec == "A_FLAC")
            {
                setup = new byte[b.Length - 9];                      // from "fLaC" on
                Array.Copy(b, 9, setup, 0, setup.Length);
                setup[4] |= 0x80;                                    // no other headers follow
            }
            else if (headers.Count == 3)
            {
                MemoryStream m = new MemoryStream();
                m.WriteByte(2);
                for (int i = 0; i < 2; i++)
                {
                    int n = headers[i].Length;
                    for (; n >= 255; n -= 255) m.WriteByte(255);
                    m.WriteByte((byte)n);
                }
                foreach (byte[] h in headers) m.Write(h, 0, h.Length);
                setup = m.ToArray();
            }
        }

        // ---- Matroska: nested elements of ID, size, content
        static void Put(Stream to, uint id, byte[] data, int length)
        {
            for (int s = 24; s >= 0; s -= 8) if (id >> s != 0) to.WriteByte((byte)(id >> s));
            to.WriteByte(0x08);                                      // the size takes 5 bytes
            for (int s = 24; s >= 0; s -= 8) to.WriteByte((byte)(length >> s));
            to.Write(data, 0, length);
        }

        static void Put(Stream to, uint id, MemoryStream m) { Put(to, id, m.GetBuffer(), (int)m.Length); }
        static void Put(Stream to, uint id, string s) { Put(to, id, Encoding.ASCII.GetBytes(s), s.Length); }
        static void Put(Stream to, uint id, long v) { byte[] b = BitConverter.GetBytes(v); Array.Reverse(b); Put(to, id, b, 8); }
        static void Put(Stream to, uint id, double v) { Put(to, id, BitConverter.DoubleToInt64Bits(v)); }

        long Ms(int packet) { return times[packet] * 1000 / rate; }

        void WriteFlac()
        {
            MemoryStream m = new MemoryStream();
            m.Write(setup, 0, setup.Length);
            foreach (byte[] b in packets) m.Write(b, 0, b.Length);
            Data = m.ToArray();
            Name = "audio.flac";
        }

        void WriteMatroska()
        {
            MemoryStream file = new MemoryStream(), head = new MemoryStream(), seg = new MemoryStream(), m = new MemoryStream();
            Put(head, 0x4286, 1L); Put(head, 0x42F7, 1L); Put(head, 0x42F2, 4L); Put(head, 0x42F3, 8L);
            Put(head, 0x4282, "matroska"); Put(head, 0x4287, 4L); Put(head, 0x4285, 2L);
            Put(file, 0x1A45DFA3, head);

            Put(m, 0x2AD7B1, 1000000L);                              // times are in ms
            Put(m, 0x4489, (double)Ms(packets.Count - 1) + 100);     // duration, rounded up
            Put(m, 0x4D80, "HearHere"); Put(m, 0x5741, "HearHere");
            Put(seg, 0x1549A966, m);

            MemoryStream audio = new MemoryStream(), track = new MemoryStream(), tracks = new MemoryStream();
            Put(audio, 0xB5, (double)rate); Put(audio, 0x9F, (long)channels);
            Put(track, 0xD7, 1L); Put(track, 0x73C5, 1L); Put(track, 0x83, 2L);
            Put(track, 0x86, codec); Put(track, 0x63A2, setup, setup.Length);
            if (codec == "A_OPUS") { Put(track, 0x56AA, preSkip * 1000000000L / 48000); Put(track, 0x56BB, 80000000L); }
            Put(track, 0xE1, audio);
            Put(tracks, 0xAE, track);
            Put(seg, 0x1654AE6B, tracks);

            for (int i = 0; i < packets.Count; )
            {
                long start = Ms(i);
                m = new MemoryStream();
                Put(m, 0xE7, start);
                for (int n = 0; i < packets.Count && n < 1000 && Ms(i) - start < 5000; i++, n++)
                {
                    byte[] b = new byte[packets[i].Length + 4];
                    int t = (int)(Ms(i) - start);
                    b[0] = 0x81; b[1] = (byte)(t >> 8); b[2] = (byte)t; b[3] = 0x80;     // track 1, time, key frame
                    packets[i].CopyTo(b, 4);
                    Put(m, 0xA3, b, b.Length);
                }
                Put(seg, 0x1F43B675, m);
            }
            Put(file, 0x18538067, seg);
            Data = file.ToArray();
            Name = "audio.mka";
        }
    }
}
