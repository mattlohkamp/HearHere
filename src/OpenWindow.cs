using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace HearHere
{
    // The standard Windows "Open" window of any program. Its folder and file name are read from the
    // address bar and the File name box, since other programs' windows offer nothing more direct.
    public static class OpenWindow
    {
        static IntPtr last, nameBox, address;

        public static string ClassOf(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(64);
            Native.GetClassName(h, sb, 64);
            return sb.ToString();
        }

        public static bool Is(IntPtr h)
        {
            if (h == last && Native.IsWindow(nameBox) && Native.IsWindow(address)) return true;
            last = IntPtr.Zero;
            if (ClassOf(h) != "#32770") return false;
            IntPtr combo = Native.GetDlgItem(h, 0x47C);              // the File name box of an Open window
            if (combo == IntPtr.Zero) return false;
            IntPtr inner = Native.FindWindowEx(combo, IntPtr.Zero, "ComboBox", null);
            IntPtr edit = Native.FindWindowEx(inner != IntPtr.Zero ? inner : combo, IntPtr.Zero, "Edit", null);
            IntPtr bar = IntPtr.Zero;
            Native.EnumProc find = delegate(IntPtr c, IntPtr p)
            {
                if (ClassOf(c) != "ToolbarWindow32" || ClassOf(Native.GetParent(c)) != "Breadcrumb Parent") return true;
                bar = c;
                return false;
            };
            Native.EnumChildWindows(h, find, IntPtr.Zero);
            GC.KeepAlive(find);
            if (edit == IntPtr.Zero || bar == IntPtr.Zero) return false;
            nameBox = edit;
            address = bar;
            last = h;
            return true;
        }

        static string TextOf(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(4096);
            IntPtr n;
            if (Native.SendMessageTimeout(h, 0xD, (IntPtr)sb.Capacity, sb, 2, 200, out n) == IntPtr.Zero)   // WM_GETTEXT
                throw new Exception("the Open window is not responding");
            return sb.ToString();
        }

        public static Rectangle NameBox()
        {
            Native.RECT r;
            Native.GetWindowRect(nameBox, out r);
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }

        // Full path of the chosen file, or null.
        public static string Selected()
        {
            string name = TextOf(nameBox).Trim();
            if (name.StartsWith("\""))                                // several files: "a.wav" "b.wav"
            {
                int q = name.IndexOf('"', 1);
                if (q < 0) return null;
                name = name.Substring(1, q - 1);
            }
            if (name == "" || name.IndexOfAny(System.IO.Path.GetInvalidPathChars()) >= 0
                || name.IndexOfAny(new char[] { '*', '?' }) >= 0) return null;
            if (!System.IO.Path.IsPathRooted(name))
            {
                string dir = Folder(TextOf(address));
                if (dir == null) return null;
                name = System.IO.Path.Combine(dir, name);
            }
            if (File.Exists(name)) return name;
            foreach (string ext in Formats.Types)                          // Windows set to hide extensions
                if (File.Exists(name + ext)) return name + ext;
            return null;
        }

        // "Address: D:\Samples" gives the path; for special folders it is only a name, "Address: Downloads".
        static string Folder(string text)
        {
            int c = text.IndexOf(": ");
            if (c >= 0) text = text.Substring(c + 2);
            text = text.Trim();
            if (text.Length > 1 && (text[1] == ':' || text.StartsWith("\\\\"))) return text;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] known = {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                Downloads(), home };
            string[] names = { "Desktop", "Documents", "Music", "Pictures", "Videos", "Downloads", null };
            for (int i = 0; i < known.Length; i++)
                if (!string.IsNullOrEmpty(known[i])
                    && (string.Equals(text, names[i], StringComparison.OrdinalIgnoreCase)
                     || string.Equals(text, ShownName(known[i]), StringComparison.OrdinalIgnoreCase)
                     || string.Equals(text, System.IO.Path.GetFileName(known[i]), StringComparison.OrdinalIgnoreCase)))
                    return known[i];
            return null;
        }

        // What Windows calls a folder in the user's language, which may not be its name on disk.
        static string ShownName(string path)
        {
            Native.SHFILEINFO i = new Native.SHFILEINFO();
            return Native.SHGetFileInfo(path, 0, ref i, Marshal.SizeOf(i), 0x200) == IntPtr.Zero ? null : i.name;
        }

        static string Downloads()
        {
            IntPtr p;
            Guid id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            if (Native.SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out p) < 0) return null;
            try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
        }
    }
}
