using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace Klipsel.Core
{
    internal readonly struct Hotkey : IEquatable<Hotkey>
    {
        public readonly ModifierKeys Modifiers;
        public readonly Key Key;
        public Hotkey(ModifierKeys m, Key k) { Modifiers = m; Key = k; }

        public static readonly Hotkey Default = new Hotkey(ModifierKeys.Control | ModifierKeys.Alt, Key.R);

        /// <summary>A plain letter as global hotkey would make that letter unusable everywhere else.</summary>
        public bool IsUsable => Key != Key.None && Key != Key.Escape && !IsModifier(Key) &&
            ((Modifiers & ~ModifierKeys.Shift) != 0 || (Key >= Key.F1 && Key <= Key.F24) || Key == Key.PrintScreen || Key == Key.Pause);

        public static bool IsModifier(Key k) => k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt ||
            k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin || k == Key.System;

        /// <summary>Invariant form for the settings file.</summary>
        public override string ToString() => string.Join("+", Mods("Ctrl", "Alt", "Shift", "Win").Concat(new[] { Key.ToString() }));

        public string Display => string.Join(" + ", Mods("Strg", "Alt", "Umschalt", "Win").Concat(new[] { KeyName }));

        IEnumerable<string> Mods(string c, string a, string s, string w)
        {
            if ((Modifiers & ModifierKeys.Control) != 0) yield return c;
            if ((Modifiers & ModifierKeys.Alt) != 0) yield return a;
            if ((Modifiers & ModifierKeys.Shift) != 0) yield return s;
            if ((Modifiers & ModifierKeys.Windows) != 0) yield return w;
        }

        string KeyName
        {
            get
            {
                if (Key >= Key.D0 && Key <= Key.D9) return ((int)Key - (int)Key.D0).ToString();
                if (Key >= Key.NumPad0 && Key <= Key.NumPad9) return "Num " + ((int)Key - (int)Key.NumPad0);
                switch (Key)
                {
                    case Key.PrintScreen: return "Druck";
                    case Key.Space: return "Leertaste";
                    case Key.Return: return "Eingabe";
                    case Key.Insert: return "Einfg";
                    case Key.Delete: return "Entf";
                    case Key.Home: return "Pos1";
                    case Key.End: return "Ende";
                    case Key.PageUp: return "Bild auf";
                    case Key.PageDown: return "Bild ab";
                    default:
                        var n = Key.ToString();
                        if (!n.StartsWith("Oem")) return n;
                        int ch = MapVirtualKey(KeyInterop.VirtualKeyFromKey(Key), 2) & 0xFFFF;
                        return ch > 32 ? ((char)ch).ToString() : n;
                }
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int MapVirtualKey(int code, int type);

        public static bool TryParse(string text, out Hotkey result)
        {
            result = default;
            var parts = text.Split('+');
            var mods = ModifierKeys.None;
            foreach (var p in parts.Take(parts.Length - 1))
                switch (p.Trim().ToLowerInvariant())
                {
                    case "ctrl": mods |= ModifierKeys.Control; break;
                    case "alt": mods |= ModifierKeys.Alt; break;
                    case "shift": mods |= ModifierKeys.Shift; break;
                    case "win": mods |= ModifierKeys.Windows; break;
                    default: return false;
                }
            if (!Enum.TryParse(parts[parts.Length - 1].Trim(), true, out Key key)) return false;
            result = new Hotkey(mods, key);
            return result.IsUsable;
        }

        public bool Equals(Hotkey o) => o.Modifiers == Modifiers && o.Key == Key;
        public override bool Equals(object? obj) => obj is Hotkey h && Equals(h);
        public override int GetHashCode() => ((int)Modifiers << 16) ^ (int)Key;
    }
}
