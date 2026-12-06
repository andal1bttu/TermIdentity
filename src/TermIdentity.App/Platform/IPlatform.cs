using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using TermIdentity.Core;

namespace TermIdentity.App.Platform;

/// <summary>Everything OS-specific. Windows is real; Mac is a stub until built on a Mac.</summary>
public interface IPlatform
{
    /// <summary>Find the top-level window that shows this shell. tabbed = window can host many shells (match by title).</summary>
    long ResolveWindow(Request req, out bool tabbed, out string hostName);

    bool IsWindowAlive(long hwnd);
    string GetTitle(long hwnd);
    /// <summary>Visible bounds in physical pixels, plus the window's scale (1.0 = 96 DPI).</summary>
    (PixelRect rect, double scale)? GetBounds(long hwnd);

    void SetWindowIcon(long hwnd, string icoPath);
    void RestoreWindowIcon(long hwnd);

    /// <summary>Bring window forward and, for tabbed hosts, select the tab with this id or whose title contains tag.</summary>
    void Focus(long hwnd, string? tabTag, string? tabId = null);

    /// <summary>Stable id of the selected tab in a tabbed host (Windows Terminal), or null.</summary>
    string? SelectedTabId(long hwnd);

    /// <summary>Make overlay click-through, hidden from taskbar/Alt-Tab and owned by target (so it follows z-order).</summary>
    void AttachOverlay(Window overlay, long targetHwnd);
    void MoveOverlay(Window overlay, PixelRect rect);

    /// <summary>Wait until the user clicks some other window; returns it (0 = timeout).</summary>
    Task<long> PickWindowAsync(TimeSpan timeout);

    /// <summary>Raised for move/resize (true) or title change (false) of any top-level window.</summary>
    event Action<long, bool>? WindowChanged;
    void Start();
    void Stop();

    static IPlatform Create() =>
#if WINDOWS
        new WindowsPlatform();
#else
        new MacPlatform();
#endif
}
