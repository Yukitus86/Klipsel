using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Klipsel.Capture;
using Klipsel.Core;
using Klipsel.Native;

static class Program
{
    static int _failed;
    static readonly string? Filter = Environment.GetEnvironmentVariable("ONLY");
    static void Check(bool ok, string name) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); if (!ok) _failed++; }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "frame")
        {
            var img = FrameSheet.ReadFrames(args[1], 3)[1].Image;
            var px = new byte[4 * 12];
            img.CopyPixels(new System.Windows.Int32Rect(0, img.PixelHeight / 2, 12, 1), px, 48, 0);
            Console.WriteLine("left edge BGR: " + string.Join(" ", Enumerable.Range(0, 12).Select(i => $"{px[i * 4 + 2]:X2}{px[i * 4 + 1]:X2}{px[i * 4]:X2}")));
            var pe = new PngBitmapEncoder(); pe.Frames.Add(BitmapFrame.Create(img));
            using var o = File.Create(args[2]); pe.Save(o);
            return 0;
        }
        if (args.Length == 2 && args[0] == "sync") return Sync(args[1]);
        if (args.Length == 2 && args[0] == "stop") return EarlyStop(args[1]);
        if (args.Length == 2 && args[0] == "colors") return Colors(args[1]);
        Geometry();
        Storage();
        foreach (var m in Displays.All()) Console.WriteLine($"      {m.Label}: white scale {m.WhiteScale}");
        if (args.Length > 1) { Probe(args[0]); return 0; }
        if (args.Length > 0) Recordings(args[0]);
        Console.WriteLine(_failed == 0 ? "ALL PASSED" : _failed + " FAILED");
        return _failed;
    }

    /// <summary>Stopping during start-up must neither fail nor disable the hardware encoder.</summary>
    static int EarlyStop(string dir)
    {
        var mons = Displays.All();
        foreach (int delay in new[] { 0, 20, 80, 200, 400 })
        {
            var path = Path.Combine(dir, "stop.mp4");
            var rec = new Recorder(new RecordingOptions { Region = new PxRect(100, 100, 640, 480), Seconds = 3, OutputPath = path }, mons);
            rec.Start();
            System.Threading.Thread.Sleep(delay);
            rec.Stop();
            try { var r = rec.Completion.GetAwaiter().GetResult(); Check(r == null ? !File.Exists(path) : r.Frames > 0 && r.Hardware, $"stop after {delay} ms: " + (r == null ? "nothing recorded" : r.Frames + " frames")); }
            catch (Exception ex) { Check(false, $"stop after {delay} ms: " + ex.Message); }
        }
        var last = new Recorder(new RecordingOptions { Region = new PxRect(100, 100, 640, 480), Seconds = 1, OutputPath = Path.Combine(dir, "after.mp4") }, mons);
        last.Start();
        Check(last.Completion.GetAwaiter().GetResult()!.Hardware, "hardware encoder is still used afterwards");
        var cancelled = new Recorder(new RecordingOptions { Region = new PxRect(100, 100, 640, 480), Seconds = 3, OutputPath = Path.Combine(dir, "cancel.mp4") }, mons);
        cancelled.Start();
        System.Threading.Thread.Sleep(900);
        cancelled.Cancel();
        Check(cancelled.Completion.GetAwaiter().GetResult() == null && !File.Exists(Path.Combine(dir, "cancel.mp4")), "cancel leaves no file behind");
        return _failed;
    }

    /// <summary>Records a flash together with a very quiet tone and compares when both appear in the clip.</summary>
    static int Sync(string dir)
    {
        const int rate = 48000;
        var wav = new MemoryStream();
        var bw = new BinaryWriter(wav);
        int n = rate / 2;
        bw.Write(new[] { (byte)82, (byte)73, (byte)70, (byte)70 }); bw.Write(36 + n * 2); bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); bw.Write(16); bw.Write((short)1); bw.Write((short)1); bw.Write(rate); bw.Write(rate * 2); bw.Write((short)2); bw.Write((short)16);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("data")); bw.Write(n * 2);
        for (int i = 0; i < n; i++) bw.Write((short)(100 * Math.Sin(2 * Math.PI * 1000 * i / rate)));
        wav.Position = 0;
        var player = new System.Media.SoundPlayer(wav); player.Load();
        var w = new System.Windows.Window { WindowStyle = System.Windows.WindowStyle.None, ResizeMode = System.Windows.ResizeMode.NoResize, ShowActivated = false, ShowInTaskbar = false, Topmost = true, Width = 200, Height = 140, Left = 40, Top = 40, Background = System.Windows.Media.Brushes.Black };
        w.Show();
        var path = Path.Combine(dir, "sync.mp4");
        var h = new System.Windows.Interop.WindowInteropHelper(w).Handle;
        System.Threading.Tasks.Task<RecordingResult?>? t = null;
        async void Script()
        {
            await System.Threading.Tasks.Task.Delay(400);
            var rec = new Recorder(new RecordingOptions { Region = WindowList.GetBounds(h), Seconds = 3, Cursor = false, SystemAudio = true, OutputPath = path }, Displays.All());
            t = rec.Completion; var started = new System.Threading.Tasks.TaskCompletionSource<bool>(); rec.Started += () => started.TrySetResult(true); rec.Start();
            await started.Task; await System.Threading.Tasks.Task.Delay(1000);
            w.Background = System.Windows.Media.Brushes.White; player.Play();
            await t; w.Dispatcher.InvokeShutdown();
        }
        System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(w.Dispatcher));
        Script();
        System.Windows.Threading.Dispatcher.Run();
        var res = t!.GetAwaiter().GetResult()!;
        Check(res.Warnings.Count == 0, "system audio is available");
        double flash = FrameSheet.ReadFrames(path, 90).First(f => { var p = new byte[4]; f.Image.CopyPixels(new System.Windows.Int32Rect(f.Image.PixelWidth / 2, f.Image.PixelHeight / 2, 1, 1), p, 4, 0); return p[1] > 128; }).Seconds;

        var pcm = new List<short>(); long first = -1;
        unsafe
        {
        MF.Startup();
        var r = MF.CreateReader(path, IntPtr.Zero); var type = MF.MediaType();
        MF.Set(type, MF.MajorType, MF.Audio); MF.Set(type, MF.Subtype, MF.PCM);
        const uint audio = 0xFFFFFFFD;
        Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, int>)Com.Fn(r, 7))(r, audio, IntPtr.Zero, type), "audio type");
        
        while (true)
        {
            IntPtr s; uint idx, fl; long at;
            Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, uint*, uint*, long*, IntPtr*, int>)Com.Fn(r, 9))(r, audio, 0, &idx, &fl, &at, &s), "read");
            if (s != IntPtr.Zero)
            {
                if (first < 0) first = at;
                int len; Com.Check(((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Com.Fn(s, 45))(s, &len), "length");
                var b = MF.SampleRows(s, len, 1); for (int i = 0; i + 3 < b.Length; i += 4) pcm.Add(BitConverter.ToInt16(b, i));
                Marshal.Release(s);
            }
            if ((fl & 2) != 0) break;
        }
        Marshal.Release(type); Marshal.Release(r); MF.Shutdown();
        }
        // 1 kHz level per 10 ms (Goertzel), so other sounds on the PC hardly matter.
        var level = Enumerable.Range(0, pcm.Count / 480).Select(k => { double re = 0, im = 0; for (int i = 0; i < 480; i++) { double a = 2 * Math.PI * 1000 * i / rate; re += pcm[k * 480 + i] * Math.Cos(a); im += pcm[k * 480 + i] * Math.Sin(a); } return Math.Sqrt(re * re + im * im) / 240; }).ToArray();
        int hit = Array.FindIndex(level, v => v > 30);
        double tone = hit < 0 ? -1 : first / 1e7 + hit / 100.0, ms = (tone - flash) * 1000;
        Console.WriteLine($"      audio {pcm.Count / (double)rate:0.00} s, tone level {level.Max():0} of 100, before {level.Take(90).Max():0}");
        Check(Math.Abs(pcm.Count / (double)rate - 3) < 0.1, "sound is as long as the picture");
        Check(hit > 0, "tone is in the clip");
        Check(Math.Abs(ms) < 150, $"flash at {flash:0.00} s, tone at {tone:0.00} s, offset {ms:0} ms");
        return _failed;
    }

    /// <summary>Shows known colours on screen, records them and compares the video with the original.</summary>
    static int Colors(string dir)
    {
        var cols = new[] { "FFFFFF", "C0C0C0", "808080", "404040", "101010", "FF0000", "00FF00", "0000FF", "FFC864", "3C78C8", "E0AC90", "FF5C4D" };
        var panel = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Rows = 3 };
        foreach (var c in cols) panel.Children.Add(new System.Windows.Controls.Border { Background = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#" + c)! });
        var w = new System.Windows.Window { WindowStyle = System.Windows.WindowStyle.None, ResizeMode = System.Windows.ResizeMode.NoResize, ShowActivated = false, ShowInTaskbar = false, Topmost = true, Width = 480, Height = 360, Left = 40, Top = 40, Content = panel };
        w.Show();
        var mons = Displays.All();
        var path = Path.Combine(dir, "colors.mp4");
        Directory.CreateDirectory(dir);
        var h = new System.Windows.Interop.WindowInteropHelper(w).Handle;
        System.Threading.Tasks.Task<RecordingResult?>? t = null;
        var start = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        start.Tick += (s, e) =>
        {
            start.Stop();
            var rec = new Recorder(new RecordingOptions { Region = WindowList.GetBounds(h), Seconds = 1, Cursor = false, OutputPath = path, Quality = ClipQuality.High }, mons);
            t = rec.Completion;
            t.ContinueWith(_ => w.Dispatcher.InvokeShutdown());
            rec.Start();
        };
        start.Start();
        System.Windows.Threading.Dispatcher.Run();
        t!.GetAwaiter().GetResult();
        var img = FrameSheet.ReadFrames(path, 2).Last().Image;
        for (int i = 0; i < cols.Length; i++)
        {
            var px = new byte[4];
            img.CopyPixels(new System.Windows.Int32Rect(img.PixelWidth * (2 * (i % 4) + 1) / 8, img.PixelHeight * (2 * (i / 4) + 1) / 6, 1, 1), px, 4, 0);
            int want = Convert.ToInt32(cols[i], 16), diff = new[] { Math.Abs((want >> 16) - px[2]), Math.Abs((want >> 8 & 255) - px[1]), Math.Abs((want & 255) - px[0]) }.Max();
            Check(diff <= 6, $"colour {cols[i]} -> {px[2]:X2}{px[1]:X2}{px[0]:X2}, off by {diff}");
        }
        return _failed;
    }

    static void Storage()
    {
        var root = Path.Combine(Path.GetTempPath(), "KlipselTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var ini = Path.Combine(root, "settings.ini");
            var s = Settings.Load(ini, out bool first);
            Check(first && s.Duration == 5 && s.Fps == 30 && s.Cursor && !s.SystemAudio, "defaults on first run");
            Hotkey.TryParse("Ctrl+Shift+F9", out s.Hotkey);
            s.Duration = 10; s.Quality = ClipQuality.High; s.SaveFolder = Path.Combine(root, "saved"); s.AutoDelete = true; s.KeepDays = 7;
            s.Save(ini); s.Save(ini);
            var r = Settings.Load(ini, out first);
            Check(!first && r.Duration == 10 && r.Quality == ClipQuality.High && r.AutoDelete && r.KeepDays == 7 && r.SaveFolder == s.SaveFolder && r.Hotkey.Equals(s.Hotkey), "settings survive a restart");
            File.WriteAllText(ini, "duration=999\nfps=abc\nhotkey=R\nquality=77\nrubbish");
            var b = Settings.Load(ini, out _);
            Check(b.Duration == 5 && b.Fps == 30 && b.Hotkey.Equals(Hotkey.Default) && b.Quality == ClipQuality.Balanced, "broken settings fall back to defaults");
            Check(!Hotkey.TryParse("Shift+A", out _) && Hotkey.TryParse("F9", out _), "plain letters are refused as hotkey");

            string D(string n) => Path.Combine(root, n);
            Directory.CreateDirectory(D("oldVid")); Directory.CreateDirectory(D(@"oldLoc\clips"));
            File.WriteAllText(D(@"oldVid\QuickCapture_2026-01-01_00-00-00.mp4"), "x"); File.WriteAllText(D(@"oldLoc\clips\QuickCapture_2026-01-02_00-00-00.mp4"), "x");
            new Settings { Duration = 15, SaveFolder = D("oldVid") }.Save(D(@"oldRoam\settings.ini"));
            Migration.Run(D("oldRoam"), D("roam"), D("oldLoc"), D("loc"), D("oldVid"), D("vid"));
            var mig = Settings.Load(D(@"roam\settings.ini"), out bool fresh);
            Check(!fresh && mig.Duration == 15 && mig.SaveFolder == D("vid") && new ClipLibrary(mig, D(@"loc\clips")).Recent(9).Count == 2, "data of the old app name is taken over");

            var cache = Path.Combine(root, "cache");
            Directory.CreateDirectory(cache);
            var lib = new ClipLibrary(s, cache);
            var clip = lib.NewClipPath();
            File.WriteAllText(clip, "x");
            string one = lib.Save(clip), two = lib.Save(clip);
            Check(File.Exists(one) && File.Exists(two) && one != two && lib.IsUnsaved(clip) && !lib.IsUnsaved(one), "saving never overwrites");
            string own = Path.Combine(s.SaveFolder, "Klipsel_2020-01-01_00-00-00.mp4"), foreign = Path.Combine(s.SaveFolder, "Klipsel_urlaub.mp4"), other = Path.Combine(s.SaveFolder, "film.mp4");
            foreach (var f in new[] { own, foreign, other }) { File.WriteAllText(f, "x"); File.SetLastWriteTimeUtc(f, new DateTime(2020, 1, 1)); }
            s.AutoDelete = false; lib.CleanUp(DateTime.UtcNow);
            Check(File.Exists(own), "nothing is deleted while auto-delete is off");
            s.AutoDelete = true; lib.CleanUp(DateTime.UtcNow);
            Check(!File.Exists(own) && File.Exists(foreign) && File.Exists(other) && File.Exists(one) && File.Exists(clip), "auto-delete only removes old clips of its own");
        }
        finally { Directory.Delete(root, true); }
    }

    static void Geometry()
    {
        // 4K at 150 % left of a 1440p primary, plus a portrait display on the right.
        var mons = new List<PxRect> { new PxRect(-3840, -200, 3840, 2160), new PxRect(0, 0, 2560, 1440), new PxRect(2560, -300, 1080, 1920) };
        Check(RegionMath.Normalize(new PxRect(100, 100, 801, 601), mons).Equals(new PxRect(100, 100, 800, 600)), "odd size becomes even");
        var tiny = RegionMath.Normalize(new PxRect(500, 500, 10, 10), mons);
        Check(tiny.Width == 160 && tiny.Height == 96 && tiny.Contains(new PxRect(500, 500, 10, 10)), "tiny region grows around its centre: " + tiny);
        Check(RegionMath.Normalize(new PxRect(-3840, -200, 5, 5), mons).X == -3840, "tiny region stays on desktop at negative origin");
        Check(RegionMath.Normalize(new PxRect(-100, 100, 400, 300), mons).Equals(new PxRect(-100, 100, 400, 300)), "region across two monitors is kept");
        Check(RegionMath.Normalize(new PxRect(9000, 9000, 50, 50), mons).IsEmpty, "off-screen region is rejected");
        Check(RegionMath.Normalize(new PxRect(3500, 100, 900, 900), mons).Right == 3640, "clamped at right desktop edge");
        Check(RegionMath.OutputSize(2560, 1440, 1080) == (1920, 1080), "1440p limited to 1080p");
        Check(RegionMath.OutputSize(1280, 720, 1080) == (1280, 720), "small clip is not enlarged");
        var big = RegionMath.OutputSize(7480, 2160, 0);
        Check(big.Width <= 4096 && big.Height % 2 == 0 && Math.Abs(big.Width / (double)big.Height - 7480 / 2160.0) < 0.01, "multi-monitor region fits encoder: " + big);
        Check(AppPaths.Anonymize(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\Videos") == @"%USERPROFILE%\Videos", "paths are anonymized");
    }

    static void Probe(string dir)
    {
        Directory.CreateDirectory(dir);
        using var gpu = new GpuDevice();
        foreach (var (w, h) in new[] { (160, 96), (160, 128), (176, 144), (192, 108), (240, 96), (320, 96), (96, 320), (160, 240), (320, 180), (320, 240) })
            foreach (var hw in new[] { false, true })
                try { using var x = new Mp4Writer(Path.Combine(dir, "probe.mp4"), gpu, w, h, 30, ClipQuality.Balanced, hw, false); Console.WriteLine($"{w}x{h} hw={hw} ok"); }
                catch (Exception e) { Console.WriteLine($"{w}x{h} hw={hw} {e.Message}"); }
    }

    static void Recordings(string dir)
    {
        Directory.CreateDirectory(dir);
        var mons = Displays.All();
        foreach (var m in mons) Console.WriteLine($"display {m.Label}: {m.Bounds} scale {m.Scale} white {m.WhiteScale}");
        var full = mons[0].Bounds;
        void Rec(string name, PxRect r, Action<RecordingOptions>? cfg = null)
        {
            if (Filter != null && !Filter.Split(',').Contains(name)) return;
            var o = new RecordingOptions { Region = RegionMath.Normalize(r, mons.Select(m => m.Bounds).ToList()), Seconds = 3, OutputPath = Path.Combine(dir, name + ".mp4") };
            cfg?.Invoke(o);
            var cpu = Process.GetCurrentProcess().TotalProcessorTime;
            var sw = Stopwatch.StartNew(); double lead = 0;
            var rec = new Recorder(o, mons);
            rec.Started += () => lead = sw.Elapsed.TotalMilliseconds;
            rec.Start();
            try
            {
                var res = rec.Completion.GetAwaiter().GetResult()!;
                double load = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds / sw.Elapsed.TotalMilliseconds * 100 / Environment.ProcessorCount;
                var frames = FrameSheet.ReadFrames(res.Path, 3);
                var f = frames.Last().Image;
                Console.WriteLine($"      {name}: {res.Width}x{res.Height} frames={res.Frames} drop={res.Dropped} hw={res.Hardware} {new FileInfo(res.Path).Length / 1024} KB lead={lead:0}ms total={sw.ElapsedMilliseconds}ms cpu={load:0.0}% {string.Join(",", res.Warnings)}");
                Check(res.Hardware == !name.StartsWith("sw") && f.PixelWidth == res.Width && res.Dropped <= 2 && res.Frames >= o.Seconds * o.Fps - 2, name);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(f));
                using (var fs = File.Create(Path.Combine(dir, name + ".png"))) enc.Save(fs);
            }
            catch (Exception ex) { Check(false, name + ": " + ex); }
        }
        Rec("region", new PxRect(300, 200, 1000, 700));
        Rec("tiny", new PxRect(300, 200, 20, 20));
        Rec("odd", new PxRect(301, 201, 813, 457));
        Rec("full", full);
        Rec("full60", full, o => o.Fps = 60);
        Rec("full720", full, o => o.MaxHeight = 720);
        Rec("audio", new PxRect(300, 200, 640, 480), o => { o.SystemAudio = o.Microphone = true; });
        typeof(Recorder).GetField("_hardwareBroken", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.SetValue(null, true);
        Rec("sw_region", new PxRect(300, 200, 1000, 700));
        Rec("sw_tiny", new PxRect(300, 200, 20, 20));
        Rec("sw_full", full);
        if (Filter != null) return;
        var sheet = FrameSheet.Create(Path.Combine(dir, "full.mp4"));
        var e2 = new PngBitmapEncoder(); e2.Frames.Add(BitmapFrame.Create(sheet));
        using (var fs = File.Create(Path.Combine(dir, "sheet.png"))) e2.Save(fs);
        Console.WriteLine($"      sheet {sheet.PixelWidth}x{sheet.PixelHeight}");
    }
}
