using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace HearHere
{
    public sealed class MidiIn
    {
        public Action<int, int, int> Message;    // status, data1, data2
        public string Status = "";
        readonly List<IntPtr> open = new List<IntPtr>();
        readonly Native.MidiInProc proc;         // kept in a field so it is not collected
        string device = "";                      // name of the one to listen to, or "" for all
        int lastCount = -1;
        bool incomplete;
        DateTime lastTry;

        public MidiIn() { proc = OnMidi; }

        // Chosen by name, because Windows renumbers devices as they come and go.
        public string Device
        {
            get { return device; }
            set { device = value ?? ""; Close(); lastCount = -1; }   // reopened by the next Hold
        }

        static string NameOf(int i)
        {
            Native.MIDIINCAPS c = new Native.MIDIINCAPS();
            Native.midiInGetDevCaps((IntPtr)i, ref c, Marshal.SizeOf(typeof(Native.MIDIINCAPS)));
            return string.IsNullOrEmpty(c.name) ? "MIDI input " + (i + 1) : c.name;
        }

        public static List<string> Connected()
        {
            List<string> names = new List<string>();
            int n = Native.midiInGetNumDevs();
            for (int i = 0; i < n; i++) if (!names.Contains(NameOf(i))) names.Add(NameOf(i));
            return names;
        }

        void OnMidi(IntPtr h, int msg, IntPtr inst, IntPtr p1, IntPtr p2)
        {
            if (msg != 0x3C3) return;            // MIM_DATA
            int d = (int)(p1.ToInt64() & 0xFFFFFF);
            try { if (Message != null) Message(d & 0xFF, d >> 8 & 0x7F, d >> 16 & 0x7F); } catch { }
        }

        // Ports are held only while Explorer is in front, so a DAW can have them the rest of the time.
        public void Hold(bool want)
        {
            if (!want) { if (open.Count > 0) Close(); lastCount = -1; return; }
            int n = Native.midiInGetNumDevs();
            if (n == lastCount && !(incomplete && (DateTime.UtcNow - lastTry).TotalSeconds > 2)) return;
            Close();
            lastCount = n;
            lastTry = DateTime.UtcNow;
            incomplete = false;
            string bad = "";
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                string name = NameOf(i);
                if (device != "" && name != device) continue;
                found = true;
                IntPtr h;
                int e = Native.midiInOpen(out h, (IntPtr)i, proc, IntPtr.Zero, 0x30000);
                if (e == 0) { open.Add(h); Native.midiInStart(h); continue; }
                incomplete = true;
                bad += (bad == "" ? "" : ", ") + name;
            }
            if (!found) incomplete = true;       // keep looking
            Status = bad != "" ? bad + " is in use by another program"
                : found ? "" : device != "" ? device + " is not connected" : "No MIDI keyboard found";
            if (bad != "") Log.Once("MIDI: " + Status);
        }

        public void Close()
        {
            foreach (IntPtr h in open) { Native.midiInReset(h); Native.midiInClose(h); }
            open.Clear();
        }
    }
}
