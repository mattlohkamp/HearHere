using System;
using System.Collections.Generic;

namespace HearHere
{
    // Every file type that can be played, and what reads it. A reader takes a path and returns a Sample; if the
    // file is slow to read, it returns once playback can start and leaves the rest to Sample.Finish.
    public static class Formats
    {
        static readonly Dictionary<string, Func<string, Sample>> readers = Make();

        static Dictionary<string, Func<string, Sample>> Make()
        {
            var d = new Dictionary<string, Func<string, Sample>>(StringComparer.OrdinalIgnoreCase);
            foreach (string t in new[] { ".wav", ".wave" }) d[t] = Wav.Load;
            foreach (string t in new[] { ".aif", ".aiff", ".aifc" }) d[t] = Aiff.Load;
            foreach (string t in new[] { ".mp3", ".m4a", ".aac", ".flac", ".wma", ".mka" }) d[t] = WindowsAudio.Load;
            foreach (string t in new[] { ".ogg", ".oga", ".opus" }) d[t] = WindowsAudio.LoadOgg;
            if (Vgm.Available) foreach (string t in new[] { ".vgm", ".vgz" }) d[t] = Vgm.Load;
            return d;
        }

        public static IEnumerable<string> Types { get { return readers.Keys; } }

        static string TypeOf(string path)
        {
            int dot = path.LastIndexOf('.');
            return dot < 0 ? "" : path.Substring(dot);
        }

        public static bool CanPlay(string path) { return readers.ContainsKey(TypeOf(path)); }
        public static Sample Load(string path) { return readers[TypeOf(path)](path); }
    }
}
