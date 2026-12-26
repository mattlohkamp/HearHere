using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace HearHere
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct PropertyKey { public Guid Set; public int Id; }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int mode, int flags, long duration, long period, IntPtr format, IntPtr session);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int mode, IntPtr format, IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long def, out long min);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr h);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioRenderClient
    {
        [PreserveSig] int GetBuffer(uint frames, out IntPtr data);
        [PreserveSig] int ReleaseBuffer(uint frames, int flags);
    }

    public sealed class AudioOut
    {
        readonly Engine engine;
        volatile bool quit;
        public volatile string Error;
        public volatile string Info = "";
        Thread thread;

        volatile string device = "";             // id of the one to use, or "" for the Windows default
        volatile bool changed;
        string logged;

        public AudioOut(Engine e) { engine = e; }

        public string Device
        {
            get { return device; }
            set { device = value ?? ""; changed = true; engine.Wake.Set(); }
        }

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);

        static string NameOf(IMMDevice d)
        {
            IPropertyStore store;
            PropVariant v;
            PropertyKey key = new PropertyKey { Set = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 };   // friendly name
            if (d.OpenPropertyStore(0, out store) < 0 || store.GetValue(ref key, out v) < 0) return "Unknown device";
            try { return v.Type == 31 ? Marshal.PtrToStringUni((IntPtr)v.Value) : "Unknown device"; }
            finally { PropVariantClear(ref v); }
        }

        // Id and name of every output that is plugged in and enabled.
        public static List<KeyValuePair<string, string>> Connected()
        {
            var list = new List<KeyValuePair<string, string>>();
            IMMDeviceCollection all;
            int n;
            if (((IMMDeviceEnumerator)new MMDeviceEnumerator()).EnumAudioEndpoints(0, 1, out all) < 0 || all.GetCount(out n) < 0) return list;
            for (int i = 0; i < n; i++)
            {
                IMMDevice d;
                string id;
                if (all.Item(i, out d) >= 0 && d.GetId(out id) >= 0) list.Add(new KeyValuePair<string, string>(id, NameOf(d)));
            }
            return list;
        }

        // The chosen device, or the Windows default while that one is missing.
        IMMDevice Find(IMMDeviceEnumerator en)
        {
            IMMDevice d;
            int state;
            string want = device;
            if (want != "" && en.GetDevice(want, out d) >= 0 && d.GetState(out state) >= 0 && state == 1) return d;
            Check(en.GetDefaultAudioEndpoint(0, 0, out d), "Finding an output device");
            return d;
        }

        public void Start()
        {
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.Highest;
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        public void Stop()
        {
            quit = true;
            engine.Wake.Set();
            if (thread != null) thread.Join(1000);
        }

        void Run()
        {
            uint task = 0;
            try { Native.AvSetMmThreadCharacteristics("Pro Audio", ref task); } catch { }
            while (!quit)
            {
                try { Session(); Error = null; }
                catch (Exception ex) { Error = "Audio output: " + ex.Message; Log.Once(Error); }
                if (!quit) Thread.Sleep(300);   // device changed or vanished: find one again
            }
        }

        static void Check(int hr, string what)
        {
            if (hr < 0) throw new Exception(what + " failed (0x" + hr.ToString("X8") + ")");
        }

        void Session()
        {
            IMMDeviceEnumerator en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            changed = false;
            IMMDevice dev = Find(en);
            string id;
            dev.GetId(out id);
            object o;
            Guid iid = typeof(IAudioClient).GUID;
            Check(dev.Activate(ref iid, 23, IntPtr.Zero, out o), "Opening the device");
            IAudioClient ac = (IAudioClient)o;
            IntPtr fmt;
            Check(ac.GetMixFormat(out fmt), "Reading the device format");
            int channels, rate;
            try
            {
                int tag = (ushort)Marshal.ReadInt16(fmt, 0);
                channels = Marshal.ReadInt16(fmt, 2);
                rate = Marshal.ReadInt32(fmt, 4);
                int bits = Marshal.ReadInt16(fmt, 14);
                if (tag == 0xFFFE) tag = Marshal.ReadInt16(fmt, 24);
                if (tag != 3 || bits != 32) throw new Exception("unexpected device format");
                Check(ac.Initialize(0, 0x40000, 0, 0, fmt, IntPtr.Zero), "Starting the stream"); // shared, event driven
            }
            finally { Marshal.FreeCoTaskMem(fmt); }

            using (AutoResetEvent ready = new AutoResetEvent(false))
            {
                bool running = false;
                try
                {
                    Check(ac.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle()), "SetEventHandle");
                    uint size;
                    Check(ac.GetBufferSize(out size), "GetBufferSize");
                    iid = typeof(IAudioRenderClient).GUID;
                    Check(ac.GetService(ref iid, out o), "GetService");
                    IAudioRenderClient rc = (IAudioRenderClient)o;

                    engine.Rate = rate;
                    Info = NameOf(dev) + ", " + rate + " Hz, " + (size * 1000.0 / rate).ToString("0") + " ms buffer";
                    Error = null;
                    if (Info != logged) Log.Write("Audio output: " + Info);
                    logged = Info;
                    float[] l = new float[size], r = new float[size], mix = new float[size * channels];
                    int idle = 0;
                    DateTime lastCheck = DateTime.UtcNow;

                    while (!quit && !changed)
                    {
                        if ((DateTime.UtcNow - lastCheck).TotalSeconds > 2 && !engine.Active)
                        {
                            lastCheck = DateTime.UtcNow;
                            string curId;
                            Find(en).GetId(out curId);
                            if (curId != id) return;
                        }
                        if (!running)
                        {
                            // Stream is stopped while nothing plays, so the PC can still go to sleep.
                            if (!engine.Active && !engine.Wake.WaitOne(1000)) continue;
                            if (quit || changed) return;
                            Fill(ac, rc, size, channels, l, r, mix);
                            Check(ac.Start(), "Start");
                            running = true;
                            idle = 0;
                        }
                        if (!ready.WaitOne(2000)) throw new Exception("device stopped responding");
                        Fill(ac, rc, size, channels, l, r, mix);
                        idle = engine.Active ? 0 : idle + 1;
                        if (idle > 1000) { ac.Stop(); ac.Reset(); running = false; }
                    }
                }
                finally { if (running) ac.Stop(); Marshal.ReleaseComObject(ac); }
            }
        }

        void Fill(IAudioClient ac, IAudioRenderClient rc, uint size, int ch, float[] l, float[] r, float[] mix)
        {
            uint pad;
            Check(ac.GetCurrentPadding(out pad), "GetCurrentPadding");
            int n = (int)(size - pad);
            if (n <= 0) return;
            IntPtr p;
            Check(rc.GetBuffer((uint)n, out p), "GetBuffer");
            engine.Render(l, r, n);
            for (int i = 0, k = 0; i < n; i++, k += ch)
            {
                if (ch == 1) mix[k] = (l[i] + r[i]) * 0.5f;
                else { mix[k] = l[i]; mix[k + 1] = r[i]; }
            }
            Marshal.Copy(mix, 0, p, n * ch);
            Check(rc.ReleaseBuffer((uint)n, 0), "ReleaseBuffer");
        }
    }
}
