using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Klipsel.Core;
using Klipsel.Native;

namespace Klipsel.Capture
{
    internal enum ClipQuality { Small, Balanced, High }

    internal sealed class RecordingOptions
    {
        public PxRect Region;
        public double Seconds = 5;
        public int Fps = 30;
        public ClipQuality Quality = ClipQuality.Balanced;
        public int MaxHeight;
        public bool Cursor = true, SystemAudio, Microphone;
        public string OutputPath = "";
    }

    internal sealed class RecordingResult
    {
        public string Path = "";
        public int Width, Height, Frames, Dropped;
        public double Seconds;
        public bool Hardware;
        public List<string> Warnings = new List<string>();
    }

    /// <summary>Records one clip on a dedicated thread. Single use.</summary>
    internal sealed class Recorder
    {
        [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
        [DllImport("winmm.dll")] static extern int timeEndPeriod(int ms);

        static volatile bool _hardwareBroken;
        static Task<GpuDevice>? _warm;
        static readonly object WarmGate = new object();

        readonly RecordingOptions _opt;
        readonly IReadOnlyList<DisplayInfo> _monitors;
        readonly TaskCompletionSource<RecordingResult?> _done = new TaskCompletionSource<RecordingResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        volatile bool _stop, _cancel;
        long _startTicks;

        public Recorder(RecordingOptions options, IReadOnlyList<DisplayInfo> monitors)
        {
            _opt = options;
            _monitors = monitors.Where(m => !m.Bounds.Intersect(options.Region).IsEmpty).ToList();
        }

        /// <summary>Raised on the recording thread when the first frame is taken.</summary>
        public event Action? Started;

        /// <summary>Result is null after <see cref="Cancel"/> or a stop before the first frame.</summary>
        public Task<RecordingResult?> Completion => _done.Task;

        public double Elapsed
        {
            get
            {
                long s = Interlocked.Read(ref _startTicks);
                return s == 0 ? 0 : Math.Min(_opt.Seconds, (Stopwatch.GetTimestamp() - s) / (double)Stopwatch.Frequency);
            }
        }

        /// <summary>Creates the GPU device while the user is still selecting, so the recording starts without delay.</summary>
        public static void Warmup()
        {
            lock (WarmGate) _warm ??= Task.Run(() => new GpuDevice());
        }

        public static void DiscardWarmup()
        {
            Task<GpuDevice>? t;
            lock (WarmGate) { t = _warm; _warm = null; }
            t?.ContinueWith(x => { if (x.Status == TaskStatus.RanToCompletion) x.Result.Dispose(); else _ = x.Exception; });
        }

        static GpuDevice TakeDevice()
        {
            Task<GpuDevice>? t;
            lock (WarmGate) { t = _warm; _warm = null; }
            if (t == null) return new GpuDevice();
            return t.GetAwaiter().GetResult();
        }

        public void Start()
        {
            var thread = new Thread(Run) { IsBackground = true, Name = "Recorder", Priority = ThreadPriority.AboveNormal };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        public void Stop() => _stop = true;
        public void Cancel() { _cancel = true; _stop = true; }

        void Run()
        {
            timeBeginPeriod(1);
            try
            {
                RecordingResult? result;
                try { result = Record(!_hardwareBroken); }
                catch (COMException ex) when (!_hardwareBroken && !_stop && Elapsed < 2)
                {
                    // Driver or encoder trouble shows up in the first samples: retry on the software encoder.
                    Log.Error("Hardware encoder failed, retrying in software", ex);
                    Interlocked.Exchange(ref _startTicks, 0);
                    result = Record(false);
                    _hardwareBroken = true; // only now is it clear that the hardware encoder was the problem
                }
                if (_cancel) result = null;
                if (result == null) TryDelete(_opt.OutputPath);
                _done.TrySetResult(result);
            }
            catch (Exception ex)
            {
                Log.Error("Recording failed", ex);
                TryDelete(_opt.OutputPath);
                _done.TrySetException(ex);
            }
            finally { timeEndPeriod(1); }
        }

        /// <summary>Returns null if the user stopped before the first frame.</summary>
        RecordingResult? Record(bool hardware)
        {
            var r = _opt.Region;
            if (_monitors.Count == 0 || r.IsEmpty) throw new InvalidOperationException("Der Aufnahmebereich liegt auf keinem Bildschirm.");
            var (w, h) = RegionMath.OutputSize(r.Width, r.Height, _opt.MaxHeight);
            Directory.CreateDirectory(Path.GetDirectoryName(_opt.OutputPath)!);

            using var gpu = TakeDevice();
            var sources = new List<MonitorSource>();
            var composite = IntPtr.Zero;
            VideoConverter? converter = null;
            HdrConverter? hdr = null;
            Mp4Writer? writer = null;
            AudioMixer? audio = null;
            try
            {
                foreach (var m in _monitors) sources.Add(new MonitorSource(gpu.WinRt, m, _opt.Cursor));
                foreach (var s in sources) s.Start();

                composite = D3D11.CreateTexture(gpu.Device, r.Width, r.Height, D3D11.FormatBgra, D3D11.BindRenderTarget | D3D11.BindShaderResource);
                D3D11.ClearBlack(gpu.Device, gpu.Context, composite);
                if (sources.Any(s => s.IsHdr)) hdr = new HdrConverter(gpu.Device, gpu.Context, composite);
                converter = new VideoConverter(gpu.Device, gpu.Context, composite, r.Width, r.Height, w, h, _opt.Fps);
                if (_opt.SystemAudio || _opt.Microphone) audio = new AudioMixer(_opt.SystemAudio, _opt.Microphone);
                writer = new Mp4Writer(_opt.OutputPath, gpu, w, h, _opt.Fps, _opt.Quality, hardware, audio?.HasSources == true);

                var wait = Stopwatch.StartNew();
                while (!sources.All(s => s.HasFrame) && wait.ElapsedMilliseconds < 1500 && !_stop) Thread.Sleep(2);
                if (_stop) return null;
                if (!sources.Any(s => s.HasFrame)) throw new InvalidOperationException("Windows liefert kein Bild für diesen Bildschirm.");

                long start = Stopwatch.GetTimestamp();
                Interlocked.Exchange(ref _startTicks, start);
                audio?.Begin(start);
                Started?.Invoke();

                int total = (int)Math.Round(_opt.Seconds * _opt.Fps), frames = 0, dropped = 0, next = 0;
                while (next < total && !_stop)
                {
                    foreach (var s in sources) s.CopyTo(gpu.Context, composite, r, hdr);
                    if (writer.WriteFrame(converter, next)) frames++; else dropped++;
                    if (audio?.HasSources == true) audio.Pump(writer, Seconds(start), false);

                    next++;
                    int due = (int)(Seconds(start) * _opt.Fps);
                    if (due > next) { dropped += Math.Min(due, total) - next; next = due; }
                    while (!_stop)
                    {
                        double ms = ((double)next / _opt.Fps - Seconds(start)) * 1000;
                        if (ms <= 0.5) break;
                        Thread.Sleep(ms > 20 ? 10 : 1);
                    }
                }
                double length = Math.Min(next, total) / (double)_opt.Fps;
                if (_cancel) return null;
                if (frames == 0) throw new InvalidOperationException("Es wurde kein Bild aufgenommen.");
                if (audio?.HasSources == true)
                {
                    Thread.Sleep(60); // let the last audio packets arrive
                    audio.Pump(writer, length, true);
                }
                foreach (var s in sources) s.Dispose();
                sources.Clear();
                writer.Finish();
                Log.Info($"Recorded {r} -> {w}x{h}, {frames} frames, {dropped} dropped, {length:0.00}s, hdr={hdr != null}, hardware={hardware}, {new FileInfo(_opt.OutputPath).Length / 1024} KB");
                return new RecordingResult
                {
                    Path = _opt.OutputPath, Width = w, Height = h, Frames = frames, Dropped = dropped, Seconds = length, Hardware = hardware,
                    Warnings = audio?.Warnings ?? new List<string>()
                };
            }
            finally
            {
                foreach (var s in sources) s.Dispose();
                audio?.Dispose();
                writer?.Dispose();
                converter?.Dispose();
                hdr?.Dispose();
                Com.Release(ref composite);
            }
        }

        static double Seconds(long start) => (Stopwatch.GetTimestamp() - start) / (double)Stopwatch.Frequency;

        static void TryDelete(string path)
        {
            try { File.Delete(path); } catch (Exception ex) { Log.Warn("Could not delete partial clip: " + ex.Message); }
        }
    }
}
