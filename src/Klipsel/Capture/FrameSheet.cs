using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Klipsel.Native;

namespace Klipsel.Capture
{
    /// <summary>Turns a clip into one image with time-stamped frames, for AI chats that accept images but no video.</summary>
    internal static class FrameSheet
    {
        const int MaxWidth = 2400, MaxHeight = 2400, Gap = 8, LabelHeight = 26;

        public static BitmapSource Create(string path, int count = 9)
        {
            var frames = ReadFrames(path, count);
            if (frames.Count == 0) throw new InvalidOperationException("Der Clip enthält keine lesbaren Bilder.");
            int w = frames[0].Image.PixelWidth, h = frames[0].Image.PixelHeight;
            int cols = w > h * 3 ? 1 : w > h * 2 ? 2 : Math.Min(3, frames.Count);
            int rows = (frames.Count + cols - 1) / cols;
            double scale = Math.Min(1, Math.Min((MaxWidth - Gap * (cols + 1.0)) / (cols * w), (MaxHeight - Gap * (rows + 1.0) - LabelHeight * rows) / (rows * h)));
            int tw = Math.Max(1, (int)(w * scale)), th = Math.Max(1, (int)(h * scale));
            int sheetW = cols * tw + Gap * (cols + 1), sheetH = rows * (th + LabelHeight) + Gap * (rows + 1);

            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(24, 24, 27)), null, new Rect(0, 0, sheetW, sheetH));
                for (int i = 0; i < frames.Count; i++)
                {
                    double x = Gap + i % cols * (tw + Gap), y = Gap + i / cols * (th + LabelHeight + Gap);
                    dc.DrawImage(frames[i].Image, new Rect(x, y + LabelHeight, tw, th));
                    var label = new FormattedText($"{i + 1} · {frames[i].Seconds.ToString("0.00", CultureInfo.InvariantCulture)} s",
                        CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 16, Brushes.White, 1.0);
                    dc.DrawText(label, new Point(x + 2, y + 1));
                }
            }
            var bmp = new RenderTargetBitmap(sheetW, sheetH, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);
            var opaque = new FormatConvertedBitmap(bmp, PixelFormats.Bgr32, null, 0);
            opaque.Freeze();
            return opaque;
        }

        /// <summary>Exact clip length; WPF rounds it to whole seconds for some files.</summary>
        public static double Duration(string path)
        {
            MF.Startup();
            var reader = IntPtr.Zero;
            try { reader = MF.CreateReader(path, IntPtr.Zero); return MF.GetDuration(reader) / 1e7; }
            finally { Com.Release(ref reader); MF.Shutdown(); }
        }

        public static List<(double Seconds, BitmapSource Image)> ReadFrames(string path, int count)
        {
            var list = new List<(double, BitmapSource)>();
            MF.Startup();
            IntPtr attrs = IntPtr.Zero, type = IntPtr.Zero, cur = IntPtr.Zero, reader = IntPtr.Zero;
            try
            {
                attrs = MF.Attributes();
                MF.Set(attrs, MF.ReaderVideoProcessing, 1u);
                reader = MF.CreateReader(path, attrs);
                type = MF.MediaType();
                MF.Set(type, MF.MajorType, MF.Video);
                MF.Set(type, MF.Subtype, MF.RGB32);
                MF.SetReaderType(reader, type);
                cur = MF.GetReaderType(reader);
                ulong size = MF.Get64(cur, MF.FrameSize);
                int w = (int)(size >> 32), h = (int)(uint)size;
                long duration = MF.GetDuration(reader), last = -1;

                for (int i = 0; i < count; i++)
                {
                    // First and last picture are included, the rest is spread evenly.
                    long want = count == 1 ? 0 : Math.Max(0, duration - 400_000) * i / (count - 1);
                    MF.Seek(reader, want);
                    IntPtr best = IntPtr.Zero; long bestTime = 0;
                    try
                    {
                        while (true)
                        {
                            var s = MF.ReadSample(reader, out uint flags, out long t);
                            if (s != IntPtr.Zero) { Com.Release(ref best); best = s; bestTime = t; }
                            if ((flags & 2) != 0 || (flags & 1) != 0 || (s != IntPtr.Zero && t >= want - 100_000)) break;
                        }
                        if (best == IntPtr.Zero || bestTime == last) continue;
                        last = bestTime;
                        list.Add((bestTime / 1e7, ToBitmap(MF.SampleRows(best, w * 4, h), w, h)));
                    }
                    finally { Com.Release(ref best); }
                }
                return list;
            }
            finally
            {
                Com.Release(ref cur); Com.Release(ref type); Com.Release(ref reader); Com.Release(ref attrs);
                MF.Shutdown();
            }
        }

        static BitmapSource ToBitmap(byte[] data, int w, int h)
        {
            var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, data, w * 4);
            b.Freeze();
            return b;
        }
    }
}
