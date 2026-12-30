using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Klipsel.Capture;
using Klipsel.Core;

namespace Klipsel.UI
{
    /// <summary>Every change is applied and stored at once, there is no save button.</summary>
    internal partial class SettingsWindow : Window
    {
        readonly Settings _s;
        readonly Func<Hotkey, bool> _applyHotkey;
        readonly Action _suspendHotkey;
        bool _listening;

        public event Action? CaptureRequested;

        public SettingsWindow(Settings settings, Func<Hotkey, bool> applyHotkey, Action suspendHotkey, bool hotkeyActive)
        {
            InitializeComponent();
            _s = settings;
            _applyHotkey = applyHotkey;
            _suspendHotkey = suspendHotkey;
            MaxHeight = SystemParameters.WorkArea.Height - 20;
            SourceInitialized += (o, e) => Ui.DarkFrame(this);

            var v = typeof(SettingsWindow).Assembly.GetName().Version;
            AppName.Text = "Klipsel";
            VersionText.Text = $"  Version {v.Major}.{v.Minor}" + (v.Build > 0 ? "." + v.Build : "");
            var icon = System.Windows.Media.Imaging.BitmapDecoder.Create(new Uri("pack://application:,,,/Assets/Klipsel.ico"),
                System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            Logo.Source = icon.Frames.OrderBy(f => f.PixelWidth).First(f => f.PixelWidth >= 64);

            ShowHotkey();
            if (!hotkeyActive) Hint($"{_s.Hotkey.Display} wird schon von einem anderen Programm benutzt. Wähle eine andere Kombination.");

            Fill(Duration, Settings.Durations, _s.Duration, d => d + " Sekunden", v => _s.Duration = v);
            Fill(Fps, Settings.FrameRates, _s.Fps, f => f + " FPS", v => _s.Fps = v);
            Fill(Quality, new[] { ClipQuality.Small, ClipQuality.Balanced, ClipQuality.High }, _s.Quality,
                q => q == ClipQuality.Small ? "Kleine Datei" : q == ClipQuality.High ? "Hohe Qualität" : "Ausgewogen", v => _s.Quality = v);
            Fill(MaxHeight_, Settings.HeightLimits, _s.MaxHeight, h => h == 0 ? "Original" : $"Höchstens {h}p", v => _s.MaxHeight = v);
            Fill(KeepDays, Settings.KeepDaysChoices, _s.KeepDays, d => d == 1 ? "1 Tag" : d + " Tagen", v => _s.KeepDays = v);
            Bind(Cursor_, _s.Cursor, v => _s.Cursor = v);
            Bind(SystemAudio, _s.SystemAudio, v => _s.SystemAudio = v);
            Bind(Microphone, _s.Microphone, v => _s.Microphone = v);
            Bind(AutoDelete, _s.AutoDelete, v => { _s.AutoDelete = v; KeepDays.IsEnabled = v; });
            KeepDays.IsEnabled = _s.AutoDelete;
            FolderText.Text = AppPaths.Anonymize(_s.SaveFolder);

            AutostartBox.IsChecked = Autostart.Enabled;
            AutostartBox.Click += (o, e) =>
            {
                try { Autostart.Set(AutostartBox.IsChecked == true); }
                catch (Exception ex) { Log.Error("Autostart could not be changed", ex); AutostartBox.IsChecked = Autostart.Enabled; }
            };
            FolderButton.Click += (o, e) => PickFolder();
            CaptureButton.Click += (o, e) => { Close(); CaptureRequested?.Invoke(); };
            LogButton.Click += (o, e) => { Log.Info("Log opened"); try { Process.Start("notepad.exe", $"\"{Log.FilePath}\""); } catch (Exception ex) { Log.Error("Log could not be opened", ex); } };
            HotkeyButton.Click += (o, e) => Listen();
            HotkeyButton.LostKeyboardFocus += (o, e) => StopListening();
            PreviewKeyDown += OnKey;
            // Windows reports the print key only when it is released.
            PreviewKeyUp += (o, e) => { if (_listening && e.Key == Key.PrintScreen) OnKey(o, e); };
            Deactivated += (o, e) => StopListening();
            Closed += (o, e) => StopListening();
        }

        void Store() => _s.Save(Settings.DefaultPath);

        void Fill<T>(ComboBox box, T[] values, T current, Func<T, string> text, Action<T> set)
        {
            foreach (var v in values) box.Items.Add(new ComboBoxItem { Content = text(v), Tag = v });
            box.SelectedIndex = Array.IndexOf(values, current);
            box.SelectionChanged += (o, e) => { if (box.SelectedIndex >= 0) { set(values[box.SelectedIndex]); Store(); } };
        }

        void Bind(CheckBox box, bool value, Action<bool> set)
        {
            box.IsChecked = value;
            box.Click += (o, e) => { set(box.IsChecked == true); Store(); };
        }

        void ShowHotkey()
        {
            HotkeyButton.Content = _s.Hotkey.Display;
            Intro.Text = $"{_s.Hotkey.Display} drücken, Bereich aufziehen, fertig. Klipsel läuft unten rechts im Infobereich weiter.";
        }

        void Hint(string? text)
        {
            HotkeyHint.Text = text ?? "";
            HotkeyHint.Visibility = text == null ? Visibility.Collapsed : Visibility.Visible;
        }

        void Listen()
        {
            if (_listening) return;
            _listening = true;
            _suspendHotkey(); // otherwise pressing the current combination would start a recording
            HotkeyButton.Content = "Tasten drücken …";
            Hint(null);
        }

        void StopListening()
        {
            if (!_listening) return;
            _listening = false;
            if (!_applyHotkey(_s.Hotkey)) Hint($"{_s.Hotkey.Display} wird schon von einem anderen Programm benutzt. Wähle eine andere Kombination.");
            ShowHotkey();
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (!_listening) { if (e.Key == Key.Escape) Close(); return; }
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key;
            if (key == Key.Escape) { StopListening(); return; }
            if (Hotkey.IsModifier(key)) return;
            var mods = Keyboard.Modifiers;
            // WPF leaves the Windows key out of Keyboard.Modifiers.
            if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) mods |= ModifierKeys.Windows;
            var hk = new Hotkey(mods, key);
            if (!hk.IsUsable) { Hint("Kombiniere die Taste mit Strg, Alt oder Win, oder nimm eine F-Taste."); return; }
            if (!_applyHotkey(hk)) { Hint($"{hk.Display} wird schon von Windows oder einem anderen Programm benutzt."); return; }
            _s.Hotkey = hk;
            _listening = false;
            Store();
            Hint(null);
            ShowHotkey();
        }

        void PickFolder()
        {
            var path = FolderDialog.Show(this, _s.SaveFolder);
            if (path == null) return;
            _s.SaveFolder = path;
            FolderText.Text = AppPaths.Anonymize(path);
            Store();
        }
    }
}
