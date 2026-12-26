using System;
using System.IO;
using System.Runtime.InteropServices;

namespace HearHere
{
    // Reads every format Windows itself can decode, through Media Foundation.
    // The interfaces below list only the methods used here; "_n" entries hold the places of the others.
    [ComImport, Guid("2CD2D921-C447-44A7-A13C-4ADABFC247E3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFAttributes
    {
        void _0(); void _1(); void _2(); void _3();
        [PreserveSig] int GetUINT32(ref Guid key, out int value);
        void _5(); void _6();
        [PreserveSig] int GetGUID(ref Guid key, out Guid value);
        void _8(); void _9(); void _10(); void _11(); void _12(); void _13(); void _14(); void _15(); void _16();
        void _17(); void _18(); void _19(); void _20();
        [PreserveSig] int SetGUID(ref Guid key, ref Guid value);
        [PreserveSig] int SetString(ref Guid key, [MarshalAs(UnmanagedType.LPWStr)] string value);
    }

    [ComImport, Guid("C40A00F2-B93A-4D80-AE8C-5A1C634F58E4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSample
    {
        void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9();
        void _10(); void _11(); void _12(); void _13(); void _14(); void _15(); void _16(); void _17(); void _18(); void _19();
        void _20(); void _21(); void _22(); void _23(); void _24(); void _25(); void _26(); void _27(); void _28(); void _29();
        void _30(); void _31(); void _32(); void _33(); void _34(); void _35(); void _36(); void _37();
        [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer buffer);
    }

    [ComImport, Guid("045FA593-8799-42B8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaBuffer
    {
        [PreserveSig] int Lock(out IntPtr data, out int max, out int length);
        [PreserveSig] int Unlock();
    }

    [ComImport, Guid("70AE66F2-C809-4E4F-8915-BDCB406B7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSourceReader
    {
        void _0();
        [PreserveSig] int SetStreamSelection(int stream, bool on);
        void _2();
        [PreserveSig] int GetCurrentMediaType(int stream, out IMFAttributes type);
        [PreserveSig] int SetCurrentMediaType(int stream, IntPtr reserved, IMFAttributes type);
        void _5();
        [PreserveSig] int ReadSample(int stream, int control, out int actual, out int flags, out long time, out IMFSample sample);
        void _7(); void _8();
        [PreserveSig] int GetPresentationAttribute(int stream, ref Guid key, out PropVariant value);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PropVariant { public ushort Type, a, b, c; public long Value, d; }

    public static class WindowsAudio
    {
        const int Audio = unchecked((int)0xFFFFFFFD), AllStreams = unchecked((int)0xFFFFFFFE), Whole = -1;
        const int MaxSeconds = 480;              // plays the first 8 minutes of anything longer
        static Guid majorType = new Guid("48EBA18E-F8C9-4687-BF11-0A74C9F96A8F"), subType = new Guid("F7E34C9A-42E8-4714-B74B-CB29D72C35E5"),
            channelsKey = new Guid("37E48BF5-645E-4C5B-89DE-ADA9E29B696A"), rateKey = new Guid("5FAEEAE7-0290-4C31-9E8A-C534F68D9DBA"),
            alignKey = new Guid("322DE230-9EEB-43BD-AB7A-FF412251541D"), bitsKey = new Guid("F2DEB57F-40FA-4764-AA33-ED4F2D1FF669"),
            nameKey = new Guid("FC358288-3CB6-460C-A424-B6681260375A"),
            durationKey = new Guid("6C990D33-BB8E-477A-8598-0D5D96FCD88A"),
            audioType = new Guid("73647561-0000-0010-8000-00AA00389B71"), pcm = new Guid("00000001-0000-0010-8000-00AA00389B71"),
            ieee = new Guid("00000003-0000-0010-8000-00AA00389B71");
        static readonly object gate = new object();
        static bool started;

        [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IMFAttributes type);
        [DllImport("mfplat.dll", CharSet = CharSet.Unicode)]
        static extern int MFCreateFile(int access, int open, int flags, string path, [MarshalAs(UnmanagedType.IUnknown)] out object stream);
        [DllImport("mfplat.dll")]
        static extern int MFCreateMFByteStreamOnStream([MarshalAs(UnmanagedType.IUnknown)] object from, [MarshalAs(UnmanagedType.IUnknown)] out object stream);
        [DllImport("shlwapi.dll")] [return: MarshalAs(UnmanagedType.IUnknown)] static extern object SHCreateMemStream(byte[] data, int length);
        [DllImport("mfreadwrite.dll")]
        static extern int MFCreateSourceReaderFromByteStream([MarshalAs(UnmanagedType.IUnknown)] object stream, IntPtr attributes, out IMFSourceReader reader);

        static void Free(object o) { if (o != null) Marshal.ReleaseComObject(o); }

        static void Check(int hr)
        {
            if (hr >= 0) return;
            uint e = unchecked((uint)hr);
            if (e == 0xC00D36C4 || e == 0xC00D5212 || e == 0xC00D36B4)   // no reader, no decoder, or not a type it knows
                throw new InvalidDataException("damaged, or Windows has no decoder for it");
            if (e == 0xC00D36B3) throw new InvalidDataException("the file has no audio");
            throw new InvalidDataException("Windows can't read it (0x" + hr.ToString("X8") + ")");
        }

        public static Sample Load(string path) { return Load(path, null); }

        public static Sample LoadOgg(string path)
        {
            Ogg ogg = Ogg.Open(path, MaxSeconds);
            try { return Load(path, ogg); }
            catch (InvalidDataException)
            {
                if (ogg.IsVorbis) throw new InvalidDataException("damaged, or needs Web Media Extensions (free in the Microsoft Store)");
                throw;
            }
        }

        static Sample Load(string path, Ogg ogg)
        {
            lock (gate)
                if (!started)
                {
                    try { Check(MFStartup(0x20070, 0)); }
                    catch (DllNotFoundException) { throw new Exception("this edition of Windows needs the Media Feature Pack"); }
                    started = true;
                }
            Reader r = new Reader(path, ogg);
            try { return r.Begin(); } catch { r.Close(); throw; }
        }

        sealed class Reader
        {
            readonly string path;
            readonly Ogg ogg;                    // or null
            object memory, stream;
            IMFSourceReader source;
            Sample s;
            float[] l, r;
            byte[] buf = new byte[0];
            int pos, channels, bits, align, rate, cap;
            bool isFloat;

            public Reader(string path, Ogg ogg) { this.path = path; this.ogg = ogg; }

            public void Close()
            {
                Free(source); source = null;
                Free(stream); stream = null;     // lets go of the file
                Free(memory); memory = null;
            }

            bool Ask(Guid kind)
            {
                IMFAttributes t;
                Check(MFCreateMediaType(out t));
                try
                {
                    t.SetGUID(ref majorType, ref audioType);
                    t.SetGUID(ref subType, ref kind);
                    return source.SetCurrentMediaType(Audio, IntPtr.Zero, t) >= 0;
                }
                finally { Free(t); }
            }

            void ReadFormat()
            {
                IMFAttributes t;
                Check(source.GetCurrentMediaType(Audio, out t));
                try
                {
                    Guid kind;
                    int newRate;
                    Check(t.GetGUID(ref subType, out kind));
                    Check(t.GetUINT32(ref channelsKey, out channels));
                    Check(t.GetUINT32(ref rateKey, out newRate));
                    Check(t.GetUINT32(ref bitsKey, out bits));
                    if (t.GetUINT32(ref alignKey, out align) < 0) align = channels * bits / 8;
                    if (channels < 1 || newRate < 1 || align < channels || (rate != 0 && pos > 0 && rate != newRate))
                        throw new InvalidDataException("unusual audio format");
                    rate = newRate;
                    bits = align / channels * 8;     // the space each value takes, which may exceed its precision
                    isFloat = kind == ieee;
                }
                finally { Free(t); }
            }

            public Sample Begin()
            {
                if (ogg == null) Check(MFCreateFile(1, 0, 0x10, path, out stream));      // read, must exist, others may write
                else
                {
                    memory = SHCreateMemStream(ogg.Data, ogg.Data.Length);
                    Check(MFCreateMFByteStreamOnStream(memory, out stream));
                    ((IMFAttributes)stream).SetString(ref nameKey, ogg.Name);
                }
                Check(MFCreateSourceReaderFromByteStream(stream, IntPtr.Zero, out source));
                source.SetStreamSelection(AllStreams, false);            // skips cover art and video
                Check(source.SetStreamSelection(Audio, true));
                if (!Ask(ieee) && !Ask(pcm)) Check(unchecked((int)0xC00D5212));
                ReadFormat();

                s = new Sample();
                s.Path = path;
                PropVariant d;
                double seconds = source.GetPresentationAttribute(Whole, ref durationKey, out d) >= 0 ? d.Value / 1e7 : 0;
                // The length is sometimes only an estimate, so Store makes room for more and End trims the rest.
                int guess = (int)(Math.Min(MaxSeconds, Math.Max(1, seconds)) * rate) + 4096;
                l = new float[guess];
                r = channels > 1 ? new float[guess] : l;
                bool more = true;
                while (more && pos < rate / 4) more = Next();
                if (pos == 0) throw new InvalidDataException("the file has no audio");
                s.Rate = rate;
                Publish();
                if (!more) End();
                else s.Finish = delegate(Func<bool> stop)
                {
                    // Whatever was read before an error stays playable.
                    try { while (!stop() && Next()) { } } catch (InvalidDataException) { }
                    End();
                };
                return s;
            }

            void Publish() { s.L = l; s.R = r; }

            void Resize(int n)
            {
                bool mono = ReferenceEquals(l, r);
                Array.Resize(ref l, n);
                if (mono) r = l; else Array.Resize(ref r, n);
            }

            void End()
            {
                Close();
                if (ogg != null && ogg.Frames > 0 && ogg.Frames < pos) pos = (int)ogg.Frames;
                Resize(pos);
                if (pos == cap)                  // cut short: avoid a click
                    for (int i = 0; i < 220 && i < pos; i++)
                    {
                        l[pos - 1 - i] *= i / 220f;
                        if (!ReferenceEquals(l, r)) r[pos - 1 - i] *= i / 220f;
                    }
                Publish();
            }

            // Decodes the next piece; false at the end.
            bool Next()
            {
                int actual, flags;
                long time;
                IMFSample sample;
                Check(source.ReadSample(Audio, 0, out actual, out flags, out time, out sample));
                try
                {
                    if ((flags & 1) != 0) return false;                  // error
                    if ((flags & 0x20) != 0) ReadFormat();               // known only once decoding starts
                    if (sample != null) Store(sample);
                    return (flags & 2) == 0 && pos < cap;                // end of file, or long enough
                }
                finally { Free(sample); }
            }

            void Store(IMFSample sample)
            {
                IMFMediaBuffer b;
                Check(sample.ConvertToContiguousBuffer(out b));
                int length;
                try
                {
                    IntPtr p;
                    int max;
                    Check(b.Lock(out p, out max, out length));
                    try
                    {
                        if (buf.Length < length) buf = new byte[length];
                        Marshal.Copy(p, buf, 0, length);
                    }
                    finally { b.Unlock(); }
                }
                finally { Free(b); }
                cap = MaxSeconds * rate;
                int n = Math.Min(length / align, cap - pos), bytes = bits / 8;
                if (pos + n > l.Length)
                {
                    Resize((int)Math.Min(cap, Math.Max(pos + (long)n, l.Length * 3L / 2)));
                    if (s.L != null) Publish();
                }
                for (int i = 0, o = 0; i < n; i++, o += align, pos++)
                {
                    l[pos] = Sample.Decode(buf, o, bits, isFloat);
                    if (channels > 1) r[pos] = Sample.Decode(buf, o + bytes, bits, isFloat);
                }
            }
        }
    }
}
