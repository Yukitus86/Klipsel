using System;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Klipsel.Capture;
using Klipsel.Core;

namespace Klipsel.UI
{
    internal partial class PreviewWindow : Window
    {
        const string PlayGlyph = "\uE768", PauseGlyph = "\uE769";
        readonly ClipLibrary _library;
        readonly DisplayInfo _display;
        readonly string _clip;
        readonly double _fps;
        readonly string _info;
        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        string? _saved;
        bool _playing, _updating, _dragged;
        Point _press;

        /// <summary>Record the same area again; the shown clip is replaced.</summary>
        public event Action? RetryRequested;

        /// <summary>The clip could not be moved to the recycle bin after the window was closed.</summary>
        public event Action? DeleteFailed;

        public PreviewWindow(string clip, int width, int height, double fps, ClipLibrary library, DisplayInfo display, string? warning, bool canRetry)
        {
            InitializeComponent();
            _clip = clip;
            _fps = fps;
            _library = library;
            _display = display;
            if (!library.IsUnsaved(clip)) _saved = clip;
            RetryButton.Visibility = canRetry ? Visibility.Visible : Visibility.Collapsed;

            var wa = display.WorkArea;
            double s = display.Scale, maxW = Math.Min(960, wa.Width / s - 80), maxH = Math.Min(560, wa.Height / s - 240);
            double f = Math.Min(1 / s, Math.Min(maxW / width, maxH / height));
            Player.Width = width * f;
            Player.Height = height * f;
            VideoBox.Width = Math.Max(600, width * f);
            VideoBox.MinHeight = 120;

            var size = new FileInfo(clip).Length;
            _info = $"{width} × {height}, {(size < 1048576 ? $"{Math.Max(1, size / 1024)} KB" : $"{size / 1048576.0:0.0} MB")}";
            SetStatus(warning ?? (_saved != null ? "Gespeichert" : "Noch nicht gespeichert"));

            CopyButton.Click += (o, e) => CopyClip();
            ImagesButton.Click += (o, e) => CopyImages();
            SaveButton.Click += (o, e) => Save(true);
            FolderButton.Click += (o, e) => ShowInFolder();
            DeleteButton.Click += (o, e) => DeleteClip();
            RetryButton.Click += (o, e) => RetryRequested?.Invoke();
            PlayButton.Click += (o, e) => Toggle();
            VideoBox.MouseLeftButtonDown += (o, e) => { _press = e.GetPosition(this); _dragged = false; VideoBox.CaptureMouse(); };
            VideoBox.MouseMove += VideoMove;
            VideoBox.MouseLeftButtonUp += (o, e) => { VideoBox.ReleaseMouseCapture(); if (!_dragged) Toggle(); };
            PreviewKeyDown += OnKey;

            Player.MediaEnded += (o, e) => { Player.Position = TimeSpan.Zero; if (_playing) Player.Play(); };
            Player.MediaFailed += (o, e) => { Log.Error("Preview playback failed", e.ErrorException); SetStatus("Die Vorschau kann nicht abgespielt werden. Der Clip lässt sich trotzdem speichern."); };
            Seek.ValueChanged += (o, e) => { if (!_updating) { Pause(); Player.Position = TimeSpan.FromSeconds(e.NewValue); ShowTime(); } };
            Seek.Maximum = FrameSheet.Duration(clip);
            _timer.Tick += (o, e) => ShowTime();
            Loaded += (o, e) => { Position(); Player.Source = new Uri(_clip); Play(); };
            SourceInitialized += (o, e) => { Ui.DarkFrame(this); Position(); };
        }

        void Position()
        {
            // Bottom right of the display that was recorded, in physical pixels.
            var h = new WindowInteropHelper(this).Handle;
            var r = WindowRect(h);
            var wa = _display.WorkArea;
            int gap = (int)(20 * _display.Scale);
            for (int i = 0; i < 2; i++) // the first move can change the DPI and with it the size
            {
                Native.Win32.SetWindowPos(h, IntPtr.Zero, wa.Right - r.Width - gap, wa.Bottom - r.Height - gap, 0, 0, Native.Win32.SWP_NOSIZE | Native.Win32.SWP_NOZORDER | Native.Win32.SWP_NOACTIVATE);
                UpdateLayout();
                r = WindowRect(h);
            }
        }

        static PxRect WindowRect(IntPtr h) { Native.Win32.GetWindowRect(h, out var r); return Displays.ToPx(r); }

        void SetStatus(string text) => Status.Text = $"{text}   ({_info})";

        void Play() { _playing = true; PlayIcon.Text = PauseGlyph; Player.Play(); _timer.Start(); }
        void Pause() { _playing = false; PlayIcon.Text = PlayGlyph; Player.Pause(); _timer.Stop(); ShowTime(); }
        void Toggle() { if (_playing) Pause(); else Play(); }

        void Step(int frames)
        {
            Pause();
            double t = Math.Max(0, Math.Min(Seek.Maximum, Player.Position.TotalSeconds + frames / _fps));
            Player.Position = TimeSpan.FromSeconds(t);
            ShowTime();
        }

        void ShowTime()
        {
            double t = Math.Min(Seek.Maximum, Player.Position.TotalSeconds);
            _updating = true;
            Seek.Value = t;
            _updating = false;
            TimeText.Text = $"{t:0.0} / {Seek.Maximum:0.0} s";
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
            e.Handled = true;
            if (ctrl && e.Key == Key.C) CopyClip();
            else if (ctrl && e.Key == Key.B) CopyImages();
            else if (ctrl && e.Key == Key.S) Save(true);
            else if (ctrl && e.Key == Key.R && RetryButton.IsVisible) RetryRequested?.Invoke();
            else if (e.Key == Key.Delete) { if (!e.IsRepeat) DeleteClip(); }
            else if (e.Key == Key.Escape) Close();
            else if (e.Key == Key.Left) Step(-1);
            else if (e.Key == Key.Right) Step(1);
            else if (e.Key == Key.Space && !(Keyboard.FocusedElement is System.Windows.Controls.Button)) Toggle();
            else e.Handled = false;
        }

        bool Save(bool report)
        {
            try
            {
                if (_saved == null || !File.Exists(_saved)) _saved = _library.Save(_clip);
                if (report) SetStatus("Gespeichert in " + AppPaths.Anonymize(Path.GetDirectoryName(_saved)!));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Saving the clip failed", ex);
                SetStatus("Speichern fehlgeschlagen. Prüfe den Speicherort in den Einstellungen: " + AppPaths.Anonymize(ex.Message));
                return false;
            }
        }

        DataObject FileData()
        {
            var data = new DataObject();
            data.SetFileDropList(new StringCollection { _saved! });
            data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes((int)DragDropEffects.Copy)));
            return data;
        }

        async void CopyClip()
        {
            if (Save(false) && await ToClipboard(FileData())) SetStatus("Clip gespeichert und kopiert. Im Chat mit Strg + V einfügen");
        }

        async void CopyImages()
        {
            ImagesButton.IsEnabled = false;
            SetStatus("Einzelbilder werden erstellt …");
            try
            {
                var done = new TaskCompletionSource<BitmapSource>();
                // WPF drawing needs an STA thread.
                var t = new System.Threading.Thread(() =>
                {
                    try { done.SetResult(FrameSheet.Create(_clip)); } catch (Exception ex) { done.SetException(ex); }
                    finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
                }) { IsBackground = true };
                t.SetApartmentState(System.Threading.ApartmentState.STA);
                t.Start();
                var data = new DataObject();
                data.SetImage(await done.Task);
                if (await ToClipboard(data)) SetStatus("Einzelbilder kopiert. Im Chat mit Strg + V einfügen");
            }
            catch (Exception ex)
            {
                Log.Error("Creating the frame sheet failed", ex);
                SetStatus("Einzelbilder konnten nicht erstellt werden. Kopiere stattdessen den Clip.");
            }
            finally { ImagesButton.IsEnabled = true; }
        }

        async Task<bool> ToClipboard(DataObject data)
        {
            for (int i = 0; ; i++)
            {
                try { Clipboard.SetDataObject(data, true); return true; }
                catch (COMException ex)
                {
                    // Another program (clipboard history, remote desktop) holds the clipboard for a moment.
                    if (i == 8)
                    {
                        Log.Error("Clipboard is blocked", ex);
                        SetStatus("Die Zwischenablage ist gerade von einem anderen Programm belegt. Versuche es noch einmal.");
                        return false;
                    }
                }
                await Task.Delay(60);
            }
        }

        void ShowInFolder()
        {
            if (!Save(true)) return;
            try { Process.Start("explorer.exe", $"/select,\"{_saved}\""); }
            catch (Exception ex) { Log.Error("Explorer could not be opened", ex); }
        }

        /// <summary>Failed take: everything goes to the recycle bin, so a wrong click can be undone.</summary>
        void DeleteClip()
        {
            if (_saved != null && _library.IsUnsaved(_clip) && File.Exists(_saved))
            {
                // The saved copy is not in use, so a problem can still be shown here. The cached original is removed on closing.
                if (!ClipLibrary.Recycle(_saved, out bool cancelled))
                {
                    SetStatus(cancelled ? "Nicht gelöscht" : "Löschen fehlgeschlagen. Die Datei wird vielleicht noch von einem anderen Programm benutzt.");
                    return;
                }
                CloseClip(true);
                return;
            }
            _recycle = true;
            Close();
        }
        bool _recycle;

        void VideoMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragged || !VideoBox.IsMouseCaptured) return;
            var d = e.GetPosition(this) - _press;
            if (Math.Abs(d.X) < 6 && Math.Abs(d.Y) < 6) return;
            _dragged = true;
            VideoBox.ReleaseMouseCapture();
            if (!Save(false)) return;
            if (DragDrop.DoDragDrop(VideoBox, FileData(), DragDropEffects.Copy) != DragDropEffects.None) SetStatus("Clip gespeichert und übergeben");
            else SetStatus("Gespeichert");
        }

        /// <summary>Closes the window. An unsaved clip is only deleted if <paramref name="discard"/> is set, otherwise it stays in "Letzte Aufnahmen" for a day.</summary>
        public void CloseClip(bool discard)
        {
            _discard = discard;
            Close();
        }
        bool _discard;

        protected override void OnClosed(EventArgs e)
        {
            _timer.Stop();
            Player.Stop();
            Player.Close();
            Player.Source = null;
            base.OnClosed(e);
            if (_recycle) RecycleLater();
            else if (_library.IsUnsaved(_clip) && (_discard || _saved != null)) DeleteLater(_clip);
        }

        async void RecycleLater()
        {
            // The player releases the file with a delay.
            for (int i = 0; i < 10; i++)
            {
                await Task.Delay(300);
                if (i < 9 && InUse(_clip)) continue; // Windows itself would block for a second on a file in use
                if (ClipLibrary.Recycle(_clip, out bool cancelled) || cancelled) return;
            }
            Log.Warn("Clip is still in use and was not deleted");
            DeleteFailed?.Invoke();
        }

        static bool InUse(string path)
        {
            try { using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) return false; }
            catch (FileNotFoundException) { return false; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return true; }
        }

        static async void DeleteLater(string path)
        {
            // The player releases the file with a delay.
            for (int i = 0; i < 10; i++)
            {
                await Task.Delay(300);
                try { File.Delete(path); return; } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            Log.Warn("Cached clip is still in use, it will be removed by the next clean-up");
        }
    }
}
