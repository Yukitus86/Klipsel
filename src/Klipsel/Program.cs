using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Klipsel.Core;

namespace Klipsel
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            const string id = @"Local\Klipsel.SingleInstance";
            using var mutex = new Mutex(true, id, out bool first);
            using var show = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".Show");
            if (!first) { Native.Win32.AllowSetForegroundWindow(-1); show.Set(); return 0; } // second start: the running instance opens its settings

            Migration.Run();
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Error("Unhandled exception", e.ExceptionObject as Exception);
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) => { Log.Error("Unhandled UI exception", e.Exception); e.Handled = true; };
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Klipsel;component/UI/Theme.xaml") });

            AppController? controller = null;
            app.Startup += (s, e) =>
            {
                try { controller = new AppController(args.Contains("--background")); }
                catch (Exception ex)
                {
                    Log.Error("Start failed", ex);
                    MessageBox.Show("Klipsel konnte nicht starten. " + AppPaths.Anonymize(ex.Message), "Klipsel", MessageBoxButton.OK, MessageBoxImage.Error);
                    app.Shutdown(1);
                }
            };
            var wait = ThreadPool.RegisterWaitForSingleObject(show, (o, t) => app.Dispatcher.BeginInvoke(new Action(() => controller?.ShowSettings())), null, -1, false);
            int code = app.Run();
            wait.Unregister(null);
            controller?.Dispose();
            return code;
        }
    }
}
