using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Klipsel.Native
{
    /// <summary>Draws a part of a floating point HDR frame into the BGRA composite, see Shaders\HdrToSdr.hlsl.</summary>
    internal sealed unsafe class HdrConverter : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct BufferDesc { public int Bytes, Usage, Bind, Cpu, Misc, Stride; }
        [StructLayout(LayoutKind.Sequential)] struct Viewport { public float X, Y, W, H, MinZ, MaxZ; }

        readonly IntPtr _device, _context; // owned by GpuDevice
        IntPtr _target, _vs, _ps, _params;

        public HdrConverter(IntPtr device, IntPtr context, IntPtr composite)
        {
            _device = device;
            _context = context;
            try
            {
                IntPtr p;
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Com.Fn(device, 9))(device, composite, IntPtr.Zero, &p), "CreateRenderTargetView");
                _target = p;
                _vs = Shader("HdrToSdr_VS.cso", 12);
                _ps = Shader("HdrToSdr_PS.cso", 15);
                var d = new BufferDesc { Bytes = 16, Bind = 4 };
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, BufferDesc*, IntPtr, IntPtr*, int>)Com.Fn(device, 3))(device, &d, IntPtr.Zero, &p), "CreateBuffer");
                _params = p;
            }
            catch { Dispose(); throw; }
        }

        IntPtr Shader(string name, int slot)
        {
            using var s = typeof(HdrConverter).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
            var code = new byte[s.Length];
            s.Read(code, 0, code.Length);
            IntPtr shader;
            fixed (byte* c = code)
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, byte*, IntPtr, IntPtr, IntPtr*, int>)Com.Fn(_device, slot))(_device, c, (IntPtr)code.Length, IntPtr.Zero, &shader), name);
            return shader;
        }

        public void Draw(IntPtr frame, int srcX, int srcY, int dstX, int dstY, int width, int height, double whiteScale)
        {
            IntPtr view, none = IntPtr.Zero, c = _context, rt = _target, cb = _params;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Com.Fn(_device, 7))(_device, frame, IntPtr.Zero, &view), "CreateShaderResourceView");
            var data = stackalloc float[4] { srcX - dstX, srcY - dstY, (float)whiteScale, 0 };
            var vp = new Viewport { X = dstX, Y = dstY, W = width, H = height, MaxZ = 1 };
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, float*, uint, uint, void>)Com.Fn(c, 48))(c, cb, 0, IntPtr.Zero, data, 0, 0);
            ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Com.Fn(c, 24))(c, 4);
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Com.Fn(c, 11))(c, _vs, IntPtr.Zero, 0);
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Com.Fn(c, 9))(c, _ps, IntPtr.Zero, 0);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Com.Fn(c, 16))(c, 0, 1, &cb);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Com.Fn(c, 8))(c, 0, 1, &view);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, Viewport*, void>)Com.Fn(c, 44))(c, 1, &vp);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)Com.Fn(c, 33))(c, 1, &rt, IntPtr.Zero);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, void>)Com.Fn(c, 13))(c, 3, 0);
            // Release the frame and the composite for the next steps.
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Com.Fn(c, 8))(c, 0, 1, &none);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)Com.Fn(c, 33))(c, 0, null, IntPtr.Zero);
            Marshal.Release(view);
        }

        public void Dispose()
        {
            Com.Release(ref _params);
            Com.Release(ref _ps);
            Com.Release(ref _vs);
            Com.Release(ref _target);
        }
    }
}
