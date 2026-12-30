using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Klipsel.Capture;
using Klipsel.Core;
using Klipsel.Native;
using Klipsel.UI;

namespace Klipsel
{
    /// <summary>Connects hotkey, selection, recorder and windows. Lives on the UI thread.</summary>
    internal sealed class AppController : IDisposable
    {
        const int CaptureHotkey = 1;
        readonly MessageWindow _messages = new MessageWindow();
        readonly Settings _settings;
        readonly ClipLibrary _library;
        readonly TrayIcon _tray;
        SelectionSession? _selection;
        Recorder? _recorder;
        PreviewWindow? _preview;
        SettingsWindow? _settingsWindow;
        bool _hotkeyActive;

        public AppController(bool background)
        {
            _settings = Settings.Load(Settings.DefaultPath, out bool firstRun);
            if (firstRun) _settings.Save(Settings.DefaultPath);
            _library = new ClipLibrary(_settings, AppPaths.Cache);
            _tray = new TrayIcon(_messages);
            _tray.LeftClick += Toggle;
            _tray.RightClick += ShowMenu;
            ApplyHotkey(_settings.Hotkey);
            Autostart.Refresh();
            Task.Run(() => _library.CleanUp(DateTime.UtcNow));

            if (!_hotkeyActive || firstRun || !background) ShowSettings();
            TrimWhenIdle();
            Log.Info($"Started, hotkey {_settings.Hotkey} active={_hotkeyActive}, displays: " + string.Join("; ", Displays.All().Select(d => $"{d.Bounds} x{d.Scale}")));
        }

        bool ApplyHotkey(Hotkey hk)
        {
            _hotkeyActive = _messages.Register(CaptureHotkey, hk, Toggle);
            _tray.SetTip(_hotkeyActive ? $"Klipsel: {hk.Display}" : "Klipsel");
            if (!_hotkeyActive) Log.Warn($"Hotkey {hk} is taken by another program");
            return _hotkeyActive;
        }

        /// <summary>Hotkey and tray click: start a selection, cancel it, or finish the running recording.</summary>
        void Toggle()
        {
            if (_recorder != null) { _recorder.Stop(); return; }
            if (_selection != null) { _selection.Cancel(); return; }
            BeginSelection();
        }

        void BeginSelection()
        {
            if (_recorder != null || _selection != null) return;
            try
            {
                _preview?.CloseClip(false);
                Recorder.Warmup();
                _selection = new SelectionSession(_messages, _settings);
                _selection.Completed += r => { _selection = null; Record(r, _settings.Duration); };
                _selection.Cancelled += () => { _selection = null; Recorder.DiscardWarmup(); TrimWhenIdle(); };
                _selection.Show();
            }
            catch (Exception ex)
            {
                Log.Error("Selection could not be opened", ex);
                _selection?.Cancel();
                _selection = null;
                Recorder.DiscardWarmup();
                _tray.Notify("Auswahl nicht möglich", "Details stehen im Protokoll (Einstellungen).");
            }
        }

        async void Record(PxRect selected, int seconds)
        {
            var monitors = Displays.All();
            var region = RegionMath.Normalize(selected, monitors.Select(m => m.Bounds).ToList());
            if (region.IsEmpty)
            {
                Recorder.DiscardWarmup();
                _tray.Notify("Keine Aufnahme", "Der gewählte Bereich liegt außerhalb der Bildschirme.");
                return;
            }
            var display = Displays.For(monitors, region);
            RecordingHud? hud = null;
            try
            {
                int fps = _settings.Fps;
                var recorder = _recorder = new Recorder(new RecordingOptions
                {
                    Region = region, Seconds = seconds, Fps = fps, Quality = _settings.Quality, MaxHeight = _settings.MaxHeight,
                    Cursor = _settings.Cursor, SystemAudio = _settings.SystemAudio, Microphone = _settings.Microphone, OutputPath = _library.NewClipPath()
                }, monitors);
                hud = new RecordingHud(recorder, region, seconds, display);
                hud.Show();
                recorder.Start();
                var result = await recorder.Completion;
                hud.Close();
                _recorder = null;
                if (result == null) { TrimWhenIdle(); return; }

                var warning = result.Warnings.Count > 0 ? string.Join(", ", result.Warnings) : null;
                var preview = OpenPreview(result.Path, result.Width, result.Height, fps, display, warning, true);
                preview.RetryRequested += () => { preview.CloseClip(true); if (_recorder == null && _selection == null) Record(region, seconds); };
            }
            catch (Exception ex)
            {
                Log.Error("Recording failed", ex);
                hud?.Close();
                _recorder = null;
                _tray.Notify("Aufnahme fehlgeschlagen", AppPaths.Anonymize(ex.Message));
                TrimWhenIdle();
            }
            _ = Task.Run(() => _library.CleanUp(DateTime.UtcNow));
        }

        /// <summary>Gives memory back once the app only waits for the hotkey again.</summary>
        async void TrimWhenIdle()
        {
            await Task.Delay(3000);
            if (_preview != null || _selection != null || _recorder != null || _settingsWindow != null) return;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Win32.SetProcessWorkingSetSize(Win32.GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
        }

        PreviewWindow OpenPreview(string path, int w, int h, double fps, DisplayInfo display, string? warning, bool retry)
        {
            _preview?.CloseClip(false);
            var p = _preview = new PreviewWindow(path, w, h, fps, _library, display, warning, retry);
            p.DeleteFailed += () => _tray.Notify("Clip nicht gelöscht", Path.GetFileName(path) + " wird noch von einem anderen Programm benutzt.");
            p.Closed += (s, e) => { if (_preview == p) _preview = null; TrimWhenIdle(); };
            p.Show();
            Ui.BringToFront(p);
            return p;
        }

        async void OpenRecent(string path)
        {
            try
            {
                var first = await Task.Run(() => FrameSheet.ReadFrames(path, 1));
                var all = Displays.All();
                Win32.GetCursorPos(out var c);
                OpenPreview(path, first[0].Image.PixelWidth, first[0].Image.PixelHeight, _settings.Fps, Displays.At(all, c.X, c.Y), null, false);
            }
            catch (Exception ex)
            {
                Log.Error("Clip could not be opened", ex);
                _tray.Notify("Clip nicht lesbar", Path.GetFileName(path));
            }
        }

        public void ShowSettings()
        {
            if (_settingsWindow != null)
            {
                Ui.BringToFront(_settingsWindow);
                return;
            }
            _settingsWindow = new SettingsWindow(_settings, ApplyHotkey, () => _messages.Unregister(CaptureHotkey), _hotkeyActive);
            _settingsWindow.Closed += (s, e) => { _settingsWindow = null; TrimWhenIdle(); };
            _settingsWindow.CaptureRequested += BeginSelection;
            _settingsWindow.Show();
            Ui.BringToFront(_settingsWindow);
        }

        void ShowMenu()
        {
            if (_selection != null) return;
            var menu = new ContextMenu { Placement = PlacementMode.MousePoint };
            void Item(string text, Action click, string? gesture = null, bool enabled = true)
            {
                var i = new MenuItem { Header = text, InputGestureText = gesture ?? "", IsEnabled = enabled };
                i.Click += (s, e) => click();
                menu.Items.Add(i);
            }
            Item(_recorder != null ? "Aufnahme beenden" : "Aufnehmen", Toggle, _hotkeyActive ? _settings.Hotkey.Display : null);
            menu.Items.Add(new Separator());
            var recent = _library.Recent(6);
            if (recent.Count == 0) Item("Noch keine Aufnahmen", () => { }, null, false);
            foreach (var f in recent)
            {
                var path = f.FullName;
                var t = f.LastWriteTime;
                Item((t.Date == DateTime.Today ? "Heute" : t.Date == DateTime.Today.AddDays(-1) ? "Gestern" : t.ToString("dd.MM.yyyy")) + t.ToString(", HH:mm:ss"),
                    () => OpenRecent(path), _library.IsUnsaved(path) ? "nicht gespeichert" : null, _recorder == null);
            }
            Item("Ordner öffnen", OpenFolder);
            menu.Items.Add(new Separator());
            Item("Einstellungen", ShowSettings);
            Item("Beenden", () => Application.Current.Shutdown());

            // Without a foreground window of our own the menu would not close on an outside click.
            Win32.SetForegroundWindow(_messages.Handle);
            menu.IsOpen = true;
        }

        void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(_settings.SaveFolder);
                System.Diagnostics.Process.Start("explorer.exe", $"\"{_settings.SaveFolder}\"");
            }
            catch (Exception ex) { Log.Error("Folder could not be opened", ex); _tray.Notify("Ordner nicht erreichbar", AppPaths.Anonymize(_settings.SaveFolder)); }
        }

        public void Dispose()
        {
            _selection?.Cancel();
            if (_recorder != null) { _recorder.Cancel(); _recorder.Completion.ContinueWith(_ => { }).Wait(3000); }
            _tray.Dispose();
            _messages.Dispose();
        }
    }
}
