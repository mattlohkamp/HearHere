using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace HearHere
{
    // A key and the modifiers held with it, kept in one number: modifiers above, virtual key below.
    public static class Shortcut
    {
        public const int Win = 0x100, Ctrl = 0x200, Alt = 0x400, Shift = 0x800;
        public const int Default = Win | 0x41;       // Win+A

        // Without Win, Ctrl or Alt it would block typing, so only function keys may stand alone.
        public static bool Allowed(int s)
        {
            int key = s & 0xFF;
            return key > 7 && ((s & (Win | Ctrl | Alt)) != 0 || (key >= 0x70 && key <= 0x87));
        }

        public static string Name(int s)
        {
            return ((s & Win) != 0 ? "Win+" : "") + ((s & Ctrl) != 0 ? "Ctrl+" : "") + ((s & Alt) != 0 ? "Alt+" : "")
                + ((s & Shift) != 0 ? "Shift+" : "") + KeyName(s & 0xFF);
        }

        static string KeyName(int vk)
        {
            if (vk == 0x20) return "Space";
            if (vk == 0x0D) return "Enter";
            if (vk == 0x08) return "Backspace";
            if (vk == 0x21) return "Page Up";
            if (vk == 0x22) return "Page Down";
            int c = (int)(Native.MapVirtualKey(vk, 2) & 0x7FFF);     // the character on the key, in the user's layout
            bool pad = vk >= 0x60 && vk <= 0x6F;
            return c > 32 && !pad ? char.ToUpperInvariant((char)c).ToString() : ((Keys)vk).ToString();
        }
    }

    // Windows refuses shortcuts of its own, such as Win+A, to RegisterHotKey. A keyboard hook sees them first and
    // swallows them. It has its own thread so that a slow Explorer call can never delay typing.
    public sealed class Hotkey
    {
        public volatile string Error;
        public volatile int Keys = Shortcut.Default;
        public volatile Action<int> Capture;     // while set, gets each combination pressed, instead of it doing anything
        readonly Action pressed;
        readonly Native.HookProc proc;           // kept in a field so it is not collected
        Func<int, bool> down = delegate(int vk) { return (Native.GetAsyncKeyState(vk) & 0x8000) != 0; };
        IntPtr hook;
        int swallowing;                          // the key being held, or 0

        public Hotkey(Action onPressed) { pressed = onPressed; proc = OnKey; }

        public void Start()
        {
            Thread t = new Thread(delegate()
            {
                hook = Native.SetWindowsHookEx(13, proc, Native.GetModuleHandle(null), 0);   // WH_KEYBOARD_LL
                if (hook == IntPtr.Zero)
                {
                    Error = "The key binding is unavailable; use the tray icon";
                    Log.Write(Error + ", error " + Marshal.GetLastWin32Error());
                    return;
                }
                Application.Run();
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.Highest;
            t.Start();
        }

        static bool IsModifier(int vk) { return (vk >= 0x10 && vk <= 0x12) || vk == 0x5B || vk == 0x5C || (vk >= 0xA0 && vk <= 0xA5); }

        IntPtr OnKey(int code, IntPtr msg, IntPtr data)
        {
            if (code == 0)
            {
                int vk = Marshal.ReadInt32(data), m = msg.ToInt32();
                bool isDown = m == 0x100 || m == 0x104;
                if (vk == swallowing)
                {
                    if (!isDown) swallowing = 0;
                    return (IntPtr)1;                            // auto-repeat, or letting go
                }
                Action<int> capture = Capture;
                if (isDown && (capture != null ? !IsModifier(vk) && vk != 0xE8 : vk == (Keys & 0xFF)))
                {
                    int now = vk | (down(0x5B) || down(0x5C) ? Shortcut.Win : 0) | (down(0x11) ? Shortcut.Ctrl : 0)
                        | (down(0x12) ? Shortcut.Alt : 0) | (down(0x10) ? Shortcut.Shift : 0);
                    // Enter, Esc, Tab and Space alone still work the window that is asking.
                    bool plain = (now & ~Shortcut.Shift) == vk && (vk == 0x0D || vk == 0x1B || vk == 0x09 || vk == 0x20);
                    if (capture != null ? !plain : now == Keys)
                    {
                        swallowing = vk;
                        if ((now & (Shortcut.Win | Shortcut.Alt)) != 0)
                        {
                            // An unassigned key, so Windows does not see Win or Alt pressed alone and open Start or a menu.
                            Native.keybd_event(0xE8, 0, 0, IntPtr.Zero);
                            Native.keybd_event(0xE8, 0, 2, IntPtr.Zero);
                        }
                        if (capture != null) capture(now); else pressed();
                        return (IntPtr)1;
                    }
                }
            }
            return Native.CallNextHookEx(hook, code, msg, data);
        }
    }
}
