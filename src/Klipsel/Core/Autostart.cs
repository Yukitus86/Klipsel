using System;
using System.Reflection;
using Microsoft.Win32;

namespace Klipsel.Core
{
    internal static class Autostart
    {
        public const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "Klipsel";
        static string Command => $"\"{Assembly.GetExecutingAssembly().Location}\" --background";

        public static bool Enabled
        {
            get { using var k = Registry.CurrentUser.OpenSubKey(KeyPath); return k?.GetValue(Name) != null; }
        }

        public static void Set(bool on)
        {
            using var k = Registry.CurrentUser.CreateSubKey(KeyPath);
            if (on) k.SetValue(Name, Command);
            else k.DeleteValue(Name, false);
        }

        /// <summary>A portable EXE may have been moved since autostart was switched on.</summary>
        public static void Refresh()
        {
            try { if (Enabled) Set(true); }
            catch (Exception ex) { Log.Warn("Autostart entry not updated: " + ex.Message); }
        }
    }
}
