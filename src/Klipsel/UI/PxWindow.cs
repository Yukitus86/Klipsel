using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Klipsel.Core;
using Klipsel.Native;

namespace Klipsel.UI
{
    /// <summary>
    /// Borderless topmost tool window placed in physical pixels. It never takes the focus and is invisible to
    /// screen capture, so none of the Klipsel surfaces can end up in a clip.
    /// </summary>
    internal class PxWindow : Window
    {
        // Lets the UI be screenshotted while testing.
        static readonly bool VisibleInCapture = Environment.GetEnvironmentVariable("KLIPSEL_VISIBLE") == "1";
        PxRect _target;
        public IntPtr Hwnd { get; private set; }

        public PxWindow(PxRect target)
        {
            _target = target;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            // Rough position so that the window is created on the right display; exact pixels follow below.
            Width = Height = 10;
            Title = "Klipsel";
            UseLayoutRounding = true;
            FontFamily = (FontFamily)Application.Current.FindResource("UiFont");
            Foreground = Ui.Brush("Text");
        }

        protected virtual bool NoActivate => true;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Hwnd = new WindowInteropHelper(this).Handle;
            long ex = Win32.GetWindowLongPtr(Hwnd, Win32.GWL_EXSTYLE).ToInt64() | Win32.WS_EX_TOOLWINDOW;
            if (NoActivate) ex |= Win32.WS_EX_NOACTIVATE;
            Win32.SetWindowLongPtr(Hwnd, Win32.GWL_EXSTYLE, new IntPtr(ex));
            if (!VisibleInCapture) Win32.SetWindowDisplayAffinity(Hwnd, Win32.WDA_EXCLUDEFROMCAPTURE);
            Place(_target);
            Place(_target); // the first move may have switched the DPI and resized the window
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            Dispatcher.BeginInvoke(new Action(() => { if (IsLoaded) Place(_target); }));
        }

        public void Place(PxRect r)
        {
            _target = r;
            if (Hwnd != IntPtr.Zero) Win32.SetWindowPos(Hwnd, Win32.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, Win32.SWP_NOACTIVATE);
        }

        protected PxRect Target => _target;
        protected double Scale => VisualTreeHelper.GetDpi(this).DpiScaleX;
    }

    internal static class Ui
    {
        public static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);
        public static Style Style(string key) => (Style)Application.Current.FindResource(key);

        public static TextBlock Icon(string glyph, double size = 14) => new TextBlock
        {
            Text = glyph, FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), FontSize = size,
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
        };

        /// <summary>Activates a window the user has asked for, also if Windows currently denies the focus change.</summary>
        public static void BringToFront(Window w)
        {
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            var h = new WindowInteropHelper(w).Handle;
            if (!Win32.SetForegroundWindow(h) || Win32.GetForegroundWindow() != h)
            {
                int other = Win32.GetWindowThreadProcessId(Win32.GetForegroundWindow(), out _), own = Win32.GetCurrentThreadId();
                bool attached = other != 0 && other != own && Win32.AttachThreadInput(own, other, true);
                Win32.BringWindowToTop(h);
                Win32.SetForegroundWindow(h);
                if (attached) Win32.AttachThreadInput(own, other, false);
            }
            w.Activate();
            w.Focus();
        }

        /// <summary>Dark native title bar and rounded corners (Windows 11).</summary>
        public static void DarkFrame(Window w)
        {
            var h = new WindowInteropHelper(w).Handle;
            int on = 1, round = 2, color = 0x001B1817;
            Win32.DwmSetWindowAttribute(h, 20, ref on, 4);
            Win32.DwmSetWindowAttribute(h, 33, ref round, 4);
            Win32.DwmSetWindowAttribute(h, 35, ref color, 4);
        }
    }
}
