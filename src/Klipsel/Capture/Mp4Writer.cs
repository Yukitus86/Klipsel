using System;
using Klipsel.Core;
using Klipsel.Native;

namespace Klipsel.Capture
{
    /// <summary>H.264/AAC MP4 writer on top of the Media Foundation sink writer.</summary>
    internal sealed class Mp4Writer : IDisposable
    {
        const int AudioRate = 48000;
        IntPtr _writer, _allocator;
        readonly int _video, _audio = -1, _fps;
        public bool Hardware { get; }

        public Mp4Writer(string path, GpuDevice gpu, int width, int height, int fps, ClipQuality quality, bool hardware, bool audio)
        {
            Hardware = hardware;
            _fps = fps;
            IntPtr attrs = MF.Attributes(), outT = IntPtr.Zero, inT = IntPtr.Zero, enc = IntPtr.Zero;
            try
            {
                MF.Set(attrs, MF.HardwareTransforms, hardware ? 1u : 0u);
                MF.Set(attrs, MF.SinkDisableThrottling, 1u);
                MF.Set(attrs, MF.SinkD3DManager, gpu.Manager);
                _writer = MF.CreateWriter(path, attrs);

                uint bitrate = Bitrate(width, height, fps, quality);
                outT = MF.MediaType();
                MF.Set(outT, MF.MajorType, MF.Video);
                MF.Set(outT, MF.Subtype, MF.H264);
                MF.Set(outT, MF.AvgBitrate, bitrate);
                MF.Set(outT, MF.Mpeg2Profile, 100u);
                MF.Set(outT, MF.MaxKeyframeSpacing, (uint)(fps * 2));
                VideoFormat(outT, width, height, fps);
                _video = MF.AddStream(_writer, outT);

                inT = MF.MediaType();
                MF.Set(inT, MF.MajorType, MF.Video);
                MF.Set(inT, MF.Subtype, MF.NV12);
                VideoFormat(inT, width, height, fps);

                enc = MF.Attributes();
                MF.Set(enc, MF.RateControlMode, 1u); // peak constrained VBR: static screens cost next to nothing
                MF.Set(enc, MF.MeanBitRate, bitrate);
                MF.Set(enc, MF.MaxBitRate, bitrate * 2);
                MF.Set(enc, MF.GopSize, (uint)(fps * 2));
                try { MF.SetInput(_writer, _video, inT, enc); }
                catch (System.Runtime.InteropServices.COMException)
                {
                    // The software encoder rejects a peak rate above the H.264 level of small pictures; its defaults work.
                    MF.SetInput(_writer, _video, inT, IntPtr.Zero);
                }

                if (audio) _audio = AddAudio();
                MF.BeginWriting(_writer);
                _allocator = MF.VideoAllocator(gpu.Manager, inT, 16);
            }
            catch { Dispose(); throw; }
            finally
            {
                Com.Release(ref attrs); Com.Release(ref outT); Com.Release(ref inT); Com.Release(ref enc);
            }
        }

        static uint Bitrate(int w, int h, int fps, ClipQuality q)
        {
            double bpp = q == ClipQuality.Small ? 0.045 : q == ClipQuality.High ? 0.16 : 0.085;
            // Higher frame rates need fewer bits per frame.
            double bits = bpp * w * h * 30 * Math.Pow(fps / 30.0, 0.6);
            return (uint)Math.Max(600_000, Math.Min(40_000_000, bits));
        }

        static void VideoFormat(IntPtr t, int w, int h, int fps)
        {
            MF.Set(t, MF.FrameSize, w, h);
            MF.Set(t, MF.FrameRate, fps, 1);
            MF.Set(t, MF.PixelAspect, 1, 1);
            MF.Set(t, MF.Interlace, 2u);
            MF.Set(t, MF.YuvMatrix, 1u);
            MF.Set(t, MF.Primaries, 2u);
            MF.Set(t, MF.Transfer, 5u);
            MF.Set(t, MF.NominalRange, 2u);
        }

        int AddAudio()
        {
            IntPtr o = MF.MediaType(), i = MF.MediaType();
            try
            {
                foreach (var t in new[] { o, i })
                {
                    MF.Set(t, MF.MajorType, MF.Audio);
                    MF.Set(t, MF.AudioChannels, 2u);
                    MF.Set(t, MF.AudioRate, AudioRate);
                    MF.Set(t, MF.AudioBits, 16u);
                }
                MF.Set(o, MF.Subtype, MF.AAC);
                MF.Set(o, MF.AudioBytesPerSecond, 16000u);
                MF.Set(i, MF.Subtype, MF.PCM);
                MF.Set(i, MF.AudioBlockAlign, 4u);
                MF.Set(i, MF.AudioBytesPerSecond, AudioRate * 4);
                int s = MF.AddStream(_writer, o);
                MF.SetInput(_writer, s, i, IntPtr.Zero);
                return s;
            }
            finally { Com.Release(ref o); Com.Release(ref i); }
        }

        /// <summary>Returns false if the encoder is behind and the frame was dropped.</summary>
        public bool WriteFrame(VideoConverter converter, long index)
        {
            var sample = MF.AllocateSample(_allocator);
            if (sample == IntPtr.Zero) return false;
            try
            {
                var tex = MF.SampleTexture(sample, out int slice);
                try { converter.Convert(tex, slice, (uint)index); }
                finally { Com.Release(ref tex); }
                long t = index * 10_000_000 / _fps;
                MF.SetTimes(sample, t, (index + 1) * 10_000_000 / _fps - t);
                MF.WriteSample(_writer, _video, sample);
                return true;
            }
            finally { Com.Release(ref sample); }
        }

        public void WriteAudio(byte[] pcm, int bytes, long firstFrame)
        {
            var s = MF.MemorySample(pcm, bytes, firstFrame * 10_000_000 / AudioRate, bytes / 4 * 10_000_000L / AudioRate);
            try { MF.WriteSample(_writer, _audio, s); }
            finally { Com.Release(ref s); }
        }

        public void Finish() => MF.FinalizeWriter(_writer);

        public void Dispose()
        {
            Com.Release(ref _writer);
            Com.Release(ref _allocator);
        }
    }
}
