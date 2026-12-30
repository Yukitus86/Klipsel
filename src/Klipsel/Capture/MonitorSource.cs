using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Klipsel.Core;
using Klipsel.Native;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;

namespace Klipsel.Capture
{
    /// <summary>Delivers the newest frame of one monitor through Windows.Graphics.Capture.</summary>
    internal sealed class MonitorSource : IDisposable
    {
        [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IGraphicsCaptureItemInterop
        {
            IntPtr CreateForWindow(IntPtr window, ref Guid iid);
            IntPtr CreateForMonitor(IntPtr monitor, ref Guid iid);
        }

        [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDirect3DDxgiInterfaceAccess { IntPtr GetInterface(ref Guid iid); }

        static readonly Guid IID_Item = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");

        readonly object _gate = new object();
        readonly PxRect _bounds;
        readonly double _whiteScale;
        readonly Direct3D11CaptureFramePool _pool;
        readonly GraphicsCaptureSession _session;
        Direct3D11CaptureFrame? _latest;
        bool _disposed;

        public MonitorSource(IDirect3DDevice device, DisplayInfo monitor, bool cursor)
        {
            _bounds = monitor.Bounds;
            _whiteScale = monitor.WhiteScale;
            var interop = (IGraphicsCaptureItemInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
            var iid = IID_Item;
            var ptr = interop.CreateForMonitor(monitor.Handle, ref iid);
            GraphicsCaptureItem item;
            try { item = (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(ptr); }
            finally { Marshal.Release(ptr); }

            _pool = Direct3D11CaptureFramePool.CreateFreeThreaded(device, IsHdr ? DirectXPixelFormat.R16G16B16A16Float : DirectXPixelFormat.B8G8R8A8UIntNormalized, 3, item.Size);
            _pool.FrameArrived += OnFrame;
            _session = _pool.CreateCaptureSession(item);
            try { _session.IsCursorCaptureEnabled = cursor; } catch (Exception ex) { Log.Warn("Cursor option not available: " + ex.Message); }
            try { _session.IsBorderRequired = false; } catch (Exception ex) { Log.Warn("Capture border cannot be hidden: " + ex.Message); }
        }

        /// <summary>With HDR on, 8 bit frames would cut off everything above 80 nits, which includes normal white.</summary>
        public bool IsHdr => _whiteScale > 1.001;

        public void Start() => _session.StartCapture();
        public bool HasFrame { get { lock (_gate) return _latest != null; } }

        void OnFrame(Direct3D11CaptureFramePool sender, object args)
        {
            lock (_gate)
            {
                if (_disposed) return;
                try
                {
                    // Always drain: a full pool would drop the last change before the screen goes static.
                    for (var f = sender.TryGetNextFrame(); f != null; f = sender.TryGetNextFrame())
                    {
                        _latest?.Dispose();
                        _latest = f;
                    }
                }
                catch (Exception ex) { Log.Warn("Frame skipped: " + ex.Message); }
            }
        }

        /// <summary>Copies the part of this monitor that lies inside <paramref name="region"/> to the target texture.</summary>
        public void CopyTo(IntPtr context, IntPtr target, PxRect region, HdrConverter? hdr)
        {
            lock (_gate)
            {
                if (_latest == null) return;
                var size = _latest.ContentSize;
                var part = region.Intersect(new PxRect(_bounds.X, _bounds.Y, Math.Min(_bounds.Width, size.Width), Math.Min(_bounds.Height, size.Height)));
                if (part.IsEmpty) return;
                var access = (IDirect3DDxgiInterfaceAccess)(object)_latest.Surface;
                var iid = D3D11.IID_Texture2D;
                var tex = access.GetInterface(ref iid);
                try
                {
                    var src = part.Offset(-_bounds.X, -_bounds.Y);
                    if (IsHdr) hdr!.Draw(tex, src.X, src.Y, part.X - region.X, part.Y - region.Y, src.Width, src.Height, _whiteScale);
                    else D3D11.CopyRegion(context, target, part.X - region.X, part.Y - region.Y, tex,
                        new Box { Left = src.X, Top = src.Y, Front = 0, Right = src.Right, Bottom = src.Bottom, Back = 1 });
                }
                finally { Marshal.Release(tex); }
            }
        }

        public void Dispose()
        {
            _pool.FrameArrived -= OnFrame;
            lock (_gate)
            {
                _disposed = true;
                _latest?.Dispose();
                _latest = null;
            }
            _session.Dispose();
            _pool.Dispose();
        }
    }
}
