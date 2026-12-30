using System;
using System.IO;

namespace Klipsel.Core
{
    internal static class Log
    {
        const long MaxBytes = 512 * 1024;
        static readonly object Gate = new object();
        public static string FilePath { get; } = Path.Combine(AppPaths.Local, "klipsel.log");

        public static void Info(string message) => Write("INFO", message);
        public static void Warn(string message) => Write("WARN", message);
        public static void Error(string message, Exception? ex = null) => Write("ERROR", ex == null ? message : message + ": " + ex);

        static void Write(string level, string message)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(AppPaths.Local);
                    var fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > MaxBytes)
                    {
                        var old = FilePath + ".old";
                        File.Delete(old);
                        File.Move(FilePath, old);
                    }
                    File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level,-5} {AppPaths.Anonymize(message)}{Environment.NewLine}");
                }
            }
            catch { /* logging must never break the app */ }
        }
    }

    internal static class AppPaths
    {
        static readonly string Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        public static string Local { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Klipsel");
        public static string Roaming { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Klipsel");
        public static string Cache => Path.Combine(Local, "clips");

        /// <summary>Replaces the user folder so that no user name is shown in the UI or written to the log.</summary>
        public static string Anonymize(string text)
        {
            if (string.IsNullOrEmpty(text) || Profile.Length < 4) return text;
            int i;
            while ((i = text.IndexOf(Profile, StringComparison.OrdinalIgnoreCase)) >= 0)
                text = text.Substring(0, i) + "%USERPROFILE%" + text.Substring(i + Profile.Length);
            return text;
        }
    }
}
