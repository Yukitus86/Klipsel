using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Klipsel.Native;

namespace Klipsel.Core
{
    internal sealed class DisplayInfo
    {
        public IntPtr Handle;
        public PxRect Bounds, WorkArea;
        public bool Primary;
        public double Scale = 1;
        /// <summary>Above 1 while HDR is on, see <see cref="HdrInfo"/>.</summary>
        public double WhiteScale = 1;
        public int Number;
        public string Label => Primary ? $"Bildschirm {Number} (Haupt)" : $"Bildschirm {Number}";
    }

    internal static class Displays
    {
        public static List<DisplayInfo> All()
        {
            var list = new List<DisplayInfo>();
            Win32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr dc, ref RECT r, IntPtr d) =>
            {
                var mi = new Win32.MONITORINFOEX { Size = Marshal.SizeOf(typeof(Win32.MONITORINFOEX)) };
                if (!Win32.GetMonitorInfo(h, ref mi)) return true;
                Win32.GetDpiForMonitor(h, 0, out int dx, out _);
                list.Add(new DisplayInfo
                {
                    Handle = h, Bounds = ToPx(mi.Monitor), WorkArea = ToPx(mi.Work), Primary = (mi.Flags & 1) != 0,
                    Scale = dx > 0 ? dx / 96.0 : 1, WhiteScale = HdrInfo.WhiteScale(mi.Device)
                });
                return true;
            }, IntPtr.Zero);
            list = list.OrderBy(m => m.Bounds.X).ThenBy(m => m.Bounds.Y).ToList();
            for (int i = 0; i < list.Count; i++) list[i].Number = i + 1;
            return list;
        }

        public static PxRect ToPx(RECT r) => PxRect.FromEdges(r.Left, r.Top, r.Right, r.Bottom);

        public static DisplayInfo At(IReadOnlyList<DisplayInfo> all, int x, int y) =>
            all.FirstOrDefault(m => m.Bounds.Contains(x, y)) ?? all.FirstOrDefault(m => m.Primary) ?? all[0];

        /// <summary>The display that shows most of the rectangle.</summary>
        public static DisplayInfo For(IReadOnlyList<DisplayInfo> all, PxRect r) =>
            all.OrderByDescending(m => m.Bounds.Intersect(r).Area).First();
    }
}
