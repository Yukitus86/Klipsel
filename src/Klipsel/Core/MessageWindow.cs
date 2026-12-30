using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Interop;
using Klipsel.Native;

namespace Klipsel.Core
{
    /// <summary>Hidden window that owns the global hotkeys and receives tray icon messages.</summary>
    internal sealed class MessageWindow : IDisposable
    {
        const int WM_HOTKEY = 0x312, MOD_NOREPEAT = 0x4000;
        readonly HwndSource _source;
        readonly Dictionary<int, Action> _hotkeys = new Dictionary<int, Action>();
        public IntPtr Handle => _source.Handle;
        public event Action<int, IntPtr, IntPtr>? Message;

        public MessageWindow()
        {
            _source = new HwndSource(new HwndSourceParameters("Klipsel.Messages") { Width = 0, Height = 0, WindowStyle = 0 });
            _source.AddHook(Hook);
        }

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == WM_HOTKEY && _hotkeys.TryGetValue(w.ToInt32(), out var action)) { handled = true; action(); }
            else Message?.Invoke(msg, w, l);
            return IntPtr.Zero;
        }

        /// <summary>Returns false if another program already owns the combination.</summary>
        public bool Register(int id, Hotkey key, Action action)
        {
            Unregister(id);
            if (!Win32.RegisterHotKey(Handle, id, (int)key.Modifiers | MOD_NOREPEAT, KeyInterop.VirtualKeyFromKey(key.Key))) return false;
            _hotkeys[id] = action;
            return true;
        }

        public void Unregister(int id)
        {
            if (_hotkeys.Remove(id)) Win32.UnregisterHotKey(Handle, id);
        }

        public void Dispose()
        {
            foreach (var id in new List<int>(_hotkeys.Keys)) Unregister(id);
            _source.Dispose();
        }
    }
}
