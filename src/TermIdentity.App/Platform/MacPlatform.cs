#if !WINDOWS
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using TermIdentity.Core;

namespace TermIdentity.App.Platform;

/// <summary>
/// Mac stub. Plan (see vault note "Mac Plan"):
///  - window lookup: CGWindowListCopyWindowInfo + parent-pid walk to Terminal/iTerm2/Code/Warp/Ghostty
///  - bounds/move events: AXUIElement (Accessibility permission) kAXMovedNotification / kAXResizedNotification
///  - per-window icon: not possible (Dock is per app) → tab tag + menu-bar icon + sticker only
///  - iTerm2: proprietary escape `ESC ] 1337 ; SetBadgeFormat=` for an in-window badge
///  - overlay: NSWindow level = target level, ignoresMouseEvents = true, addChildWindow on same-app only, so follow by events
/// </summary>
public sealed class MacPlatform : IPlatform
{
    public event Action<long, bool>? WindowChanged { add { } remove { } }
    public event Action<long>? TabChanged { add { } remove { } }

    public long ResolveWindow(Request req, out bool tabbed, out string hostName)
    {
        tabbed = true; hostName = "Mac terminal (stub)";
        return 0;
    }

    public long WindowForConsole(long consoleHwnd) => 0;
    public bool IsWindowAlive(long hwnd) => false;
    public string GetTitle(long hwnd) => "";
    public (PixelRect rect, double scale)? GetBounds(long hwnd) => null;
    public void SetWindowIcon(long hwnd, string icoPath) { }
    public void RestoreWindowIcon(long hwnd) { }
    public void Focus(long hwnd, string? tabTag, string? tabId = null) { }
    public string? SelectedTabId(long hwnd) => null;
    public Task<string?> QuerySelectedTabAsync(long hwnd) => Task.FromResult<string?>(null);
    public void Watch(IReadOnlyCollection<long> windows, IReadOnlyCollection<long> followTabs) { }
    public void AttachOverlay(Window overlay, long targetHwnd) { }
    public void MoveOverlay(Window overlay, PixelRect rect) => overlay.Position = rect.Position;
    public Task<long> PickWindowAsync(TimeSpan timeout) => Task.FromResult(0L);
    public void Start() { }
    public void Stop() { }
}
#endif
