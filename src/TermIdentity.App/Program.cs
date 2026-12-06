using System;
using Avalonia;
using TermIdentity.Core;

namespace TermIdentity.App;

static class Program
{
    static System.Threading.Mutex? _single;

    [STAThread]
    public static int Main(string[] args)
    {
        // Single instance (two shells can start the app at the same moment).
        _single = new System.Threading.Mutex(true, @"Local\TermIdentity.SingleInstance", out var first);
        if (!first) return 0;

        Paths.Ensure();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("crash: " + e.ExceptionObject);
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}

