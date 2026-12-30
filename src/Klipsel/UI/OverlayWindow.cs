using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Klipsel.Core;
using Klipsel.Native;

namespace Klipsel.UI
{
    /// <summary>Dims one display and draws the current selection. Coordinates are converted from pixels per display.</summary>
    internal sealed class OverlayWindow : PxWindow
    {
        readonly SelectionSession _session;
        readonly DisplayInfo _display;
        readonly Surface _surface;

        public OverlayWindow(SelectionSession session, DisplayInfo display) : base(display.Bounds)
        {
            _session = session;
            _display = display;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Cursor = Cursors.Cross;
            Content = _surface = new Surface(this);
            MouseLeftButtonDown += (s, e) => { CaptureMouse(); _session.BeginDrag(); };
            MouseMove += (s, e) => _session.Move();
            MouseLeftButtonUp += (s, e) => { ReleaseMouseCapture(); _session.EndDrag(); };
            MouseRightButtonUp += (s, e) => _session.Cancel();
            KeyDown += (s, e) => { if (e.Key == Key.Escape) _session.Cancel(); };
            // E.g. a UAC prompt or Win+L in the middle of a drag.
            LostMouseCapture += (s, e) => { if (_session.Dragging && Mouse.LeftButton == MouseButtonState.Released) _session.EndDrag(); };
        }

        public void Refresh() => _surface.InvalidateVisual();

        public void TakeFocus()
        {
            long ex = Win32.GetWindowLongPtr(Hwnd, Win32.GWL_EXSTYLE).ToInt64();
            Win32.SetWindowLongPtr(Hwnd, Win32.GWL_EXSTYLE, new IntPtr(ex & ~Win32.WS_EX_NOACTIVATE));
            Win32.SetForegroundWindow(Hwnd);
            Focusable = true;
            Focus();
        }

        sealed class Surface : FrameworkElement
        {
            static readonly Brush Dim = Frozen(Color.FromArgb(110, 0, 0, 0)), Clear = Frozen(Color.FromArgb(1, 0, 0, 0)),
                LabelBack = Frozen(Color.FromArgb(235, 23, 24, 27)), Edge = Frozen(Color.FromRgb(255, 92, 77));
            readonly OverlayWindow _w;
            public Surface(OverlayWindow w) { _w = w; }

            static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

            protected override void OnRender(DrawingContext dc)
            {
                double s = _w.Scale;
                var full = new Rect(0, 0, ActualWidth, ActualHeight);
                var o = _w._display.Bounds;
                var sel = _w._session.Current;
                var part = sel.Intersect(o);
                if (part.IsEmpty) { dc.DrawRectangle(Dim, null, full); return; }

                var hole = new Rect((part.X - o.X) / s, (part.Y - o.Y) / s, part.Width / s, part.Height / s);
                dc.DrawGeometry(Dim, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(full), new RectangleGeometry(hole)));
                dc.DrawRectangle(Clear, null, hole); // almost transparent, otherwise clicks would fall through

                var r = new Rect((sel.X - o.X) / s, (sel.Y - o.Y) / s, sel.Width / s, sel.Height / s);
                dc.PushClip(new RectangleGeometry(full));
                var thin = new Pen(Edge, 1 / s * Math.Max(1, Math.Round(s)));
                dc.DrawRectangle(null, thin, r);
                Corners(dc, r);
                Label(dc, hole, sel, s);
                dc.Pop();
            }

            static void Corners(DrawingContext dc, Rect r)
            {
                double l = Math.Min(18, Math.Min(r.Width, r.Height) / 3);
                var pen = new Pen(Edge, 3) { StartLineCap = PenLineCap.Square, EndLineCap = PenLineCap.Square };
                foreach (var (x, y, dx, dy) in new[] { (r.Left, r.Top, 1, 1), (r.Right, r.Top, -1, 1), (r.Left, r.Bottom, 1, -1), (r.Right, r.Bottom, -1, -1) })
                {
                    dc.DrawLine(pen, new Point(x, y), new Point(x + dx * l, y));
                    dc.DrawLine(pen, new Point(x, y), new Point(x, y + dy * l));
                }
            }

            void Label(DrawingContext dc, Rect hole, PxRect sel, double s)
            {
                var title = _w._session.CurrentTitle;
                var text = $"{sel.Width} × {sel.Height}" + (title == null ? "" : "   " + title);
                var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface(_w.FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 13, Brushes.White, s)
                { MaxTextWidth = Math.Max(120, Math.Min(520, ActualWidth - 40)), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
                double w = ft.Width + 18, h = ft.Height + 10;
                double x = Math.Max(4, Math.Min(hole.Left, ActualWidth - w - 4));
                double y = hole.Top - h - 8;
                if (y < 4) y = Math.Min(hole.Bottom + 8, ActualHeight - h - 4);
                if (y + h > ActualHeight - 4 || hole.Height > ActualHeight - 2 * h) y = Math.Max(4, hole.Top + 10);
                dc.DrawRoundedRectangle(LabelBack, null, new Rect(x, y, w, h), 5, 5);
                dc.DrawText(ft, new Point(x + 9, y + 5));
            }
        }
    }
}
