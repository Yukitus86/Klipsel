using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Klipsel.Core;
using Klipsel.Native;

namespace Klipsel.UI
{
    /// <summary>One region/window/screen selection: a dimming overlay per display plus the picker panel.</summary>
    internal sealed class SelectionSession
    {
        const int EscapeHotkey = 2, ClickTolerance = 5;
        readonly MessageWindow _messages;
        readonly Settings _settings;
        readonly List<OverlayWindow> _overlays = new List<OverlayWindow>();
        readonly PickerWindow _picker;
        readonly IntPtr _previousForeground = Win32.GetForegroundWindow();
        bool _closed, _activated;
        Win32.POINT _start;

        public IReadOnlyList<DisplayInfo> Monitors { get; } = Displays.All();
        public List<WindowInfo> Windows { get; } = WindowList.All();
        public bool Dragging { get; private set; }

        /// <summary>Highlighted area in physical pixels, either the dragged rectangle or the window under the cursor.</summary>
        public PxRect Current { get; private set; }
        public string? CurrentTitle { get; private set; }

        public event Action<PxRect>? Completed;
        public event Action? Cancelled;

        public SelectionSession(MessageWindow messages, Settings settings)
        {
            _messages = messages;
            _settings = settings;
            foreach (var m in Monitors) _overlays.Add(new OverlayWindow(this, m));
            Win32.GetCursorPos(out var p);
            _picker = new PickerWindow(this, settings, Displays.At(Monitors, p.X, p.Y));
        }

        public void Show()
        {
            foreach (var o in _overlays) o.Show();
            // Owned windows always stay above their owner, also when the overlay is activated.
            _picker.Owner = _overlays[_picker.DisplayIndex];
            _picker.Show();
            Hover();

            bool escape = _messages.Register(EscapeHotkey, new Hotkey(System.Windows.Input.ModifierKeys.None, System.Windows.Input.Key.Escape), Cancel);
            // Without focus change, open menus and tooltips stay visible. Games that lock the mouse need the change.
            if (!escape || CursorIsLocked())
            {
                _activated = true;
                Log.Info($"Overlay takes the focus (escape hotkey={escape})");
                Win32.ClipCursor(IntPtr.Zero);
                _overlays[0].TakeFocus();
            }
        }

        bool CursorIsLocked()
        {
            var ci = new Win32.CURSORINFO { Size = Marshal.SizeOf(typeof(Win32.CURSORINFO)) };
            if (Win32.GetCursorInfo(ref ci) && ci.Flags == 0) return true;
            var desktop = Monitors.Aggregate(default(PxRect), (a, m) => a.Union(m.Bounds));
            return Win32.GetClipCursor(out var clip) && !Displays.ToPx(clip).Contains(desktop);
        }

        public void BeginDrag()
        {
            Win32.GetCursorPos(out _start);
            Dragging = true;
        }

        public void Move()
        {
            if (!Dragging) { Hover(); return; }
            var r = DragRect();
            if (IsClick(r)) return;
            _picker.Visibility = System.Windows.Visibility.Hidden;
            Set(r, null);
        }

        public void EndDrag()
        {
            if (!Dragging) return;
            Dragging = false;
            var r = DragRect();
            if (!IsClick(r)) { Complete(r); return; }
            var w = WindowList.At(Windows, _start.X, _start.Y);
            if (w != null) Pick(w); else Complete(Displays.At(Monitors, _start.X, _start.Y).Bounds);
        }

        PxRect DragRect()
        {
            Win32.GetCursorPos(out var p);
            return PxRect.FromPoints(_start.X, _start.Y, p.X, p.Y);
        }

        static bool IsClick(PxRect r) => r.Width < ClickTolerance && r.Height < ClickTolerance;

        void Hover()
        {
            Win32.GetCursorPos(out var p);
            var w = WindowList.At(Windows, p.X, p.Y);
            if (w != null) Set(w.Bounds, w.Title);
            else { var m = Displays.At(Monitors, p.X, p.Y); Set(m.Bounds, m.Label); }
        }

        public void Highlight(PxRect r, string title) => Set(r, title);

        void Set(PxRect r, string? title)
        {
            if (r.Equals(Current) && title == CurrentTitle) return;
            Current = r;
            CurrentTitle = title;
            foreach (var o in _overlays) o.Refresh();
        }

        public async void Pick(WindowInfo w)
        {
            if (_closed) return;
            Close(false);
            if (!Win32.IsWindow(w.Handle)) { Log.Warn("Selected window was closed"); Cancelled?.Invoke(); return; }
            try
            {
                WindowList.BringToFront(w.Handle);
                // Restoring is animated: wait until the frame stops moving.
                var last = default(PxRect);
                for (int i = 0; i < 25; i++)
                {
                    await Task.Delay(w.Minimized ? 80 : 40);
                    var now = WindowList.GetBounds(w.Handle);
                    if (!Win32.IsIconic(w.Handle) && now.Equals(last)) break;
                    last = now;
                }
                Completed?.Invoke(last);
            }
            catch (Exception ex) { Log.Error("Window selection failed", ex); Cancelled?.Invoke(); }
        }

        public void Complete(PxRect r)
        {
            if (_closed) return;
            Close(true);
            Completed?.Invoke(r);
        }

        public void Cancel()
        {
            if (_closed) return;
            Close(true);
            Cancelled?.Invoke();
        }

        void Close(bool restoreFocus)
        {
            _closed = true;
            _messages.Unregister(EscapeHotkey);
            if (_activated && restoreFocus) Win32.SetForegroundWindow(_previousForeground);
            _picker.Close();
            foreach (var o in _overlays) o.Close();
        }
    }
}
