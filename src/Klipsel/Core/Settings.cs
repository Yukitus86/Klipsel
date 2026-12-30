using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Klipsel.Capture;

namespace Klipsel.Core
{
    /// <summary>User settings, stored as a small key=value file in %APPDATA%\Klipsel.</summary>
    internal sealed class Settings
    {
        public static readonly int[] Durations = { 3, 5, 10, 15, 30 };
        public static readonly int[] FrameRates = { 15, 24, 30, 60 };
        public static readonly int[] HeightLimits = { 0, 1080, 720 };
        public static readonly int[] KeepDaysChoices = { 1, 7, 14, 30, 90 };

        public Hotkey Hotkey = Hotkey.Default;
        public int Duration = 5, Fps = 30, MaxHeight, KeepDays = 14;
        public ClipQuality Quality = ClipQuality.Balanced;
        public bool Cursor = true, SystemAudio, Microphone, AutoDelete, ShowPicker = true;
        public string SaveFolder = DefaultFolder;

        public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Klipsel");
        public static string DefaultPath => Path.Combine(AppPaths.Roaming, "settings.ini");

        public static Settings Load(string path, out bool firstRun)
        {
            var s = new Settings();
            firstRun = !File.Exists(path);
            if (firstRun) return s;
            try
            {
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var line in File.ReadAllLines(path))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) map[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
                int Num(string k, int def, int[] allowed) =>
                    map.TryGetValue(k, out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && allowed.Contains(n) ? n : def;
                bool Flag(string k, bool def) => map.TryGetValue(k, out var v) ? v == "1" : def;

                if (map.TryGetValue("hotkey", out var hk) && Hotkey.TryParse(hk, out var parsed)) s.Hotkey = parsed;
                s.Duration = Num("duration", s.Duration, Durations);
                s.Fps = Num("fps", s.Fps, FrameRates);
                s.MaxHeight = Num("maxheight", s.MaxHeight, HeightLimits);
                s.KeepDays = Num("keepdays", s.KeepDays, KeepDaysChoices);
                if (map.TryGetValue("quality", out var q) && Enum.TryParse(q, true, out ClipQuality cq) && Enum.IsDefined(typeof(ClipQuality), cq)) s.Quality = cq;
                s.Cursor = Flag("cursor", s.Cursor);
                s.SystemAudio = Flag("systemaudio", s.SystemAudio);
                s.Microphone = Flag("microphone", s.Microphone);
                s.AutoDelete = Flag("autodelete", s.AutoDelete);
                s.ShowPicker = Flag("showpicker", s.ShowPicker);
                if (map.TryGetValue("savefolder", out var dir) && dir.Length > 0)
                {
                    dir = Environment.ExpandEnvironmentVariables(dir);
                    if (Path.IsPathRooted(dir)) s.SaveFolder = dir;
                }
            }
            catch (Exception ex) { Log.Error("Settings could not be read, using defaults", ex); }
            return s;
        }

        public void Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string F(bool b) => b ? "1" : "0";
                var tmp = path + ".tmp";
                File.WriteAllLines(tmp, new[]
                {
                    "hotkey=" + Hotkey, "duration=" + Duration, "fps=" + Fps, "quality=" + Quality, "maxheight=" + MaxHeight,
                    "cursor=" + F(Cursor), "systemaudio=" + F(SystemAudio), "microphone=" + F(Microphone),
                    "savefolder=" + AppPaths.Anonymize(SaveFolder), "autodelete=" + F(AutoDelete), "keepdays=" + KeepDays, "showpicker=" + F(ShowPicker)
                });
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            }
            catch (Exception ex) { Log.Error("Settings could not be saved", ex); }
        }
    }
}
