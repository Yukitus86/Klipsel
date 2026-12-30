using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Klipsel.Core;
using Klipsel.Native;

namespace Klipsel.UI
{
    /// <summary>Panel with all screens and open windows as live thumbnails, plus the clip length.</summary>
    internal sealed class PickerWindow : PxWindow
    {
        const double CardWidth = 172, CardHeight = 134, ThumbHeight = 92, Pad = 14, HeaderHeight = 28;
        readonly SelectionSession _session;
        readonly Settings _settings;
        readonly DisplayInfo _display;
        readonly ScrollViewer _scroll;
        readonly Button _toggle;
        readonly List<(FrameworkElement Slot, IntPtr Thumb)> _thumbs = new List<(FrameworkElement, IntPtr)>();
        readonly int _count;

        public int DisplayIndex => _display.Number - 1;

        public PickerWindow(SelectionSession session, Settings settings, DisplayInfo display) : base(display.Bounds)
        {
            _session = session;
            _settings = settings;
            _display = display;
            Background = Ui.Brush("Bg");

            var cards = new WrapPanel();
            foreach (var m in session.Monitors) cards.Children.Add(ScreenCard(m));
            foreach (var w in session.Windows) cards.Children.Add(WindowCard(w));
            _count = cards.Children.Count;

            var header = new DockPanel { Height = HeaderHeight };
            _toggle = new Button { Style = Ui.Style("Quiet"), Height = 28 };
            _toggle.Click += (s, e) => { _settings.ShowPicker = !_settings.ShowPicker; _settings.Save(Settings.DefaultPath); Arrange(); };
            var cancel = new Button { Style = Ui.Style("Quiet"), Height = 28, Content = Ui.Icon("\uE711", 11), ToolTip = "Abbrechen (Esc)" };
            cancel.Click += (s, e) => session.Cancel();
            DockPanel.SetDock(cancel, Dock.Right);
            DockPanel.SetDock(_toggle, Dock.Right);
            header.Children.Add(cancel);
            header.Children.Add(_toggle);
            foreach (var d in Settings.Durations)
            {
                var chip = new RadioButton { Style = Ui.Style("Chip"), Content = d + " s", IsChecked = d == settings.Duration, ToolTip = $"{d} Sekunden aufnehmen", Focusable = false };
                int value = d;
                chip.Checked += (s, e) => { _settings.Duration = value; _settings.Save(Settings.DefaultPath); };
                header.Children.Add(chip);
            }
            header.Children.Add(new TextBlock
            {
                Text = "Ziehen: Bereich   Klick: Fenster", Foreground = Ui.Brush("Muted"), FontSize = 13, Margin = new Thickness(14, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
            });

            _scroll = new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 10, 0, 0), Focusable = false };
            _scroll.ScrollChanged += (s, e) => UpdateThumbs();
            var root = new DockPanel { Margin = new Thickness(Pad) };
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);
            root.Children.Add(_scroll);
            Content = root;

            SizeChanged += (s, e) => UpdateThumbs();
            IsVisibleChanged += (s, e) => UpdateThumbs();
            Place(Layout());
        }

        PxRect Layout()
        {
            double s = _display.Scale;
            var wa = _display.WorkArea;
            bool open = _settings.ShowPicker;
            int maxCols = Math.Max(3, (int)((wa.Width / s - 80) / CardWidth));
            int cols = Math.Max(3, Math.Min(_count, Math.Min(7, maxCols)));
            int rows = Math.Min(2, (_count + cols - 1) / cols);
            double w = open ? cols * CardWidth + 2 * Pad + 10 : 610, h = 2 * Pad + HeaderHeight + (open ? 10 + rows * CardHeight : 0);
            int pw = Math.Min(wa.Width, (int)Math.Ceiling(w * s)), ph = Math.Min(wa.Height, (int)Math.Ceiling(h * s));
            return new PxRect(wa.X + (wa.Width - pw) / 2, wa.Bottom - ph - (int)(16 * s), pw, ph);
        }

        void Arrange()
        {
            _toggle.Content = Ui.Icon(_settings.ShowPicker ? "\uE70D" : "\uE70E", 11);
            _toggle.ToolTip = _settings.ShowPicker ? "Fensterliste einklappen" : "Fensterliste ausklappen";
            _scroll.Visibility = _settings.ShowPicker ? Visibility.Visible : Visibility.Collapsed;
            Place(Layout());
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(UpdateThumbs));
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Ui.DarkFrame(this);
            foreach (var (slot, src) in _pending)
                if (Win32.DwmRegisterThumbnail(Hwnd, src, out var t) >= 0) _thumbs.Add((slot, t));
            Arrange();
        }

        readonly List<(FrameworkElement, IntPtr)> _pending = new List<(FrameworkElement, IntPtr)>();

        Button Card(UIElement preview, UIElement? icon, string title, string sub, Action click, Action hover)
        {
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = title, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
            text.Children.Add(new TextBlock { Text = sub, FontSize = 11, Foreground = Ui.Brush("Muted"), TextTrimming = TextTrimming.CharacterEllipsis });
            var line = new DockPanel { Margin = new Thickness(2, 4, 2, 0) };
            if (icon != null) line.Children.Add(icon);
            line.Children.Add(text);
            var box = new DockPanel { Width = CardWidth - 18 };
            var frame = new Border { Height = ThumbHeight - 6, Background = Ui.Brush("Bg"), Child = preview };
            DockPanel.SetDock(frame, Dock.Top);
            box.Children.Add(frame);
            box.Children.Add(line);
            var b = new Button
            {
                Content = box, Width = CardWidth - 6, Height = CardHeight - 6, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(5),
                ToolTip = title, Focusable = false
            };
            System.Windows.Automation.AutomationProperties.SetName(b, title);
            b.Click += (s, e) => click();
            b.MouseEnter += (s, e) => hover();
            return b;
        }

        Button ScreenCard(DisplayInfo m)
        {
            double f = Math.Min(110.0 / m.Bounds.Width, 62.0 / m.Bounds.Height);
            var shape = new Border
            {
                Width = m.Bounds.Width * f, Height = m.Bounds.Height * f, BorderBrush = Ui.Brush("Muted"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(4),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = m.Number.ToString(), FontSize = 24, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            return Card(shape, null, m.Label, $"{m.Bounds.Width} × {m.Bounds.Height}", () => _session.Complete(m.Bounds), () => _session.Highlight(m.Bounds, m.Label));
        }

        Button WindowCard(WindowInfo w)
        {
            var image = LoadIcon(w.Handle);
            var slot = new Grid();
            if (w.Minimized)
            {
                if (image != null) slot.Children.Add(new Image { Source = image, Width = 32, Height = 32 });
            }
            else _pending.Add((slot, w.Handle));
            var icon = image == null ? null : new Image { Source = image, Width = 18, Height = 18, Margin = new Thickness(0, 0, 7, 0) };
            return Card(slot, icon, w.Title, w.Minimized ? "Minimiert" : w.App, () => _session.Pick(w),
                () => { if (!w.Minimized) _session.Highlight(w.Bounds, w.Title); });
        }

        static BitmapSource? LoadIcon(IntPtr hwnd)
        {
            try
            {
                var icon = WindowList.GetIcon(hwnd);
                if (icon == IntPtr.Zero) return null;
                var bmp = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        /// <summary>DWM draws thumbnails on top of the window, so they are clipped to the scroll area by hand.</summary>
        void UpdateThumbs()
        {
            if (Hwnd == IntPtr.Zero || !IsLoaded && _thumbs.Count == 0) return;
            double s = Scale;
            bool show = IsVisible && _scroll.IsVisible && _scroll.ActualHeight > 0;
            var view = show ? _scroll.TransformToAncestor(this).TransformBounds(new Rect(0, 0, _scroll.ActualWidth, _scroll.ActualHeight)) : Rect.Empty;
            foreach (var (slot, thumb) in _thumbs)
            {
                var p = new Win32.THUMBNAIL_PROPERTIES { Flags = 0x1 | 0x2 | 0x4 | 0x8, Opacity = 255 };
                if (show && slot.IsDescendantOf(this) && slot.ActualWidth > 0 && Win32.DwmQueryThumbnailSourceSize(thumb, out var size) >= 0 && size.Width > 0 && size.Height > 0)
                {
                    var box = slot.TransformToAncestor(this).TransformBounds(new Rect(0, 0, slot.ActualWidth, slot.ActualHeight));
                    double f = Math.Min(1 / s, Math.Min(box.Width / size.Width, box.Height / size.Height));
                    double w = size.Width * f, h = size.Height * f;
                    var dst = new Rect(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
                    var vis = Rect.Intersect(dst, view);
                    if (!vis.IsEmpty && vis.Height >= 1)
                    {
                        p.Visible = true;
                        p.Destination = new RECT((int)(vis.X * s), (int)(vis.Y * s), (int)(vis.Right * s), (int)(vis.Bottom * s));
                        p.Source = new RECT(0, (int)((vis.Y - dst.Y) / f), size.Width, (int)((vis.Bottom - dst.Y) / f));
                    }
                }
                Win32.DwmUpdateThumbnailProperties(thumb, ref p);
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            foreach (var (_, t) in _thumbs) Win32.DwmUnregisterThumbnail(t);
            _thumbs.Clear();
            base.OnClosed(e);
        }
    }
}
