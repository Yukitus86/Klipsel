using System;
using System.Runtime.InteropServices;

namespace Klipsel.Native
{
    internal static unsafe class MF
    {
        public const int NoSampleAvailable = unchecked((int)0xC00D4A3E);

        public static readonly Guid
            MajorType = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"),
            Subtype = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
            FrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"),
            FrameRate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"),
            PixelAspect = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"),
            Interlace = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"),
            Transfer = new Guid("5fb0fce9-be5c-4935-a811-ec838f8eed93"),
            Primaries = new Guid("dbfbe4d7-0740-4ee0-8192-850ab0e21935"),
            YuvMatrix = new Guid("3e23d450-2c75-4d25-a00e-b91670d12327"),
            NominalRange = new Guid("c21b8ee5-b956-4071-8daf-325edf5cab11"),
            AvgBitrate = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e"),
            Mpeg2Profile = new Guid("ad76a80b-2d5c-4e0b-b375-64e520137036"),
            MaxKeyframeSpacing = new Guid("c16eb52b-73a1-476f-8d62-839d6a020652"),
            AudioChannels = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a"),
            AudioRate = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba"),
            AudioBytesPerSecond = new Guid("1aab75c8-cfef-451c-ab95-ac034b8e1731"),
            AudioBlockAlign = new Guid("322de230-9eeb-43bd-ab7a-ff412251541d"),
            AudioBits = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"),
            Video = new Guid("73646976-0000-0010-8000-00AA00389B71"),
            Audio = new Guid("73647561-0000-0010-8000-00AA00389B71"),
            H264 = new Guid("34363248-0000-0010-8000-00AA00389B71"),
            NV12 = new Guid("3231564E-0000-0010-8000-00AA00389B71"),
            RGB32 = new Guid("00000016-0000-0010-8000-00AA00389B71"),
            PCM = new Guid("00000001-0000-0010-8000-00AA00389B71"),
            AAC = new Guid("00001610-0000-0010-8000-00AA00389B71"),
            SinkD3DManager = new Guid("ec822da2-e1e9-4b29-a0d8-563c719f5269"),
            SinkDisableThrottling = new Guid("08b845d8-2b74-4afe-9d53-be16d2d5ae4f"),
            HardwareTransforms = new Guid("a634a91c-822b-41b9-a494-4de4643612b0"),
            ReaderVideoProcessing = new Guid("0f81da2c-b537-4672-a8b2-a681b17307a3"),
            PresentationDuration = new Guid("6c990d33-bb8e-477a-8598-0d5d96fcd88a"),
            D3D11BindFlags = new Guid("eacf97ad-065c-4408-bee3-fdcbfd128be2"),
            RateControlMode = new Guid("1c0608e9-370c-4710-8a58-cb6181c42423"),
            CommonQuality = new Guid("fcbf57a3-7ea5-4b0c-9644-69b40c39c391"),
            MeanBitRate = new Guid("f7222374-2144-4815-b550-a37f8e12ee52"),
            MaxBitRate = new Guid("9651eae4-39b9-4ebf-85ef-d7f444ec7465"),
            GopSize = new Guid("95f31b26-95a4-41aa-9303-246a7fc6eef1");

        static readonly Guid IID_Allocator = new Guid("545b3a48-3283-4f62-866f-a62d8f598f9f");
        static readonly Guid IID_DxgiBuffer = new Guid("e7174cfa-1c9e-48b1-8866-626226bfc258");

        [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out IntPtr attrs, int size);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr type);
        [DllImport("mfplat.dll")] static extern int MFCreateSample(out IntPtr sample);
        [DllImport("mfplat.dll")] static extern int MFCreateMemoryBuffer(int size, out IntPtr buffer);
        [DllImport("mfplat.dll")] static extern int MFCreateDXGIDeviceManager(out int token, out IntPtr manager);
        [DllImport("mfplat.dll")] static extern int MFCreateVideoSampleAllocatorEx(ref Guid iid, out IntPtr allocator);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)]
        static extern int MFCreateSinkWriterFromURL(string url, IntPtr stream, IntPtr attrs, out IntPtr writer);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)]
        static extern int MFCreateSourceReaderFromURL(string url, IntPtr attrs, out IntPtr reader);

        public static void Startup() => Com.Check(MFStartup(0x20070, 1), "MFStartup");
        public static void Shutdown() => MFShutdown();

        public static IntPtr Attributes() { Com.Check(MFCreateAttributes(out var a, 8), "MFCreateAttributes"); return a; }
        public static IntPtr MediaType() { Com.Check(MFCreateMediaType(out var t), "MFCreateMediaType"); return t; }

        public static void Set(IntPtr a, Guid key, uint value) =>
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, uint, int>)Com.Fn(a, 21))(a, &key, value), "SetUINT32");
        public static void Set(IntPtr a, Guid key, int hi, int lo) =>
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, ulong, int>)Com.Fn(a, 22))(a, &key, ((ulong)(uint)hi << 32) | (uint)lo), "SetUINT64");
        public static void Set(IntPtr a, Guid key, Guid value) =>
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, Guid*, int>)Com.Fn(a, 24))(a, &key, &value), "SetGUID");
        public static void Set(IntPtr a, Guid key, IntPtr unk) =>
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr, int>)Com.Fn(a, 27))(a, &key, unk), "SetUnknown");
        public static bool TryGet(IntPtr a, Guid key, out uint value)
        {
            uint v = 0;
            int hr = ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, uint*, int>)Com.Fn(a, 7))(a, &key, &v);
            value = v;
            return hr >= 0;
        }
        public static ulong Get64(IntPtr a, Guid key)
        {
            ulong v = 0;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, ulong*, int>)Com.Fn(a, 8))(a, &key, &v), "GetUINT64");
            return v;
        }

        public static IntPtr DeviceManager(IntPtr device)
        {
            Com.Check(MFCreateDXGIDeviceManager(out int token, out var m), "MFCreateDXGIDeviceManager");
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, int>)Com.Fn(m, 7))(m, device, token), "ResetDevice");
            return m;
        }

        public static IntPtr VideoAllocator(IntPtr manager, IntPtr type, int count)
        {
            var iid = IID_Allocator;
            Com.Check(MFCreateVideoSampleAllocatorEx(ref iid, out var a), "MFCreateVideoSampleAllocatorEx");
            var attrs = Attributes();
            try
            {
                Set(attrs, D3D11BindFlags, D3D11.BindRenderTarget);
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Com.Fn(a, 3))(a, manager), "SetDirectXManager");
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr, IntPtr, int>)Com.Fn(a, 7))(a, 4, (uint)count, attrs, type), "InitializeSampleAllocatorEx");
                return a;
            }
            catch { Com.Release(ref a); throw; }
            finally { Com.Release(ref attrs); }
        }

        /// <summary>Returns zero when all pooled samples are still in use by the encoder.</summary>
        public static IntPtr AllocateSample(IntPtr allocator)
        {
            IntPtr s;
            int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Com.Fn(allocator, 6))(allocator, &s);
            if (hr == NoSampleAvailable) return IntPtr.Zero;
            Com.Check(hr, "AllocateSample");
            return s;
        }

        public static IntPtr SampleTexture(IntPtr sample, out int slice)
        {
            IntPtr buf, tex; uint sub;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Com.Fn(sample, 40))(sample, 0, &buf), "GetBufferByIndex");
            var dx = IntPtr.Zero;
            try
            {
                // An encoder ignores a buffer whose current length is 0.
                int max;
                ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Com.Fn(buf, 7))(buf, &max);
                ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)Com.Fn(buf, 6))(buf, max);
                dx = Com.Query(buf, IID_DxgiBuffer, "IMFDXGIBuffer");
                var iid = D3D11.IID_Texture2D;
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Com.Fn(dx, 3))(dx, &iid, &tex), "GetResource");
                ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)Com.Fn(dx, 4))(dx, &sub);
                slice = (int)sub;
                return tex;
            }
            finally { Com.Release(ref dx); Marshal.Release(buf); }
        }

        public static void SetTimes(IntPtr sample, long time, long duration)
        {
            ((delegate* unmanaged[Stdcall]<IntPtr, long, int>)Com.Fn(sample, 36))(sample, time);
            ((delegate* unmanaged[Stdcall]<IntPtr, long, int>)Com.Fn(sample, 38))(sample, duration);
        }

        public static IntPtr MemorySample(byte[] data, int length, long time, long duration)
        {
            Com.Check(MFCreateMemoryBuffer(length, out var buf), "MFCreateMemoryBuffer");
            try
            {
                IntPtr p;
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int*, int*, int>)Com.Fn(buf, 3))(buf, &p, null, null), "Lock");
                Marshal.Copy(data, 0, p, length);
                ((delegate* unmanaged[Stdcall]<IntPtr, int>)Com.Fn(buf, 4))(buf);
                ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)Com.Fn(buf, 6))(buf, length);
                Com.Check(MFCreateSample(out var s), "MFCreateSample");
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)Com.Fn(s, 42))(s, buf);
                SetTimes(s, time, duration);
                return s;
            }
            finally { Com.Release(ref buf); }
        }

        // ---- Sink writer ----
        public static IntPtr CreateWriter(string path, IntPtr attrs)
        {
            Com.Check(MFCreateSinkWriterFromURL(path, IntPtr.Zero, attrs, out var w), "MFCreateSinkWriterFromURL");
            return w;
        }
        public static int AddStream(IntPtr w, IntPtr type)
        {
            int i;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int*, int>)Com.Fn(w, 3))(w, type, &i), "AddStream");
            return i;
        }
        public static void SetInput(IntPtr w, int stream, IntPtr type, IntPtr encoderParams) =>
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr, IntPtr, int>)Com.Fn(w, 4))(w, stream, type, encoderParams), "SetInputMediaType");
        public static void BeginWriting(IntPtr w) => Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, int>)Com.Fn(w, 5))(w), "BeginWriting");
        public static void WriteSample(IntPtr w, int stream, IntPtr sample) =>
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr, int>)Com.Fn(w, 6))(w, stream, sample), "WriteSample");
        public static void FinalizeWriter(IntPtr w) => Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, int>)Com.Fn(w, 11))(w), "Finalize");

        // ---- Source reader ----
        public const uint FirstVideoStream = 0xFFFFFFFC, MediaSource = 0xFFFFFFFF;

        public static IntPtr CreateReader(string path, IntPtr attrs)
        {
            Com.Check(MFCreateSourceReaderFromURL(path, attrs, out var r), "MFCreateSourceReaderFromURL");
            return r;
        }
        public static void SetReaderType(IntPtr r, IntPtr type) =>
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, int>)Com.Fn(r, 7))(r, FirstVideoStream, IntPtr.Zero, type), "SetCurrentMediaType");
        public static IntPtr GetReaderType(IntPtr r)
        {
            IntPtr t;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)Com.Fn(r, 6))(r, FirstVideoStream, &t), "GetCurrentMediaType");
            return t;
        }
        public static long GetDuration(IntPtr r)
        {
            var key = PresentationDuration;
            var pv = stackalloc long[3];
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, Guid*, long*, int>)Com.Fn(r, 12))(r, MediaSource, &key, pv), "GetPresentationAttribute");
            return pv[1];
        }
        public static void Seek(IntPtr r, long time)
        {
            var fmt = Guid.Empty;
            var pv = stackalloc long[3];
            pv[0] = 20; pv[1] = time; pv[2] = 0; // VT_I8
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, long*, int>)Com.Fn(r, 8))(r, &fmt, pv), "SetCurrentPosition");
        }
        public static IntPtr ReadSample(IntPtr r, out uint flags, out long time)
        {
            IntPtr s; uint idx, f; long t;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, uint*, uint*, long*, IntPtr*, int>)Com.Fn(r, 9))(r, FirstVideoStream, 0, &idx, &f, &t, &s), "ReadSample");
            flags = f; time = t;
            return s;
        }
        public static byte[] SampleRows(IntPtr sample, int rowBytes, int rows)
        {
            IntPtr buf, p; int len;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Com.Fn(sample, 41))(sample, &buf), "ConvertToContiguousBuffer");
            try
            {
                Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int*, int*, int>)Com.Fn(buf, 3))(buf, &p, null, &len), "Lock");
                var data = new byte[rowBytes * rows];
                Marshal.Copy(p, data, 0, Math.Min(len, data.Length));
                ((delegate* unmanaged[Stdcall]<IntPtr, int>)Com.Fn(buf, 4))(buf);
                return data;
            }
            finally { Marshal.Release(buf); }
        }
    }
}
