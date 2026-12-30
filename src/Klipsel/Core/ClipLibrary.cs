using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Klipsel.Core
{
    /// <summary>New clips live in a cache folder until they are saved; unsaved ones expire after a day.</summary>
    internal sealed class ClipLibrary
    {
        static readonly Regex OwnName = new Regex(@"^(Klipsel|QuickCapture)_\d{4}-\d\d-\d\d_\d\d-\d\d-\d\d(_\d+)?\.mp4$", RegexOptions.IgnoreCase);
        readonly Settings _settings;
        readonly string _cache;

        public ClipLibrary(Settings settings, string cache) { _settings = settings; _cache = cache; }

        public string NewClipPath() => Unique(_cache, $"Klipsel_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.mp4");

        public bool IsUnsaved(string path) =>
            string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(_cache), StringComparison.OrdinalIgnoreCase);

        /// <summary>Copies the clip to the save folder and returns the final path. Copying works while the preview still plays the file.</summary>
        public string Save(string clip)
        {
            if (!IsUnsaved(clip)) return clip;
            Directory.CreateDirectory(_settings.SaveFolder);
            var target = Unique(_settings.SaveFolder, Path.GetFileName(clip));
            File.Copy(clip, target);
            return target;
        }

        static string Unique(string dir, string name)
        {
            var path = Path.Combine(dir, name);
            for (int i = 2; File.Exists(path); i++)
                path = Path.Combine(dir, $"{Path.GetFileNameWithoutExtension(name)}_{i}{Path.GetExtension(name)}");
            return path;
        }

        public List<FileInfo> Recent(int count) =>
            Clips(_settings.SaveFolder).Concat(Clips(_cache)).OrderByDescending(f => f.LastWriteTimeUtc)
                .GroupBy(f => f.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Take(count).ToList();

        static IEnumerable<FileInfo> Clips(string dir)
        {
            try { return Directory.Exists(dir) ? new DirectoryInfo(dir).GetFiles("*.mp4").Where(f => OwnName.IsMatch(f.Name)).ToArray() : Array.Empty<FileInfo>(); }
            catch (Exception ex) { Log.Warn("Clip folder not readable: " + ex.Message); return Array.Empty<FileInfo>(); }
        }

        /// <summary>Only ever touches files that carry Klipsel's own name pattern.</summary>
        public void CleanUp(DateTime nowUtc)
        {
            Remove(_cache, nowUtc.AddDays(-1));
            if (_settings.AutoDelete) Remove(_settings.SaveFolder, nowUtc.AddDays(-_settings.KeepDays));
        }

        static void Remove(string dir, DateTime before)
        {
            foreach (var f in Clips(dir).Where(f => f.LastWriteTimeUtc < before)) TryDelete(f.FullName);
        }

        /// <summary>Moves a file to the recycle bin. Windows asks first if the drive has none; <paramref name="cancelled"/> is the answer "no".</summary>
        public static bool Recycle(string path, out bool cancelled)
        {
            var op = new Native.Win32.SHFILEOPSTRUCT
            {
                Func = Native.Win32.FO_DELETE, From = Path.GetFullPath(path) + "\0",
                Flags = Native.Win32.FOF_SILENT | Native.Win32.FOF_NOCONFIRMATION | Native.Win32.FOF_ALLOWUNDO | Native.Win32.FOF_NOERRORUI | Native.Win32.FOF_WANTNUKEWARNING
            };
            int code = Native.Win32.SHFileOperation(ref op);
            bool gone = !File.Exists(path);
            cancelled = !gone && (code == 1223 || (code == 0 && op.Aborted)); // ERROR_CANCELLED
            if (!gone && !cancelled) Log.Warn($"Could not recycle {Path.GetFileName(path)}: code {code}");
            return gone;
        }

        public static bool TryDelete(string path)
        {
            try { File.Delete(path); return true; }
            catch (Exception ex) { Log.Warn($"Could not delete {Path.GetFileName(path)}: {ex.Message}"); return false; }
        }
    }
}
