using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Klipsel.Core;
using Klipsel.Native;

namespace Klipsel.Capture
{
    /// <summary>
    /// Records system audio and/or microphone, aligns both on the QPC clock of the video and emits one
    /// gapless 48 kHz stereo stream (loopback delivers nothing while the PC is silent, so gaps are filled).
    /// </summary>
    internal sealed class AudioMixer : IDisposable
    {
        const int Rate = 48000, LatencyFrames = Rate / 5, Chunk = Rate / 50;
        readonly List<Source> _sources = new List<Source>();
        readonly float[] _mix = new float[Chunk * 2];
        readonly byte[] _pcm = new byte[Chunk * 4];
        long _start, _written;

        public List<string> Warnings { get; } = new List<string>();
        public bool HasSources => _sources.Count > 0;

        public AudioMixer(bool system, bool microphone)
        {
            if (system) TryAdd(true, "Systemaudio");
            if (microphone) TryAdd(false, "Mikrofon");
        }

        void TryAdd(bool loopback, string name)
        {
            try { _sources.Add(new Source(loopback)); }
            catch (Exception ex)
            {
                Log.Warn($"{name} not available: {ex.Message}");
                Warnings.Add($"{name} nicht verfügbar");
            }
        }

        /// <param name="startTicks">Stopwatch timestamp of video frame 0.</param>
        public void Begin(long startTicks) => _start = (long)(startTicks * (10_000_000.0 / Stopwatch.Frequency));

        /// <summary>Pulls captured audio and writes everything up to the given clip time.</summary>
        public void Pump(Mp4Writer writer, double seconds, bool flush)
        {
            foreach (var s in _sources) s.Read(_start);
            long target = (long)(seconds * Rate) - (flush ? 0 : LatencyFrames);
            while (_written < target)
            {
                int n = (int)Math.Min(Chunk, target - _written);
                if (n < Chunk && !flush) break;
                Array.Clear(_mix, 0, _mix.Length);
                foreach (var s in _sources) s.MixInto(_mix, _written, n);
                for (int i = 0; i < n * 2; i++)
                {
                    float v = Math.Max(-1f, Math.Min(1f, _mix[i]));
                    short p = (short)(v * 32767f);
                    _pcm[i * 2] = (byte)p;
                    _pcm[i * 2 + 1] = (byte)(p >> 8);
                }
                writer.WriteAudio(_pcm, n * 4, _written);
                _written += n;
            }
        }

        public void Dispose() { foreach (var s in _sources) s.Dispose(); }

        sealed class Source : IDisposable
        {
            const int RingFrames = Rate * 4;
            readonly IAudioClient _client;
            readonly IAudioCaptureClient _capture;
            readonly float[] _ring = new float[RingFrames * 2];
            float[] _buf = new float[4096];
            long _pos = -1;
            bool _failed;

            public Source(bool loopback)
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorClass();
                Com.Check(en.GetDefaultAudioEndpoint(loopback ? 0 : 1, 0, out var dev), "GetDefaultAudioEndpoint");
                var iid = typeof(IAudioClient).GUID;
                Com.Check(dev.Activate(ref iid, 23, IntPtr.Zero, out var o), "IAudioClient");
                _client = (IAudioClient)o;
                var f = new WaveFormat { Tag = 3, Channels = 2, Rate = Rate, Bits = 32, BlockAlign = 8, BytesPerSecond = Rate * 8 };
                uint flags = 0x80000000 | 0x08000000 | (loopback ? 0x00020000u : 0);
                Com.Check(_client.Initialize(0, flags, 5_000_000, 0, ref f, IntPtr.Zero), "IAudioClient.Initialize");
                iid = typeof(IAudioCaptureClient).GUID;
                Com.Check(_client.GetService(ref iid, out o), "IAudioCaptureClient");
                _capture = (IAudioCaptureClient)o;
                Com.Check(_client.Start(), "IAudioClient.Start");
            }

            public void Read(long start)
            {
                while (!_failed)
                {
                    int hr = _capture.GetNextPacketSize(out int frames);
                    if (hr >= 0 && frames == 0) return;
                    int flags = 0; long qpc = 0; var data = IntPtr.Zero;
                    if (hr >= 0) hr = _capture.GetBuffer(out data, out frames, out flags, out _, out qpc);
                    if (hr < 0)
                    {
                        // e.g. headset unplugged: keep recording, the rest of this source is silence.
                        Log.Warn($"Audio source lost (0x{hr:X8})");
                        _failed = true;
                        return;
                    }
                    if ((flags & 2) == 0) // not silent
                    {
                        if (_buf.Length < frames * 2) _buf = new float[frames * 2];
                        Marshal.Copy(data, _buf, 0, frames * 2);
                        long at = (long)((qpc - start) * (Rate / 10_000_000.0));
                        // Packets normally follow each other exactly; only re-align after a real gap.
                        if (_pos < 0 || (flags & 4) != 0 || Math.Abs(at - _pos) > Rate / 30) _pos = at;
                        for (int i = 0; i < frames; i++)
                        {
                            long p = _pos + i;
                            if (p < 0) continue;
                            int r = (int)(p % RingFrames) * 2;
                            _ring[r] = _buf[i * 2];
                            _ring[r + 1] = _buf[i * 2 + 1];
                        }
                        _pos += frames;
                    }
                    _capture.ReleaseBuffer(frames);
                }
            }

            public void MixInto(float[] mix, long first, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    int r = (int)((first + i) % RingFrames) * 2;
                    mix[i * 2] += _ring[r];
                    mix[i * 2 + 1] += _ring[r + 1];
                    _ring[r] = _ring[r + 1] = 0;
                }
            }

            public void Dispose()
            {
                try { _client.Stop(); } catch { }
                Marshal.ReleaseComObject(_capture);
                Marshal.ReleaseComObject(_client);
            }
        }
    }
}
