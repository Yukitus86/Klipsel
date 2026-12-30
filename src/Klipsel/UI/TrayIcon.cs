using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Klipsel.Core;
using Klipsel.Native;

namespace Klipsel.UI
{
    internal sealed class TrayIcon : IDisposable
    {
        const int Callback = 0x8001, WM_LBUTTONUP = 0x202, WM_RBUTTONUP = 0x205, NIN_BALLOONUSERCLICK = 0x405;
        readonly MessageWindow _window;
        readonly int _taskbarCreated = Win32.RegisterWindowMessage("TaskbarCreated");
        readonly IntPtr _icon, _large;
        string _tip = "Klipsel";

        public event Action? LeftClick, RightClick, BalloonClick;

        public TrayIcon(MessageWindow window)
        {
            _window = window;
            Win32.ExtractIconEx(Assembly.GetExecutingAssembly().Location, 0, out _large, out _icon, 1);
            _window.Message += OnMessage;
            Add();
        }

        void OnMessage(int msg, IntPtr w, IntPtr l)
        {
            if (msg == _taskbarCreated) { Add(); return; } // Explorer was restarted
            if (msg != Callback) return;
            switch (l.ToInt64() & 0xFFFF)
            {
                case WM_LBUTTONUP: LeftClick?.Invoke(); break;
                case WM_RBUTTONUP: RightClick?.Invoke(); break;
                case NIN_BALLOONUSERCLICK: BalloonClick?.Invoke(); break;
            }
        }

        Win32.NOTIFYICONDATA Data(int flags) => new Win32.NOTIFYICONDATA
        {
            Size = Marshal.SizeOf(typeof(Win32.NOTIFYICONDATA)), Hwnd = _window.Handle, Id = 1, Flags = flags,
            CallbackMessage = Callback, Icon = _icon, Tip = _tip, Info = "", InfoTitle = ""
        };

        void Add()
        {
            var d = Data(1 | 2 | 4);
            if (!Win32.Shell_NotifyIcon(0, ref d)) Log.Warn("Tray icon could not be added");
        }

        public void SetTip(string tip)
        {
            _tip = tip.Length > 120 ? tip.Substring(0, 120) : tip;
            var d = Data(4);
            Win32.Shell_NotifyIcon(1, ref d);
        }

        public void Notify(string title, string text)
        {
            var d = Data(0x10);
            d.InfoTitle = title.Length > 60 ? title.Substring(0, 60) : title;
            d.Info = text.Length > 250 ? text.Substring(0, 250) : text;
            d.InfoFlags = 0x10; // no sound
            Win32.Shell_NotifyIcon(1, ref d);
        }

        public void Dispose()
        {
            var d = Data(0);
            Win32.Shell_NotifyIcon(2, ref d);
            Win32.DestroyIcon(_icon);
            Win32.DestroyIcon(_large);
        }
    }
}
