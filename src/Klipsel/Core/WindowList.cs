using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Klipsel.Native;

namespace Klipsel.Core
{
    internal sealed class WindowInfo
    {
        public IntPtr Handle;
        public string Title = "", App = "";
        public PxRect Bounds;
        public bool Minimized;
    }

    /// <summary>Lists the open windows the way Alt+Tab does, topmost first.</summary>
    internal static class WindowList
    {
        const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;
        static readonly Dictionary<string, string> AppNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static List<WindowInfo> All()
        {
            var list = new List<WindowInfo>();
            int own = Process.GetCurrentProcess().Id;
            var sb = new StringBuilder(512);
            Win32.EnumWindows((h, _) =>
            {
                try
                {
                    if (!Win32.IsWindowVisible(h)) return true;
                    long ex = Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE).ToInt64();
                    if ((ex & Win32.WS_EX_TOOLWINDOW) != 0 || ((ex & Win32.WS_EX_NOACTIVATE) != 0 && (ex & Win32.WS_EX_APPWINDOW) == 0)) return true;
                    if (Win32.DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) >= 0 && cloaked != 0) return true;
                    Win32.GetWindowThreadProcessId(h, out int pid);
                    if (pid == own) return true;
                    sb.Clear();
                    if (Win32.GetWindowText(h, sb, sb.Capacity) == 0) return true;
                    var title = sb.ToString();
                    sb.Clear();
                    Win32.GetClassName(h, sb, sb.Capacity);
                    if (sb.ToString() is "Progman" or "WorkerW") return true;

                    var info = new WindowInfo { Handle = h, Title = title, Minimized = Win32.IsIconic(h), Bounds = GetBounds(h) };
                    if (!info.Minimized && (info.Bounds.Width < 40 || info.Bounds.Height < 30)) return true;
                    info.App = AppName(pid);
                    list.Add(info);
                }
                catch (Exception e) { Log.Warn("Window skipped: " + e.Message); }
                return true;
            }, IntPtr.Zero);
            return list;
        }

        /// <summary>Visible frame without the invisible resize border that GetWindowRect includes.</summary>
        public static PxRect GetBounds(IntPtr h)
        {
            if (Win32.DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT r, 16) < 0) Win32.GetWindowRect(h, out r);
            return Displays.ToPx(r);
        }

        public static WindowInfo? At(IEnumerable<WindowInfo> windows, int x, int y) => windows.FirstOrDefault(w => !w.Minimized && w.Bounds.Contains(x, y));

        static string AppName(int pid)
        {
            var p = Win32.OpenProcess(0x1000, false, pid);
            if (p == IntPtr.Zero) return "";
            string path;
            try
            {
                var sb = new StringBuilder(1024);
                int n = sb.Capacity;
                if (!Win32.QueryFullProcessImageName(p, 0, sb, ref n)) return "";
                path = sb.ToString();
            }
            finally { Win32.CloseHandle(p); }
            if (AppNames.TryGetValue(path, out var name)) return name;
            name = Path.GetFileNameWithoutExtension(path);
            if (name.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase)) name = "Windows-App";
            else
                try
                {
                    var d = FileVersionInfo.GetVersionInfo(path).FileDescription;
                    if (!string.IsNullOrWhiteSpace(d)) name = d.Trim();
                }
                catch { /* file name is good enough */ }
            return AppNames[path] = name;
        }

        /// <summary>Brings a window to the front (also from the taskbar), so that it is not covered while recording.</summary>
        public static void BringToFront(IntPtr h)
        {
            if (Win32.IsIconic(h)) Win32.ShowWindow(h, 9);
            Win32.SetForegroundWindow(h);
        }

        public static IntPtr GetIcon(IntPtr h)
        {
            foreach (int kind in new[] { 1, 2, 0 })
                if (Win32.SendMessageTimeout(h, 0x7F, (IntPtr)kind, IntPtr.Zero, 2, 50, out var icon) != IntPtr.Zero && icon != IntPtr.Zero) return icon;
            var c = Win32.GetClassLongPtr(h, -14);
            return c != IntPtr.Zero ? c : Win32.GetClassLongPtr(h, -34);
        }
    }
}
