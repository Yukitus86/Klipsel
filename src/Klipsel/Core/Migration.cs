using System;
using System.IO;
using Microsoft.Win32;

namespace Klipsel.Core
{
    /// <summary>Takes over settings, clips and autostart from the time when the app was called QuickCapture.</summary>
    internal static class Migration
    {
        public const string OldName = "QuickCapture";

        public static void Run()
        {
            string Sibling(string dir) => Path.Combine(Path.GetDirectoryName(dir)!, OldName);
            Run(Sibling(AppPaths.Roaming), AppPaths.Roaming, Sibling(AppPaths.Local), AppPaths.Local, Sibling(Settings.DefaultFolder), Settings.DefaultFolder);
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(Autostart.KeyPath, true);
                if (k?.GetValue(OldName) == null) return;
                k.DeleteValue(OldName, false);
                Autostart.Set(true);
            }
            catch (Exception ex) { Log.Warn("Old autostart entry not migrated: " + ex.Message); }
        }

        internal static void Run(string oldRoaming, string roaming, string oldLocal, string local, string oldVideos, string videos)
        {
            string oldIni = Path.Combine(oldRoaming, "settings.ini"), ini = Path.Combine(roaming, "settings.ini");
            if (File.Exists(ini) || !File.Exists(oldIni)) return;
            try
            {
                var s = Settings.Load(oldIni, out _);
                if (string.Equals(s.SaveFolder.TrimEnd('\\'), oldVideos, StringComparison.OrdinalIgnoreCase))
                {
                    if (Directory.Exists(oldVideos) && !Directory.Exists(videos)) Directory.Move(oldVideos, videos);
                    if (!Directory.Exists(oldVideos)) s.SaveFolder = videos;
                }
                string oldClips = Path.Combine(oldLocal, "clips"), clips = Path.Combine(local, "clips");
                if (Directory.Exists(oldClips) && !Directory.Exists(clips))
                {
                    Directory.CreateDirectory(local);
                    Directory.Move(oldClips, clips);
                }
                s.Save(ini);
                Log.Info("Settings and clips taken over from " + OldName);
            }
            catch (Exception ex) { Log.Error("Taking over old data failed", ex); }
        }
    }
}
