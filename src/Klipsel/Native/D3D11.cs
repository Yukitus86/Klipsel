using System;
using System.Runtime.InteropServices;

namespace Klipsel.Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT
    {
        public int Left, Top, Right, Bottom;
        public RECT(int l, int t, int r, int b) { Left = l; Top = t; Right = r; Bottom = b; }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct TextureDesc
    {
        public int Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CpuAccess, Misc;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Box { public int Left, Top, Front, Right, Bottom, Back; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct VideoContentDesc
    {
        public int FrameFormat, InRateNum, InRateDen, InWidth, InHeight, OutRateNum, OutRateDen, OutWidth, OutHeight, Usage;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct InputViewDesc { public int FourCC, Dimension, MipSlice, ArraySlice; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct OutputViewDesc { public int Dimension, MipSlice, FirstArraySlice, ArraySize; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct VideoStream
    {
        public int Enable, OutputIndex, InputFrame, PastFrames, FutureFrames;
        public IntPtr PastSurfaces, InputSurface, FutureSurfaces, PastRight, InputRight, FutureRight;
    }

    internal static unsafe class D3D11
    {
        public const int FormatBgra = 87, FormatNv12 = 103;
        public const int BindShaderResource = 0x8, BindRenderTarget = 0x20;

        static Guid IID_Multithread = new Guid("9B7E4E00-342C-4106-A19F-4F2704F689F0");
        static readonly Guid IID_DxgiDevice = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
        public static readonly Guid IID_VideoDevice = new Guid("10EC4D5B-975A-4689-B9E4-D0AAC30FE333");
        public static readonly Guid IID_VideoContext = new Guid("61F21C45-3C0E-4a74-9CEA-67100D9AD5E4");
        public static Guid IID_Texture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr levels,
            uint levelCount, uint sdk, out IntPtr device, out int level, out IntPtr context);

        [DllImport("d3d11.dll")]
        static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr inspectable);

        public static void CreateDevice(out IntPtr device, out IntPtr context)
        {
            const uint bgra = 0x20, video = 0x800;
            int hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, bgra | video, IntPtr.Zero, 0, 7, out device, out _, out context);
            Com.Check(hr, "D3D11CreateDevice");
            var mt = Com.Query(context, IID_Multithread, "ID3D11Multithread");
            ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)Com.Fn(mt, 5))(mt, 1);
            Com.Release(ref mt);
        }

        public static Windows.Graphics.DirectX.Direct3D11.IDirect3DDevice CreateWinRtDevice(IntPtr device)
        {
            var dxgi = Com.Query(device, IID_DxgiDevice, "IDXGIDevice");
            try
            {
                Com.Check(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out var insp), "CreateDirect3D11DeviceFromDXGIDevice");
                try { return (Windows.Graphics.DirectX.Direct3D11.IDirect3DDevice)Marshal.GetObjectForIUnknown(insp); }
                finally { Marshal.Release(insp); }
            }
            finally { Marshal.Release(dxgi); }
        }

        public static IntPtr CreateTexture(IntPtr device, int width, int height, int format, int bind)
        {
            var d = new TextureDesc { Width = width, Height = height, MipLevels = 1, ArraySize = 1, Format = format, SampleCount = 1, BindFlags = bind };
            IntPtr tex;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, TextureDesc*, IntPtr, IntPtr*, int>)Com.Fn(device, 5))(device, &d, IntPtr.Zero, &tex), "CreateTexture2D");
            return tex;
        }

        public static TextureDesc GetDesc(IntPtr texture)
        {
            TextureDesc d;
            ((delegate* unmanaged[Stdcall]<IntPtr, TextureDesc*, void>)Com.Fn(texture, 10))(texture, &d);
            return d;
        }

        public static void ClearBlack(IntPtr device, IntPtr context, IntPtr texture)
        {
            IntPtr rtv;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Com.Fn(device, 9))(device, texture, IntPtr.Zero, &rtv), "CreateRenderTargetView");
            var c = stackalloc float[4] { 0, 0, 0, 1 };
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, float*, void>)Com.Fn(context, 50))(context, rtv, c);
            Marshal.Release(rtv);
        }

        public static void CopyRegion(IntPtr context, IntPtr dst, int x, int y, IntPtr src, Box box) =>
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint, uint, uint, IntPtr, uint, Box*, void>)Com.Fn(context, 46))
                (context, dst, 0, (uint)x, (uint)y, 0, src, 0, &box);
    }

    /// <summary>GPU colour conversion and scaling: BGRA texture in, BT.709 NV12 texture out.</summary>
    internal sealed unsafe class VideoConverter : IDisposable
    {
        IntPtr _dev, _ctx, _enum, _proc, _inView;

        public VideoConverter(IntPtr device, IntPtr context, IntPtr source, int inW, int inH, int outW, int outH, int fps)
        {
            try
            {
                _dev = Com.Query(device, D3D11.IID_VideoDevice, "ID3D11VideoDevice");
                _ctx = Com.Query(context, D3D11.IID_VideoContext, "ID3D11VideoContext");
                var desc = new VideoContentDesc { InRateNum = fps, InRateDen = 1, InWidth = inW, InHeight = inH, OutRateNum = fps, OutRateDen = 1, OutWidth = outW, OutHeight = outH, Usage = 1 };
                IntPtr e, p, v;
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, VideoContentDesc*, IntPtr*, int>)Com.Fn(_dev, 10))(_dev, &desc, &e), "CreateVideoProcessorEnumerator");
                _enum = e;
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr*, int>)Com.Fn(_dev, 4))(_dev, _enum, 0, &p), "CreateVideoProcessor");
                _proc = p;
                var ivd = new InputViewDesc { Dimension = 1 };
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, InputViewDesc*, IntPtr*, int>)Com.Fn(_dev, 8))(_dev, source, _enum, &ivd, &v), "CreateVideoProcessorInputView");
                _inView = v;

                RECT src = new RECT(0, 0, inW, inH), dst = new RECT(0, 0, outW, outH);
                uint rgbFull = 0, yuv709Limited = 0x14;
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, RECT*, void>)Com.Fn(_ctx, 13))(_ctx, _proc, 1, &dst);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint*, void>)Com.Fn(_ctx, 15))(_ctx, _proc, &yuv709Limited);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, void>)Com.Fn(_ctx, 27))(_ctx, _proc, 0, 0);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, uint*, void>)Com.Fn(_ctx, 28))(_ctx, _proc, 0, &rgbFull);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, RECT*, void>)Com.Fn(_ctx, 30))(_ctx, _proc, 0, 1, &src);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, RECT*, void>)Com.Fn(_ctx, 31))(_ctx, _proc, 0, 1, &dst);
                // Vendor "enhancements" would change colours and sharpness.
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, void>)Com.Fn(_ctx, 37))(_ctx, _proc, 0, 0);
            }
            catch { Dispose(); throw; }
        }

        public void Convert(IntPtr target, int slice, uint frame)
        {
            var ovd = D3D11.GetDesc(target).ArraySize > 1
                ? new OutputViewDesc { Dimension = 2, FirstArraySlice = slice, ArraySize = 1 }
                : new OutputViewDesc { Dimension = 1 };
            IntPtr view;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, OutputViewDesc*, IntPtr*, int>)Com.Fn(_dev, 9))(_dev, target, _enum, &ovd, &view), "CreateVideoProcessorOutputView");
            var s = new VideoStream { Enable = 1, InputSurface = _inView };
            int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, uint, VideoStream*, int>)Com.Fn(_ctx, 53))(_ctx, _proc, view, frame, 1, &s);
            Marshal.Release(view);
            Com.Check(hr, "VideoProcessorBlt");
        }

        public void Dispose()
        {
            Com.Release(ref _inView);
            Com.Release(ref _proc);
            Com.Release(ref _enum);
            Com.Release(ref _ctx);
            Com.Release(ref _dev);
        }
    }
}
