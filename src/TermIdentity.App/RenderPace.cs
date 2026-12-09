using System;
using System.Reflection;
using Avalonia;
using Avalonia.Rendering;

namespace TermIdentity.App;

/// <summary>
/// Avalonia's render loop ticks 60 times a second even when nothing is on screen (~2% of a core, measured).
/// This slows its timer when nothing moves: 60 fps while the main window is open or a sticker animates,
/// 4 fps while only static stickers show (enough to draw one that just appeared), 1 fps otherwise.
/// Avalonia hides the timer API, so this uses reflection on the pinned version (11.3.23). If that fails, the default stays.
/// All calls on the UI thread.
/// </summary>
public static class RenderPace
{
    static object? _timer;
    static FieldInfo? _fps, _running;
    static MethodInfo? _start, _stop;
    static int _fast, _shown, _current = 60;

    public static void Init()
    {
        try
        {
            const BindingFlags inst = BindingFlags.Instance | BindingFlags.NonPublic;
            var loc = typeof(AvaloniaLocator).GetProperty("Current", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(null)!;
            var timer = loc.GetType().GetMethod("GetService", [typeof(Type)])!.Invoke(loc, [typeof(IRenderTimer)]);
            if (timer is not DefaultRenderTimer) { Log.Write($"render pace off: timer is {timer?.GetType().Name}"); return; }
            var t = typeof(DefaultRenderTimer);
            _fps = t.GetField("<FramesPerSecond>k__BackingField", inst)!;
            _running = t.GetField("_subscription", inst)!;
            _start = t.GetMethod("Start", inst)!;
            _stop = t.GetMethod("Stop", inst)!;
            _timer = timer;
            Apply();
        }
        catch (Exception ex) { _timer = null; Log.Write("render pace off: " + ex.Message); }
    }

    /// <summary>Something animates or takes input (main window, animated sticker).</summary>
    public static void Fast(bool on) { _fast += on ? 1 : -1; Apply(); }

    /// <summary>A static sticker is on screen.</summary>
    public static void Shown(bool on) { _shown += on ? 1 : -1; Apply(); }

    static void Apply()
    {
        if (_timer == null) return;
        int fps = _fast > 0 ? 60 : _shown > 0 ? 4 : 1;
        if (fps == _current) return;
        _current = fps;
        try
        {
            bool running = _running!.GetValue(_timer) != null;
            if (running) _stop!.Invoke(_timer, null);
            _fps!.SetValue(_timer, fps);
            if (running) _start!.Invoke(_timer, null);
        }
        catch (Exception ex) { _timer = null; Log.Write("render pace off: " + ex.Message); }
    }
}
