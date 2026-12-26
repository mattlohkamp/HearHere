using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HearHere
{
    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServiceProviderCom
    {
        [PreserveSig] int QueryService(ref Guid sid, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellBrowser
    {
        [PreserveSig] int GetWindow(out IntPtr hwnd);
    }

    public static class Explorer
    {
        static object shell;

        static void Free(object o) { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }

        static object Get(object o, string name, params object[] args)
        {
            return o.GetType().InvokeMember(name, BindingFlags.InvokeMethod | BindingFlags.GetProperty, null, o, args);
        }

        // Path of the first selected item in the active tab of that window, or null.
        public static string Selected(IntPtr top)
        {
            if (shell == null) shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            // Windows 11 tabs all report the same window; the active tab is the first in Z order.
            IntPtr tab = Native.FindWindowEx(top, IntPtr.Zero, "ShellTabWindowClass", null);
            object wins = null;
            try
            {
                wins = Get(shell, "Windows");
                int n = Convert.ToInt32(Get(wins, "Count"));
                for (int i = 0; i < n; i++)
                {
                    object w = null, doc = null, items = null, item = null;
                    try
                    {
                        w = Get(wins, "Item", i);
                        if (w == null) continue;
                        if ((int)Convert.ToInt64(Get(w, "HWND")) != (int)top.ToInt64()) continue;
                        if (tab != IntPtr.Zero && TabOf(w) != tab) continue;
                        doc = Get(w, "Document");
                        items = Get(doc, "SelectedItems");
                        if (Convert.ToInt32(Get(items, "Count")) < 1) return null;
                        item = Get(items, "Item", 0);
                        return (string)Get(item, "Path");
                    }
                    finally { Free(item); Free(items); Free(doc); Free(w); }
                }
                return null;
            }
            catch (Exception ex)
            {
                COMException ce = (ex as COMException) ?? (ex.InnerException as COMException);
                if (ce != null && (ce.ErrorCode == unchecked((int)0x800706BA) || ce.ErrorCode == unchecked((int)0x80010108)))
                    shell = null;                // Explorer restarted
                throw;
            }
            finally { Free(wins); }
        }

        static IntPtr TabOf(object w)
        {
            IServiceProviderCom sp = w as IServiceProviderCom;
            if (sp == null) return IntPtr.Zero;
            Guid sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");   // SID_STopLevelBrowser
            Guid iid = typeof(IShellBrowser).GUID;
            object o;
            if (sp.QueryService(ref sid, ref iid, out o) < 0 || o == null) return IntPtr.Zero;
            try { IntPtr h; return ((IShellBrowser)o).GetWindow(out h) < 0 ? IntPtr.Zero : h; }
            finally { Free(o); }
        }
    }
}
