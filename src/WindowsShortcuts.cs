using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Qingjian
{
    internal interface IShortcutNativeApi
    {
        bool Register(IntPtr window, int id, uint modifiers, uint key, out string error);
        void Unregister(IntPtr window, int id);
    }
    internal sealed class ShortcutNativeApi : IShortcutNativeApi
    {
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);
        public bool Register(IntPtr window, int id, uint modifiers, uint key, out string error)
        { bool ok = RegisterHotKey(window, id, modifiers, key); error = ok ? null : new Win32Exception(Marshal.GetLastWin32Error()).Message; return ok; }
        public void Unregister(IntPtr window, int id) { UnregisterHotKey(window, id); }
    }
    internal sealed class WindowsShortcutBackend : IShortcutBackend
    {
        readonly HwndSource source;
        readonly IShortcutNativeApi api;
        readonly HashSet<int> ids = new HashSet<int>();
        bool disposed;
        internal IntPtr Handle { get { return source.Handle; } }
        public event Action<int> Pressed;
        internal WindowsShortcutBackend(IShortcutNativeApi native = null)
        {
            api = native ?? new ShortcutNativeApi();
            HwndSourceParameters parameters = new HwndSourceParameters("Qingjian.Shortcuts") { ParentWindow = new IntPtr(-3), WindowStyle = 0, Width = 0, Height = 0 };
            source = new HwndSource(parameters); source.AddHook(Hook);
        }
        IntPtr Hook(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (!disposed && message == 0x0312 && ids.Contains(wParam.ToInt32())) { handled = true; Action<int> handler = Pressed; if (handler != null) handler(wParam.ToInt32()); }
            return IntPtr.Zero;
        }
        public bool Register(int id, ShortcutChord chord, out string error)
        {
            if (disposed) throw new ObjectDisposedException("WindowsShortcutBackend");
            bool ok = api.Register(source.Handle, id, chord.Modifiers | 0x4000, chord.Key, out error); if (ok) ids.Add(id); return ok;
        }
        public void Unregister(int id) { if (!disposed && ids.Remove(id)) api.Unregister(source.Handle, id); }
        public void Dispose() { if (disposed) return; foreach (int id in new List<int>(ids)) Unregister(id); disposed = true; source.RemoveHook(Hook); source.Dispose(); }
    }
}
