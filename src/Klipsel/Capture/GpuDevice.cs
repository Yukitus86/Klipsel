using System;
using Klipsel.Native;
using Windows.Graphics.DirectX.Direct3D11;

namespace Klipsel.Capture
{
    /// <summary>D3D11 device plus the wrappers that capture and encoder need. Only exists while recording.</summary>
    internal sealed class GpuDevice : IDisposable
    {
        public IntPtr Device, Context, Manager;
        public IDirect3DDevice WinRt { get; }

        public GpuDevice()
        {
            MF.Startup();
            try
            {
                D3D11.CreateDevice(out Device, out Context);
                WinRt = D3D11.CreateWinRtDevice(Device);
                Manager = MF.DeviceManager(Device);
            }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            WinRt?.Dispose();
            Com.Release(ref Manager);
            Com.Release(ref Context);
            Com.Release(ref Device);
            MF.Shutdown();
        }
    }
}
