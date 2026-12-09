using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using TermIdentity.App.Platform;
using TermIdentity.Core;

namespace TermIdentity.App;

/// <summary>One tagged shell (or one window picked from the app).</summary>
public sealed class ShellIdentity
{
    public required string Id { get; init; }        // "pid:1234" or "win:5678"
    public int Pid { get; init; }                   // 0 = picked window, no shell
    public long ConsoleHwnd { get; init; }
    public long Hwnd { get; set; }
    public bool Tabbed { get; set; }
    public string? TabId { get; set; }              // UIA id of its tab when the title is not ours (Claude Code)
    public string Host { get; set; } = "";
    public required Preset Preset { get; set; }
    public DateTime SetAt { get; set; } = DateTime.UtcNow;
    public bool Active { get; set; }
    public TrayIcon? Tray { get; set; }
    public StickerWindow? Sticker { get; set; }
    public string? StickerKey { get; set; }
    public Process? Process { get; set; }           // held open: exit check is one wait call, no pid lookup

    public string Describe() =>
        $"{Preset.TitleTag,-24} {(Pid > 0 ? $"pid {Pid}" : "window"),-10} {(TabId != null ? Host + " (Claude Code)" : Host),-30} {(Active ? "active" : "background")}";
}

public sealed class IdentityManager
{
    readonly IPlatform _p;
    readonly Dictionary<string, ShellIdentity> _all = new();
    readonly Dictionary<long, string?> _iconOn = new();   // hwnd → .ico currently applied
    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    int _ticks;
    Settings _settings = Store.LoadSettings();

    public event Action? Changed;
    public IReadOnlyCollection<ShellIdentity> All => _all.Values;
    public Func<ShellIdentity, TrayIcon>? TrayFactory { get; set; }
    public Action<TrayIcon>? TrayRemove { get; set; }

    public IdentityManager(IPlatform platform)
    {
        _p = platform;
        _p.WindowChanged += OnWindowChanged;
        _p.TabChanged += hwnd => Dispatcher.UIThread.Post(() => RefreshWindow(hwnd));
        _tick.Tick += (_, _) => Tick();
    }

    public void Start() { _p.Start(); _tick.Start(); }

    public void Stop()
    {
        _tick.Stop();
        foreach (var i in _all.Values.ToList()) Remove(i.Id, refresh: false);
        _p.Stop();
    }

    public void ReloadSettings()
    {
        _settings = Store.LoadSettings();
        _ico.Clear();
        foreach (var hwnd in _all.Values.Select(i => i.Hwnd).Distinct().ToList()) RefreshWindow(hwnd);
    }

    // ---------- requests from termid ----------

    /// <summary>Called on the pipe thread. Window lookup and UI Automation run here; the rest on the UI thread.</summary>
    public async Task<Response> HandleAsync(Request req)
    {
        if (req.Cmd != "set" || req.Preset == null) return await Dispatcher.UIThread.InvokeAsync(() => Handle(req));
        var hwnd = _p.ResolveWindow(req, out var tabbed, out var host);
        string? tabId = null;
        if (req.FollowSelectedTab && tabbed && hwnd != 0)
        {
            var q = _p.QuerySelectedTabAsync(hwnd);
            if (await Task.WhenAny(q, Task.Delay(2000)) == q) tabId = q.Result;
        }
        return await Dispatcher.UIThread.InvokeAsync(() => Set(req, hwnd, tabbed, host, tabId));
    }

    Response Set(Request req, long hwnd, bool tabbed, string host, string? tabId)
    {
        var id = Upsert($"pid:{req.Pid}", req.Pid, req.ConsoleHwnd, hwnd, tabbed, host, req.Preset!, tabId);
        return new Response
        {
            Message = hwnd == 0
                ? $"Tagged '{id.Preset.TitleTag}' (no window found: tray + tab title only)."
                : $"Tagged '{id.Preset.TitleTag}' on {host}{(req.FollowSelectedTab ? ", Claude Code session" : "")}{(tabbed ? ", follows this tab" : "")}.",
        };
    }

    Response Handle(Request req)
    {
        switch (req.Cmd)
        {
            case "ping": return new Response { Message = "pong" };
            case "list": return new Response { Items = _all.Values.Select(i => i.Describe()).ToList() };
            case "get":
                return _all.TryGetValue($"pid:{req.Pid}", out var g) ? new Response { Message = g.Preset.TitleTag } : Response.Fail("No identity on this shell.");
            case "clear":
                return Remove($"pid:{req.Pid}") ? new Response { Message = "Identity cleared." } : Response.Fail("No identity on this shell.");
            case "set": return Response.Fail("No preset given.");
            case "show":
                Dispatcher.UIThread.Post(() => (Application.Current as App)?.ShowMain());
                return new Response();
            case "quit":
                Dispatcher.UIThread.Post(() => (Application.Current as App)?.Quit());
                return new Response { Message = "bye" };
            default: return Response.Fail($"Unknown command '{req.Cmd}'.");
        }
    }

    /// <summary>Tray-picker path: tag a whole window (all its tabs).</summary>
    public void AssignWindow(long hwnd, Preset preset)
    {
        var host = "";
        _p.ResolveWindow(new Request { ForegroundHwnd = hwnd }, out _, out host);
        Upsert($"win:{hwnd}", 0, 0, hwnd, false, host, preset);
    }

    public void UpdatePreset(string id, Preset preset)
    {
        if (!_all.TryGetValue(id, out var i)) return;
        i.Preset = preset.Clone();
        _ico.Clear();
        ApplyLook(i);
        RefreshWindow(i.Hwnd);
        Changed?.Invoke();
    }

    public void Focus(ShellIdentity i) => _p.Focus(i.Hwnd, i.Tabbed && i.TabId == null ? i.Preset.TitleTag : null, i.TabId);

    ShellIdentity Upsert(string key, int pid, long console, long hwnd, bool tabbed, string host, Preset preset, string? tabId = null)
    {
        if (!_all.TryGetValue(key, out var i))
        {
            i = new ShellIdentity { Id = key, Pid = pid, ConsoleHwnd = console, Preset = preset.Clone() };
            _all[key] = i;
        }
        var oldHwnd = i.Hwnd;
        i.Hwnd = hwnd; i.Tabbed = tabbed; i.Host = host; i.TabId = tabId; i.Preset = preset.Clone(); i.SetAt = DateTime.UtcNow;
        _ico.Clear();   // the theme may have a new image
        if (pid > 0 && i.Process == null) try { i.Process = Process.GetProcessById(pid); } catch { }
        Watch();
        ApplyLook(i);
        if (oldHwnd != 0 && oldHwnd != hwnd) RefreshWindow(oldHwnd);
        RefreshWindow(hwnd);
        Changed?.Invoke();
        Log.Write($"set {key} '{i.Preset.TitleTag}' hwnd={hwnd} host={host} tabbed={tabbed}");
        return i;
    }

    public bool Remove(string id, bool refresh = true)
    {
        if (!_all.Remove(id, out var i)) return false;
        if (i.Tray != null) { i.Tray.IsVisible = false; TrayRemove?.Invoke(i.Tray); i.Tray.Dispose(); }
        i.Sticker?.Close();
        i.Process?.Dispose();
        if (refresh) RefreshWindow(i.Hwnd);
        if (!_all.Values.Any(x => x.Hwnd == i.Hwnd)) { _p.RestoreWindowIcon(i.Hwnd); _iconOn.Remove(i.Hwnd); }
        if (refresh) Watch();
        Changed?.Invoke();
        Log.Write($"removed {id}");
        return true;
    }

    // ---------- look: tray + sticker ----------

    void ApplyLook(ShellIdentity i)
    {
        // tray icon (one per shell)
        if (_settings.PerShellTrayIcons)
        {
            i.Tray ??= TrayFactory?.Invoke(i);
            if (i.Tray != null)
            {
                var src = i.Preset.Icon ?? i.Preset.Sticker;
                i.Tray.Icon = src != null && File.Exists(Paths.Resolve(src))
                    ? new WindowIcon(Images.IconBitmap(Paths.Resolve(src), 64))
                    : App.DefaultIcon;
                i.Tray.ToolTipText = $"{i.Preset.TitleTag} · {(i.Host == "" ? "terminal" : i.Host)}{(i.Pid > 0 ? $" (pid {i.Pid})" : "")}";
            }
        }

        // sticker window
        var key = i.Preset.Sticker == null ? null : $"{i.Preset.Sticker}|{i.Preset.StickerSize}|{i.Hwnd}";
        if (key == i.StickerKey) { if (i.Sticker != null) i.Sticker.Opacity = i.Preset.Opacity; return; }
        i.Sticker?.Close();
        i.Sticker = null;
        i.StickerKey = key;
        if (key == null || i.Hwnd == 0) return;
        var path = Paths.Resolve(i.Preset.Sticker!);
        if (!File.Exists(path)) return;
        var s = new StickerWindow();
        // render at the window's own scale: crisp, and no more pixels than the screen shows
        var scale = _p.GetBounds(i.Hwnd)?.scale ?? 1;
        s.SetFrames(Images.Load(path, (int)Math.Ceiling(i.Preset.StickerSize * scale)), i.Preset.Opacity);
        s.Opened += (_, _) => { _p.AttachOverlay(s, i.Hwnd); Place(i); };
        i.Sticker = s;
    }

    // ---------- window tracking ----------

    /// <summary>Tell the platform which windows to listen to (and which follow a Claude Code tab).</summary>
    void Watch() => _p.Watch(
        _all.Values.Where(i => i.Hwnd != 0).Select(i => i.Hwnd).Distinct().ToList(),
        _all.Values.Where(i => i.Hwnd != 0 && i.TabId != null).Select(i => i.Hwnd).Distinct().ToList());

    void OnWindowChanged(long hwnd, bool moved)
    {
        if (!_all.Values.Any(i => i.Hwnd == hwnd)) return;
        if (moved) foreach (var i in _all.Values.Where(i => i.Hwnd == hwnd && i.Active)) Place(i);
        else RefreshWindow(hwnd);
    }

    /// <summary>Pick which identity owns the window right now (tab title match), then set icon + stickers.</summary>
    void RefreshWindow(long hwnd)
    {
        if (hwnd == 0) return;
        var ids = _all.Values.Where(i => i.Hwnd == hwnd).ToList();
        if (ids.Count == 0) { _p.RestoreWindowIcon(hwnd); _iconOn.Remove(hwnd); return; }
        var title = _p.GetTitle(hwnd);
        var winner =
            ids.Where(i => i.Tabbed && i.Pid > 0 && i.TabId == null && title.Contains(i.Preset.TitleTag, StringComparison.Ordinal)).OrderByDescending(i => i.SetAt).FirstOrDefault()
            ?? (ids.Any(i => i.TabId != null) && _p.SelectedTabId(hwnd) is { } sel ? ids.Where(i => i.TabId == sel).OrderByDescending(i => i.SetAt).FirstOrDefault() : null)
            ?? ids.Where(i => !i.Tabbed || i.Pid == 0).OrderByDescending(i => i.SetAt).FirstOrDefault();

        foreach (var i in ids) i.Active = i == winner;

        var want = winner?.Preset.Icon is { } icon ? IcoFor(icon) : null;
        if (_iconOn.GetValueOrDefault(hwnd) != want)
        {
            if (want != null) _p.SetWindowIcon(hwnd, want); else _p.RestoreWindowIcon(hwnd);
            _iconOn[hwnd] = want;
        }

        foreach (var i in ids)
        {
            if (i.Sticker == null) continue;
            // title changes (Claude Code's spinner) land here often: move the sticker only when it appears
            if (i.Active) { if (!i.Sticker.IsVisible) { i.Sticker.SetShown(true); Place(i); } }
            else i.Sticker.SetShown(false);
        }
    }

    // RefreshWindow runs on every title change: no file checks there. Cleared when themes change.
    readonly Dictionary<string, string?> _ico = new();

    string? IcoFor(string icon)
    {
        if (!_ico.TryGetValue(icon, out var ico))
            _ico[icon] = ico = File.Exists(Paths.Resolve(icon)) ? Images.IcoFor(Paths.Resolve(icon)) : null;
        return ico;
    }

    void Place(ShellIdentity i)
    {
        if (i.Sticker == null) return;
        var b = _p.GetBounds(i.Hwnd);
        if (b == null) { i.Sticker.SetShown(false); return; }
        if (!i.Sticker.IsVisible && i.Active) i.Sticker.SetShown(true);
        var (r, scale) = b.Value;
        int size = (int)(i.Preset.StickerSize * scale);
        int inset = (int)(_settings.StickerInset * scale);
        int top = inset + (int)(36 * scale);   // keep clear of tabs / caption buttons
        int x = i.Preset.Corner is Corner.TopLeft or Corner.BottomLeft ? r.X + inset : r.Right - inset - size;
        int y = i.Preset.Corner is Corner.TopLeft or Corner.TopRight ? r.Y + top : r.Bottom - inset - size;
        _p.MoveOverlay(i.Sticker, new PixelRect(x, y, size, size));
    }

    /// <summary>Once a second, cheap checks only: shell exited, window closed, tab dragged to another window.</summary>
    void Tick()
    {
        if (_all.Count == 0) return;
        bool moved = false;
        foreach (var i in _all.Values.ToList())
        {
            if (i.Pid > 0 && !Alive(i)) { Remove(i.Id); continue; }
            if (i.ConsoleHwnd != 0)
            {
                var now = _p.WindowForConsole(i.ConsoleHwnd);
                if (now != 0 && now != i.Hwnd)
                {
                    var old = i.Hwnd;
                    i.Hwnd = _p.ResolveWindow(new Request { ConsoleHwnd = i.ConsoleHwnd }, out var tabbed, out var host);
                    i.Tabbed = tabbed; i.Host = host;
                    if (i.TabId != null)   // the old tab id belongs to the old window; the dragged tab is selected in the new one
                        _p.QuerySelectedTabAsync(i.Hwnd).ContinueWith(t => Dispatcher.UIThread.Post(() =>
                        {
                            if (t.Result != null && _all.ContainsKey(i.Id)) { i.TabId = t.Result; Watch(); RefreshWindow(i.Hwnd); }
                        }));
                    ApplyLook(i);
                    RefreshWindow(old);
                    moved = true;
                }
            }
            if (i.Hwnd != 0 && !_p.IsWindowAlive(i.Hwnd))
            {
                if (i.Pid == 0) { Remove(i.Id); continue; }
                i.Hwnd = 0; i.Sticker?.Close(); i.Sticker = null; i.StickerKey = null;
                moved = true;
            }
        }
        if (moved) Watch();
        // safety net for a missed event; RefreshWindow is cheap (no UI Automation)
        if (moved || ++_ticks % 5 == 0)
            foreach (var hwnd in _all.Values.Select(i => i.Hwnd).Where(h => h != 0).Distinct().ToList()) RefreshWindow(hwnd);
    }

    static bool Alive(ShellIdentity i)
    {
        try { return i.Process == null || !i.Process.HasExited; }
        catch { i.Process?.Dispose(); i.Process = null; return true; }   // access denied (elevated shell) → assume alive, stop asking
    }
}
