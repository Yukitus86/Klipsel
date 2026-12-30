using System;
using System.Collections.Generic;
using System.Linq;

namespace Klipsel.Core
{
    /// <summary>Rectangle in physical pixels of the virtual desktop. All geometry is kept in this space; DIPs only exist inside windows.</summary>
    internal readonly struct PxRect : IEquatable<PxRect>
    {
        public readonly int X, Y, Width, Height;
        public PxRect(int x, int y, int w, int h) { X = x; Y = y; Width = w; Height = h; }
        public int Right => X + Width;
        public int Bottom => Y + Height;
        public bool IsEmpty => Width <= 0 || Height <= 0;
        public long Area => IsEmpty ? 0 : (long)Width * Height;

        public static PxRect FromEdges(int l, int t, int r, int b) => new PxRect(l, t, r - l, b - t);
        public static PxRect FromPoints(int x1, int y1, int x2, int y2) =>
            FromEdges(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2));

        public PxRect Intersect(PxRect o)
        {
            var r = FromEdges(Math.Max(X, o.X), Math.Max(Y, o.Y), Math.Min(Right, o.Right), Math.Min(Bottom, o.Bottom));
            return r.IsEmpty ? default : r;
        }
        public PxRect Union(PxRect o) => IsEmpty ? o : o.IsEmpty ? this :
            FromEdges(Math.Min(X, o.X), Math.Min(Y, o.Y), Math.Max(Right, o.Right), Math.Max(Bottom, o.Bottom));
        public PxRect Offset(int dx, int dy) => new PxRect(X + dx, Y + dy, Width, Height);
        public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
        public bool Contains(PxRect o) => o.X >= X && o.Y >= Y && o.Right <= Right && o.Bottom <= Bottom;

        public bool Equals(PxRect o) => X == o.X && Y == o.Y && Width == o.Width && Height == o.Height;
        public override bool Equals(object? obj) => obj is PxRect r && Equals(r);
        public override int GetHashCode() => (X, Y, Width, Height).GetHashCode();
        public override string ToString() => $"{Width}x{Height} @ {X},{Y}";
    }

    internal static class RegionMath
    {
        public const int MinWidth = 160, MinHeight = 96, MaxSide = 4096;
        const long MaxPixels = 4096L * 2304;

        /// <summary>Clamps to the desktop, grows tiny areas to what H.264 encoders accept, and makes the size even.</summary>
        public static PxRect Normalize(PxRect r, IReadOnlyList<PxRect> monitors)
        {
            var desktop = monitors.Aggregate(default(PxRect), (a, m) => a.Union(m));
            r = r.Intersect(desktop);
            if (r.IsEmpty) return default;
            Fit(r.X, r.Width, MinWidth, desktop.X, desktop.Right, out int x, out int w);
            Fit(r.Y, r.Height, MinHeight, desktop.Y, desktop.Bottom, out int y, out int h);
            var result = new PxRect(x, y, w, h);
            return monitors.Any(m => !m.Intersect(result).IsEmpty) ? result : default;
        }

        static void Fit(int pos, int size, int min, int lo, int hi, out int p, out int s)
        {
            s = Math.Max(size, min) & ~1;
            p = pos - Math.Max(0, (s - size) / 2);
            p = Math.Max(lo, Math.Min(p, hi - s));
        }

        /// <summary>Video size for a region: unchanged unless a height limit or the encoder limit applies.</summary>
        public static (int Width, int Height) OutputSize(int w, int h, int maxHeight)
        {
            double s = 1;
            // The limit counts for the short side, so a portrait window is not shrunk to a strip.
            if (maxHeight > 0) s = Math.Min(s, (double)maxHeight / Math.Min(w, h));
            s = Math.Min(s, (double)MaxSide / Math.Max(w, h));
            s = Math.Min(s, Math.Sqrt((double)MaxPixels / ((long)w * h)));
            if (s >= 1) return (w & ~1, h & ~1);
            return (Math.Max(MinWidth, (int)(w * s) & ~1), Math.Max(MinHeight, (int)(h * s) & ~1));
        }
    }
}
