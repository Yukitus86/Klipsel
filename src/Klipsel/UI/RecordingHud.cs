using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Klipsel.Capture;
using Klipsel.Core;

namespace Klipsel.UI
{
    /// <summary>Thin frame around the recorded area and a pill with the countdown.</summary>
    internal sealed class RecordingHud
    {
        readonly List<PxWindow> _windows = new List<PxWindow>();
        readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(66) };
        readonly Recorder _recorder;
        readonly double _seconds;
        readonly TextBlock _time;
        readonly ScaleTransform _progress = new ScaleTransform(0, 1);

        public RecordingHud(Recorder recorder, PxRect region, double seconds, DisplayInfo display)
        {
            _recorder = recorder;
            _seconds = seconds;
            int t = Math.Max(2, (int)Math.Round(2 * display.Scale));
            foreach (var r in FrameStrips(region, display.Bounds, t))
                _windows.Add(new PxWindow(r) { Background = Ui.Brush("Accent"), IsHitTestVisible = false });

            _time = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Width = 50, Text = "Start …" };
            System.Windows.Documents.Typography.SetNumeralAlignment(_time, FontNumeralAlignment.Tabular);
            var stop = new Button { Style = Ui.Style("Quiet"), Height = 28, Content = "Fertig", ToolTip = "Aufnahme jetzt beenden", Focusable = false };
            var cancel = new Button { Style = Ui.Style("Quiet"), Height = 28, Content = Ui.Icon("\uE711", 11), ToolTip = "Aufnahme verwerfen", Focusable = false };
            stop.Click += (s, e) => recorder.Stop();
            cancel.Click += (s, e) => recorder.Cancel();
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 4, 0) };
            row.Children.Add(new Ellipse { Width = 10, Height = 10, Fill = Ui.Brush("Accent"), Margin = new Thickness(0, 1, 9, 0) });
            row.Children.Add(_time);
            row.Children.Add(stop);
            row.Children.Add(cancel);
            var bar = new Rectangle { Height = 3, Fill = Ui.Brush("Accent"), VerticalAlignment = VerticalAlignment.Bottom, RenderTransform = _progress };
            var grid = new Grid();
            grid.Children.Add(row);
            grid.Children.Add(bar);
            var pill = new PillWindow(PillRect(region, display, 176, 40)) { Background = Ui.Brush("Bg"), Content = grid };
            _windows.Add(pill);
            _timer.Tick += (s, e) => Update();
        }

        sealed class PillWindow : PxWindow
        {
            public PillWindow(PxRect r) : base(r) { }
            protected override void OnSourceInitialized(EventArgs e) { base.OnSourceInitialized(e); Ui.DarkFrame(this); }
        }

        /// <summary>Strips lie outside the area; at a display edge they move inside, where capture does not see them either.</summary>
        internal static IEnumerable<PxRect> FrameStrips(PxRect r, PxRect display, int t)
        {
            int l = r.X - t >= display.X ? r.X - t : r.X, top = r.Y - t >= display.Y ? r.Y - t : r.Y;
            int right = r.Right + t <= display.Right ? r.Right : r.Right - t, bottom = r.Bottom + t <= display.Bottom ? r.Bottom : r.Bottom - t;
            yield return PxRect.FromEdges(l, top, right + t, top + t);
            yield return PxRect.FromEdges(l, bottom, right + t, bottom + t);
            yield return PxRect.FromEdges(l, top + t, l + t, bottom);
            yield return PxRect.FromEdges(right, top + t, right + t, bottom);
        }

        internal static PxRect PillRect(PxRect r, DisplayInfo d, double width, double height)
        {
            int w = (int)(width * d.Scale), h = (int)(height * d.Scale), gap = (int)(10 * d.Scale);
            var wa = d.WorkArea;
            int x = Math.Max(wa.X + gap, Math.Min(r.X + (r.Width - w) / 2, wa.Right - w - gap));
            int y = r.Bottom + gap;
            if (y + h > wa.Bottom) y = r.Y - gap - h;
            if (y < wa.Y) y = wa.Bottom - h - gap;
            return new PxRect(x, y, w, h);
        }

        public void Show()
        {
            foreach (var w in _windows) w.Show();
            _timer.Start();
        }

        void Update()
        {
            double t = _recorder.Elapsed;
            if (t <= 0) return;
            _time.Text = Math.Max(0, _seconds - t).ToString("0.0") + " s";
            _progress.ScaleX = Math.Min(1, t / _seconds);
            if (t >= _seconds) _time.Text = "Fertig …";
        }

        public void Close()
        {
            _timer.Stop();
            foreach (var w in _windows) w.Close();
        }
    }
}
