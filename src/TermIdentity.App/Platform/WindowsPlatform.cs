#if WINDOWS
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using TermIdentity.Core;

namespace TermIdentity.App.Platform;

public sealed class WindowsPlatform : IPlatform
{
    // Hosts that put several shells in one window. Identity shows only while its tab is the active one.
    static readonly HashSet<string> TabbedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "WindowsTerminal", "WindowsTerminalPreview", "Code", "Code - Insiders", "Cursor", "Windsurf",
        "wezterm-gui", "Tabby", "Hyper", "Fluent Terminal", "ConEmu64", "ConEmu",
    };

    readonly Dictionary<long, (IntPtr small, IntPtr big)> _originalIcons = new();
    readonly Dictionary<string, (IntPtr small, IntPtr big)> _iconCache = new();
    WinEventProc? _proc;   // kept alive: native code holds a pointer to it

    public event Action<long, bool>? WindowChanged;

    // ---------- window lookup ----------

    public long WindowForConsole(long consoleHwnd)
    {
        var console = (IntPtr)consoleHwnd;
        if (console == IntPtr.Zero || !IsWindow(console)) return 0;
        var cls = new StringBuilder(64);
        GetClassName(console, cls, cls.Capacity);
        if (cls.ToString() == "PseudoConsoleWindow" || !IsWindowVisible(console))
        {
            // ConPTY pseudo-window: 0×0, "visible". Windows Terminal sets its owner to the terminal window.
            var owner = GetAncestor(console, GA_ROOTOWNER);
            return owner != console && IsWindowVisible(owner) ? (long)owner : 0;
        }
        return consoleHwnd;                                                // classic conhost window
    }

    public long ResolveWindow(Request req, out bool tabbed, out string hostName)
    {
        var console = (IntPtr)req.ConsoleHwnd;
        var target = (IntPtr)WindowForConsole(req.ConsoleHwnd);
        if (target == IntPtr.Zero && req.ForegroundHwnd != 0)
        {
            // VS Code, mintty, others: the window in front, but only if it belongs to one of the shell's ancestors
            // (or the request came from the window picker, which has no pid).
            var fg = GetAncestor((IntPtr)req.ForegroundHwnd, GA_ROOT);
            GetWindowThreadProcessId(fg, out var fgPid);
            if (req.Pid == 0 || Ancestors(req.Pid).Contains((int)fgPid)) target = fg;
        }

        hostName = ProcessName(target);
        tabbed = TabbedHosts.Contains(hostName);
        if (target != IntPtr.Zero && target == console) hostName = "Console";
        return target;
    }

    /// <summary>Parent chain of a process (up to 12 levels), from a toolhelp snapshot.</summary>
    static HashSet<int> Ancestors(int pid)
    {
        var parent = new Dictionary<int, int>();
        var snap = CreateToolhelp32Snapshot(0x2 /*TH32CS_SNAPPROCESS*/, 0);
        try
        {
            var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
            for (bool ok = Process32First(snap, ref e); ok; ok = Process32Next(snap, ref e))
                parent[(int)e.th32ProcessID] = (int)e.th32ParentProcessID;
        }
        finally { CloseHandle(snap); }
        var set = new HashSet<int>();
        for (int i = 0, p = pid; i < 12 && parent.TryGetValue(p, out var pp) && pp != 0 && set.Add(pp); i++) p = pp;
        return set;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PROCESSENTRY32
    {
        public uint dwSize, cntUsage, th32ProcessID; public IntPtr th32DefaultHeapID; public uint th32ModuleID, cntThreads, th32ParentProcessID;
        public int pcPriClassBase; public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
    }
    [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr snap, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr snap, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    static uint WindowPid(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        return pid;
    }

    static string ProcessName(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return "";
        try { using var p = Process.GetProcessById((int)WindowPid(hwnd)); return p.ProcessName; }
        catch { return ""; }
    }

    public bool IsWindowAlive(long hwnd) => hwnd != 0 && IsWindow((IntPtr)hwnd);

    public string GetTitle(long hwnd)
    {
        var len = GetWindowTextLength((IntPtr)hwnd);
        if (len <= 0) return "";
        var sb = new StringBuilder(len + 1);
        GetWindowText((IntPtr)hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    public (PixelRect rect, double scale)? GetBounds(long hwnd)
    {
        var h = (IntPtr)hwnd;
        if (!IsWindow(h) || IsIconic(h) || !IsWindowVisible(h)) return null;
        if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT r, Marshal.SizeOf<RECT>()) != 0)
            GetWindowRect(h, out r);
        var dpi = GetDpiForWindow(h);
        return (new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top), dpi == 0 ? 1 : dpi / 96.0);
    }

    // ---------- icons ----------

    public void SetWindowIcon(long hwnd, string icoPath)
    {
        var h = (IntPtr)hwnd;
        if (!_originalIcons.ContainsKey(hwnd))
            _originalIcons[hwnd] = (SendMessage(h, WM_GETICON, ICON_SMALL, IntPtr.Zero), SendMessage(h, WM_GETICON, ICON_BIG, IntPtr.Zero));
        if (!_iconCache.TryGetValue(icoPath, out var icons))
        {
            icons = (LoadImage(IntPtr.Zero, icoPath, IMAGE_ICON, GetSystemMetrics(SM_CXSMICON), GetSystemMetrics(SM_CYSMICON), LR_LOADFROMFILE),
                     LoadImage(IntPtr.Zero, icoPath, IMAGE_ICON, GetSystemMetrics(SM_CXICON), GetSystemMetrics(SM_CYICON), LR_LOADFROMFILE));
            _iconCache[icoPath] = icons;
        }
        SendMessageTimeout(h, WM_SETICON, ICON_SMALL, icons.small);
        SendMessageTimeout(h, WM_SETICON, ICON_BIG, icons.big);
        // Pinned/grouped apps draw the taskbar button from their AppUserModelID, not WM_SETICON.
        // A per-icon AUMID + relaunch icon gives the window its own button with our icon.
        SetTaskbarIdentity(h, "TermIdentity." + System.IO.Path.GetFileNameWithoutExtension(icoPath), icoPath, GetTitle(hwnd));
    }

    static readonly Guid PKEY_AUMID = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
    static readonly Guid IID_IPropertyStore = new("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");

    static void SetTaskbarIdentity(IntPtr hwnd, string? id, string? ico, string? name)
    {
        try
        {
            var iid = IID_IPropertyStore;
            if (SHGetPropertyStoreForWindow(hwnd, ref iid, out var store) != 0 || store == null) return;
            try
            {
                // order matters: relaunch props first, ID last (taskbar re-reads on ID change)
                Put(store, 2, id == null ? null : "TermIdentity");     // RelaunchCommand (required for icon to apply)
                Put(store, 3, ico == null ? null : ico + ",0");        // RelaunchIconResource
                Put(store, 4, name);                                    // RelaunchDisplayNameResource
                Put(store, 5, id);                                      // ID
                store.Commit();
            }
            finally { Marshal.ReleaseComObject(store); }
        }
        catch (Exception ex) { Log.Write("taskbar identity: " + ex.Message); }
    }

    static void Put(IPropertyStore store, uint pid, string? value)
    {
        var key = new PROPERTYKEY { fmtid = PKEY_AUMID, pid = pid };
        var pv = new PROPVARIANT();
        if (value != null) { pv.vt = 31; /* VT_LPWSTR */ pv.p = Marshal.StringToCoTaskMemUni(value); }
        try { store.SetValue(ref key, ref pv); }
        finally { if (pv.p != IntPtr.Zero) Marshal.FreeCoTaskMem(pv.p); }
    }

    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt, r1, r2, r3; public IntPtr p; public IntPtr p2; }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out uint c);
        void GetAt(uint i, out PROPERTYKEY k);
        void GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
        void SetValue(ref PROPERTYKEY k, ref PROPVARIANT v);
        void Commit();
    }

    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore? store);

    public void RestoreWindowIcon(long hwnd)
    {
        if (!_originalIcons.Remove(hwnd, out var o)) return;
        var h = (IntPtr)hwnd;
        if (!IsWindow(h)) return;
        SendMessageTimeout(h, WM_SETICON, ICON_SMALL, o.small);
        SendMessageTimeout(h, WM_SETICON, ICON_BIG, o.big);
        SetTaskbarIdentity(h, null, null, null);   // back to the app's own taskbar group
    }

    // ---------- focus ----------

    public void Focus(long hwnd, string? tabTag, string? tabId = null)
    {
        var h = (IntPtr)hwnd;
        if (!IsWindow(h)) return;
        if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
        // Foreground lock workaround: a synthetic Alt tap lets us take foreground.
        keybd_event(VK_MENU, 0, 0, UIntPtr.Zero);
        keybd_event(VK_MENU, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        SetForegroundWindow(h);
        if (!string.IsNullOrEmpty(tabTag) || !string.IsNullOrEmpty(tabId)) _tabs.Post(() => _tabs.Select(hwnd, tabTag, tabId));
    }

    // ---------- tabs ----------

    readonly TabTracker _tabs = new();

    public event Action<long>? TabChanged { add => _tabs.Changed += value; remove => _tabs.Changed -= value; }

    public string? SelectedTabId(long hwnd) => _tabs.Selected.GetValueOrDefault(hwnd);

    public Task<string?> QuerySelectedTabAsync(long hwnd) => _tabs.QueryAsync(hwnd);

    /// <summary>
    /// UI Automation calls into Windows Terminal, all on one background thread so they never block the app's UI.
    /// Queried only when the terminal reports a focus or selection change (a tab switch), never on title changes:
    /// Claude Code rewrites its tab title about once a second.
    /// </summary>
    sealed class TabTracker
    {
        public readonly ConcurrentDictionary<long, string?> Selected = new();
        public event Action<long>? Changed;   // raised on the tracker thread

        readonly BlockingCollection<Action> _work = new();
        readonly ConcurrentDictionary<long, byte> _queued = new();
        readonly Dictionary<long, IUIAutomationElement> _lists = new();   // tracker thread only
        IUIAutomation2? _uia;
        IUIAutomationCondition? _selectedTab, _tabList, _tabItem;

        public TabTracker()
        {
            var t = new Thread(() => { foreach (var a in _work.GetConsumingEnumerable()) a(); }) { IsBackground = true, Name = "UIA" };
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
        }

        public void Post(Action a) => _work.Add(() => { try { a(); } catch (Exception ex) { Log.Write("UIA: " + ex.Message); } });

        /// <summary>Re-read the selected tab soon. Bursts of events collapse into one query.</summary>
        public void Refresh(long hwnd)
        {
            if (_queued.TryAdd(hwnd, 0)) Post(() => { _queued.TryRemove(hwnd, out _); Update(hwnd); });
        }

        public Task<string?> QueryAsync(long hwnd)
        {
            var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            _work.Add(() => { try { Update(hwnd); } catch (Exception ex) { Log.Write("UIA: " + ex.Message); } tcs.TrySetResult(Selected.GetValueOrDefault(hwnd)); });
            return tcs.Task;
        }

        public void Forget(long hwnd)
        {
            Selected.TryRemove(hwnd, out _);
            Post(() => _lists.Remove(hwnd));
        }

        IUIAutomation2 Client()
        {
            if (_uia != null) return _uia;
            _uia = Uia.Create();
            _uia.ConnectionTimeout = 1000;   // defaults are 2 s and 20 s: a busy terminal must not stall us
            _uia.TransactionTimeout = 1500;
            _tabItem = _uia.CreatePropertyCondition(Uia.ControlTypeProperty, Uia.TabItemControlType);
            _tabList = _uia.CreatePropertyCondition(Uia.ControlTypeProperty, Uia.TabControlType);
            _selectedTab = _uia.CreateAndCondition(_tabItem, _uia.CreatePropertyCondition(Uia.SelectionItemIsSelectedProperty, true));
            return _uia;
        }

        /// <summary>The window's tab strip, found once (a whole-window search costs ~10 ms, a search in the strip ~0.3 ms).</summary>
        IUIAutomationElement Root(long hwnd, bool fresh)
        {
            if (!fresh && _lists.TryGetValue(hwnd, out var list)) return list;
            var win = Client().ElementFromHandle((IntPtr)hwnd);
            list = win.FindFirst(Uia.TreeScope_Descendants, _tabList!) ?? win;
            _lists[hwnd] = list;
            return list;
        }

        void Update(long hwnd)
        {
            if (!IsWindow((IntPtr)hwnd)) return;
            IUIAutomationElement? tab;
            try { tab = Root(hwnd, false).FindFirst(Uia.TreeScope_Descendants, _selectedTab!); }
            catch (COMException) { tab = Root(hwnd, true).FindFirst(Uia.TreeScope_Descendants, _selectedTab!); }   // strip went stale
            var id = tab == null ? null : Uia.Key(tab);
            if (Selected.TryGetValue(hwnd, out var old) && old == id) return;
            Selected[hwnd] = id;
            Changed?.Invoke(hwnd);
        }

        public void Select(long hwnd, string? tag, string? id)
        {
            var tabs = Root(hwnd, true).FindAll(Uia.TreeScope_Descendants, _tabItem!);
            for (int i = 0; i < (tabs?.Length ?? 0); i++)
            {
                var tab = tabs!.GetElement(i);
                if (id != null ? Uia.Key(tab) != id : !((tab.GetCurrentPropertyValue(Uia.NameProperty) as string) ?? "").Contains(tag!, StringComparison.Ordinal)) continue;
                (tab.GetCurrentPattern(Uia.SelectionItemPattern) as IUIAutomationSelectionItemPattern)?.Select();
                return;
            }
        }
    }

    // ---------- overlay ----------

    public void AttachOverlay(Window overlay, long targetHwnd)
    {
        var h = overlay.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (h == IntPtr.Zero) return;
        var ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
        ex |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        ex &= ~WS_EX_APPWINDOW;
        SetWindowLongPtr(h, GWL_EXSTYLE, (IntPtr)ex);
        SetLayeredWindowAttributes(h, 0, 255, LWA_ALPHA);
        // Owner = terminal window: overlay rides directly above it in z-order and hides when it minimizes.
        SetWindowLongPtr(h, GWLP_HWNDPARENT, (IntPtr)targetHwnd);
    }

    public void MoveOverlay(Window overlay, PixelRect r)
    {
        var h = overlay.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (h == IntPtr.Zero) return;
        // Slot the sticker directly above its terminal, not above everything (a fresh window lands on top).
        var owner = GetWindow(h, GW_OWNER);
        var above = owner == IntPtr.Zero ? IntPtr.Zero : GetWindow(owner, GW_HWNDPREV);
        uint flags = SWP_NOACTIVATE | SWP_NOOWNERZORDER;
        if (owner == IntPtr.Zero || above == h) flags |= SWP_NOZORDER;
        SetWindowPos(h, above == IntPtr.Zero ? HWND_TOP : above, r.X, r.Y, r.Width, r.Height, flags);
    }

    const uint GW_OWNER = 4, GW_HWNDPREV = 3;
    static readonly IntPtr HWND_TOP = IntPtr.Zero;
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);

    // ---------- picker ----------

    public async Task<long> PickWindowAsync(TimeSpan timeout)
    {
        var myPid = (uint)Environment.ProcessId;
        var end = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < end)
        {
            await Task.Delay(120);
            var fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) continue;
            GetWindowThreadProcessId(fg, out var pid);
            if (pid == myPid) continue;
            var cls = new StringBuilder(64);
            GetClassName(fg, cls, cls.Capacity);
            if (cls.ToString() is "Shell_TrayWnd" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland" or "Progman" or "WorkerW") continue;
            return GetAncestor(fg, GA_ROOT);
        }
        return 0;
    }

    // ---------- events ----------

    // Hooks only on the processes that own tagged windows: no tags, no hooks, no wakeups from other apps.
    readonly Dictionary<uint, IntPtr[]> _hooks = new();
    HashSet<long> _watched = new(), _followTabs = new();

    public void Start() => _proc = OnWinEvent;

    public void Watch(IReadOnlyCollection<long> windows, IReadOnlyCollection<long> followTabs)
    {
        _watched = windows.ToHashSet();
        foreach (var gone in _followTabs.Except(followTabs)) _tabs.Forget(gone);
        foreach (var added in followTabs.Except(_followTabs)) _tabs.Refresh(added);
        _followTabs = followTabs.ToHashSet();

        var pids = windows.Select(h => HookPid((IntPtr)h)).Where(p => p != 0).ToHashSet();
        foreach (var pid in _hooks.Keys.Except(pids).ToList()) { foreach (var h in _hooks[pid]) UnhookWinEvent(h); _hooks.Remove(pid); }
        foreach (var pid in pids.Where(p => !_hooks.ContainsKey(p)))
            _hooks[pid] =
            [
                SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_NAMECHANGE, IntPtr.Zero, _proc!, pid, 0, WINEVENT_OUTOFCONTEXT),
                SetWinEventHook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND, IntPtr.Zero, _proc!, pid, 0, WINEVENT_OUTOFCONTEXT),
                // a tab switch in Windows Terminal raises focus + selection events
                SetWinEventHook(EVENT_OBJECT_FOCUS, EVENT_OBJECT_SELECTION, IntPtr.Zero, _proc!, pid, 0, WINEVENT_OUTOFCONTEXT),
            ];
    }

    /// <summary>
    /// Process whose events to hook. Windows reports the shell's pid (and a fake thread) for a classic console
    /// window, but its events come from conhost, so ask the shell for its console host.
    /// </summary>
    static uint HookPid(IntPtr hwnd)
    {
        var pid = WindowPid(hwnd);
        var cls = new StringBuilder(64);
        GetClassName(hwnd, cls, cls.Capacity);
        if (cls.ToString() != "ConsoleWindowClass") return pid;
        var h = OpenProcess(0x1000 /*PROCESS_QUERY_LIMITED_INFORMATION*/, false, pid);
        if (h == IntPtr.Zero) return pid;
        try
        {
            return NtQueryInformationProcess(h, 49 /*ProcessConsoleHostProcess*/, out var host, IntPtr.Size, out _) == 0 && host != 0
                ? (uint)(host & ~3L) : pid;   // low bits are flags
        }
        finally { CloseHandle(h); }
    }

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr h, int cls, out long info, int size, out int ret);

    public void Stop()
    {
        foreach (var h in _hooks.Values.SelectMany(x => x)) UnhookWinEvent(h);
        _hooks.Clear();
        foreach (var hwnd in _originalIcons.Keys.ToList()) RestoreWindowIcon(hwnd);
    }

    void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (hwnd == IntPtr.Zero) return;
        if (ev is EVENT_OBJECT_FOCUS or EVENT_OBJECT_SELECTION)
        {
            var root = (long)GetAncestor(hwnd, GA_ROOT);
            if (_followTabs.Contains(root)) _tabs.Refresh(root);
            return;
        }
        if (idObject != OBJID_WINDOW || idChild != 0 || !_watched.Contains((long)hwnd)) return;
        WindowChanged?.Invoke((long)hwnd, ev != EVENT_OBJECT_NAMECHANGE);
    }

    // ---------- Win32 ----------

    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

    const int GA_ROOT = 2, GA_ROOTOWNER = 3;
    const int GWL_EXSTYLE = -20, GWLP_HWNDPARENT = -8;
    const long WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000, WS_EX_APPWINDOW = 0x40000;
    const uint LWA_ALPHA = 2;
    const uint SWP_NOACTIVATE = 0x10, SWP_NOZORDER = 0x4, SWP_NOOWNERZORDER = 0x200;
    const int WM_GETICON = 0x7F, WM_SETICON = 0x80;
    static readonly IntPtr ICON_SMALL = IntPtr.Zero, ICON_BIG = (IntPtr)1;
    const uint IMAGE_ICON = 1, LR_LOADFROMFILE = 0x10;
    const int SM_CXICON = 11, SM_CYICON = 12, SM_CXSMICON = 49, SM_CYSMICON = 50;
    const int SW_RESTORE = 9, DWMWA_EXTENDED_FRAME_BOUNDS = 9;
    const byte VK_MENU = 0x12; const uint KEYEVENTF_KEYUP = 2;
    const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B, EVENT_OBJECT_NAMECHANGE = 0x800C;
    const uint EVENT_OBJECT_FOCUS = 0x8005, EVENT_OBJECT_SELECTION = 0x8006;
    const uint EVENT_SYSTEM_MINIMIZESTART = 0x16, EVENT_SYSTEM_MINIMIZEEND = 0x17;
    const uint WINEVENT_OUTOFCONTEXT = 0;
    const int OBJID_WINDOW = 0;

    static void SendMessageTimeout(IntPtr h, int msg, IntPtr w, IntPtr l) =>
        SendMessageTimeoutW(h, msg, w, l, 0x2 /*SMTO_ABORTIFHUNG*/, 500, out _);

    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int flags);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, int msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr hInst, string name, uint type, int cx, int cy, uint load);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
}
#endif
