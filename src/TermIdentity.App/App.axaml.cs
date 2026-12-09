using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using TermIdentity.App.Platform;
using TermIdentity.Core;

namespace TermIdentity.App;

public partial class App : Application
{
    public static WindowIcon DefaultIcon { get; private set; } = null!;
    public static IPlatform Platform { get; private set; } = null!;
    public static IdentityManager Manager { get; private set; } = null!;

    IpcServer? _ipc;
    readonly TrayIcons _trays = new();
    MainWindow? _main;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        DefaultIcon = new WindowIcon(AssetLoader.Open(new Uri("avares://TermIdentity/appicon.png")));
        Starter.InstallIfFirstRun();

        Platform = IPlatform.Create();
        Manager = new IdentityManager(Platform)
        {
            TrayFactory = MakeShellTray,
            TrayRemove = t => _trays.Remove(t),
        };

        _trays.Add(MakeMainTray());
        TrayIcon.SetIcons(this, _trays);

        Manager.Start();
        _ipc = new IpcServer(Manager);
        _ipc.Start();
        Log.Write("TermIdentity started");
        RenderPace.Init();

        if (Environment.GetCommandLineArgs().Contains("--show")) ShowMain();
        base.OnFrameworkInitializationCompleted();
    }

    TrayIcon MakeMainTray()
    {
        var menu = new NativeMenu();
        menu.Add(Item("Open TermIdentity", ShowMain));
        menu.Add(Item("Tag a window…", () => { ShowMain(); _main!.StartPick(); }));
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(Item("Quit", Quit));
        var t = new TrayIcon { Icon = DefaultIcon, ToolTipText = "TermIdentity", Menu = menu, IsVisible = true };
        t.Clicked += (_, _) => ShowMain();
        return t;
    }

    TrayIcon MakeShellTray(ShellIdentity i)
    {
        var menu = new NativeMenu();
        menu.Add(Item("Go to this terminal", () => Manager.Focus(i)));
        menu.Add(Item("Edit…", () => { ShowMain(); _main!.SelectShell(i.Id); }));
        menu.Add(Item("Remove identity", () => Manager.Remove(i.Id)));
        var t = new TrayIcon { Icon = DefaultIcon, Menu = menu, IsVisible = true };
        t.Clicked += (_, _) => Manager.Focus(i);
        _trays.Add(t);
        return t;
    }

    static NativeMenuItem Item(string text, Action a)
    {
        var m = new NativeMenuItem(text);
        m.Click += (_, _) => a();
        return m;
    }

    public void ShowMain()
    {
        if (_main == null)
        {
            RenderPace.Fast(true);
            _main = new MainWindow();
            _main.Closed += (_, _) => { _main = null; RenderPace.Fast(false); ReleaseMemory(); };
        }
        _main.Show();
        _main.Activate();
    }

    /// <summary>The main window is the heavy part. After it closes, drop thumbnails and hand the memory back.</summary>
    static void ReleaseMemory()
    {
        Images.ClearThumbs();
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    public void Quit()
    {
        _ipc?.Stop();
        Manager.Stop();
        foreach (var t in _trays) t.IsVisible = false;
        (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }
}

/// <summary>Copies the bundled starter pack + sample presets into the library on first run.</summary>
public static class Starter
{
    static string Marker => Path.Combine(Paths.Library, ".starter-installed");
    static string Source => Path.Combine(AppContext.BaseDirectory, "starter");

    public static void InstallIfFirstRun()
    {
        if (File.Exists(Marker)) return;
        Restore();
        if (Store.LoadPresets().Count == 0)
        {
            Store.SavePresets(
            [
                new Preset { Name = "API", Emoji = "🚀", Icon = "icons/rocket.svg", Sticker = "stickers/cat-happy.svg" },
                new Preset { Name = "Database", Emoji = "🗄️", Icon = "icons/database.svg", Sticker = "stickers/robot-calm.svg" },
                new Preset { Name = "Build", Emoji = "🔨", Icon = "icons/hammer.svg", Sticker = "stickers/blob-focused.svg" },
                new Preset { Name = "Git", Emoji = "🌿", Icon = "icons/branch.svg", Sticker = "stickers/frog-happy.svg", Corner = Corner.BottomLeft },
                new Preset { Name = "Prod", Emoji = "🔥", Icon = "icons/flame.svg", Sticker = "stickers/ghost-alert.svg", Corner = Corner.TopRight },
            ]);
        }
        File.WriteAllText(Marker, DateTime.Now.ToString("O"));
    }

    /// <summary>Copies starter files that are missing. Never overwrites user files.</summary>
    public static int Restore()
    {
        if (!Directory.Exists(Source)) return 0;
        int n = 0;
        foreach (var f in Directory.EnumerateFiles(Source, "*", SearchOption.AllDirectories))
        {
            var dest = Path.Combine(Paths.Library, Path.GetRelativePath(Source, f));
            if (File.Exists(dest)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(f, dest);
            n++;
        }
        return n;
    }
}
