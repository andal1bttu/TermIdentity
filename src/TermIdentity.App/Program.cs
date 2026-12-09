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
        _single = new System.Threading.Mutex(true, @"Local\TermIdentity.SingleInstance" + Paths.Instance, out var first);
        if (!first) return 0;

        Paths.Ensure();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("crash: " + e.ExceptionObject);
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()
            // CPU drawing: stickers and a settings window need no GPU. Saves ~45 MB (no Direct3D/ANGLE) and draws stickers fine.
            .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software], CompositionMode = [Win32CompositionMode.RedirectionSurface] });
}

