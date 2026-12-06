using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using TermIdentity.Core;

// termid: tiny client that tags the calling shell. Shares the shell's console, so
// GetConsoleWindow() here is the shell's console window.

const string Usage = """
termid: give this terminal an icon + sticker

  termid set [--name N] [--icon I] [--sticker S] [--emoji E] [--corner TopLeft|TopRight|BottomLeft|BottomRight]
             [--size PX] [--opacity 0-1] [--preset P] [--pid PID]
  termid preset NAME           apply a saved theme (also: termid theme NAME)
  termid save NAME [options]   save options as a preset (doesn't apply)
  termid clear                 remove identity from this shell
  termid get                   print this shell's title tag
  termid list                  active identities
  termid presets               saved presets
  termid assets icons|stickers library contents
  termid import icons|stickers FILE
  termid app | ui | quit       start app / open its window / stop it

Icons/stickers: library name ("rocket"), ref ("icons/rocket.svg") or a file path (auto-imported).
""";

Console.OutputEncoding = new UTF8Encoding(false);
if (args.Length == 0 || args[0] is "-h" or "--help" or "help") { Console.WriteLine(Usage); return 0; }

var cmd = args[0].ToLowerInvariant();

// Internal: cmd.exe puts its own title back when a command ends, so a detached copy sets the tag again afterwards.
if (cmd == "__title" && args.Length == 3 && OperatingSystem.IsWindows())
{
    Thread.Sleep(400);
    Native.SetTitleOf(int.Parse(args[2]), args[1]);
    return 0;
}
var opts = ParseOpts(args.Skip(1).ToArray(), out var positional);
int pid = opts.TryGetValue("pid", out var p) ? int.Parse(p) : Native.ParentPid();

// Claude Code runs "!" commands in short-lived shells that have no console of their own.
// Borrow the console of the nearest ancestor that has one (claude.exe) and track that process instead,
// so the identity lives as long as the Claude Code session. Wrapper --pid values point at the short-lived shell.
bool viaClaude = false;
if (OperatingSystem.IsWindows() && cmd is "set" or "preset" or "theme" or "clear" or "get"
    && (Environment.GetEnvironmentVariable("CLAUDECODE") == "1" || (!opts.ContainsKey("pid") && !Native.UsableConsole())))
{
    var owner = Native.BorrowAncestorConsole();
    if (owner > 0)
    {
        pid = owner;
        viaClaude = Native.ProcessName(owner) is "claude" or "node";
    }
}

switch (cmd)
{
    case "app":
        return EnsureApp() ? Ok("TermIdentity running.") : Err("Could not start TermIdentity app.");

    case "assets":
        Paths.Ensure();
        foreach (var a in Store.ListAssets(positional.FirstOrDefault() ?? "icons")) Console.WriteLine(a);
        return 0;

    case "import":
        if (positional.Count < 2) return Err("usage: termid import icons|stickers FILE");
        Paths.Ensure();
        Console.WriteLine(Store.Import(positional[0], positional[1]));
        return 0;

    case "presets":
        foreach (var pr in Store.LoadPresets())
            Console.WriteLine($"{pr.Name,-20} {pr.Emoji,-3} icon={pr.Icon ?? "-"} sticker={pr.Sticker ?? "-"} {pr.Corner} {pr.StickerSize}px");
        return 0;

    case "save":
    {
        var name = positional.FirstOrDefault() ?? opts.GetValueOrDefault("name");
        if (string.IsNullOrWhiteSpace(name)) return Err("usage: termid save NAME [options]");
        var preset = Store.FindPreset(name) ?? new Preset { Name = name };
        var err = ApplyOpts(preset, opts);
        if (err != null) return Err(err);
        preset.Name = name;
        Store.UpsertPreset(preset);
        return Ok($"Saved preset '{name}'.");
    }

    case "preset":
    case "theme":
    case "set":
    {
        if (cmd is "preset" or "theme") opts["preset"] = positional.FirstOrDefault() ?? opts.GetValueOrDefault("preset") ?? "";
        Paths.Ensure();
        if (!EnsureApp()) return Err("TermIdentity app not running and could not be started.");   // first run seeds library + presets
        var preset = new Preset { StickerSize = Store.LoadSettings().DefaultStickerSize };
        if (opts.TryGetValue("preset", out var pn) && pn != "")
        {
            var found = Store.FindPreset(pn);
            if (found == null) return Err($"No preset '{pn}'. See: termid presets");
            preset = found.Clone();
        }
        var err = ApplyOpts(preset, opts);
        if (err != null) return Err(err);
        if (string.IsNullOrWhiteSpace(preset.Name))
            preset.Name = Path.GetFileName(Environment.CurrentDirectory);
        if (preset.Icon == null && preset.Sticker == null && preset.Emoji == "")
            return Err("Nothing to set. Give --icon, --sticker, --emoji or --preset.");

        var res = PipeClient.Send(new Request
        {
            Cmd = "set", Pid = pid, Preset = preset, FollowSelectedTab = viaClaude,
            ConsoleHwnd = Native.ConsoleHwnd(), ForegroundHwnd = Native.ForegroundHwnd(),
        });
        if (res is not { Ok: true }) return Err(res?.Message ?? "No reply from app.");
        if (!viaClaude) SetTitle(preset.TitleTag);   // Claude Code owns its tab title and rewrites it
        if (!viaClaude && OperatingSystem.IsWindows() && Native.ProcessName(pid) == "cmd")
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { "__title", preset.TitleTag, pid.ToString() }, CreateNoWindow = true, UseShellExecute = false });
        if (opts.TryGetValue("tag-file", out var tf) && tf != "") File.WriteAllText(tf, preset.TitleTag, new UTF8Encoding(false));
        return Ok(res.Message);
    }

    case "clear":
    {
        var res = PipeClient.Send(new Request { Cmd = "clear", Pid = pid });
        return res is { Ok: true } ? Ok(res.Message) : Err(res?.Message ?? "App not running.");
    }

    case "get":
    {
        var res = PipeClient.Send(new Request { Cmd = "get", Pid = pid });
        if (res is { Ok: true }) Console.WriteLine(res.Message);
        return res is { Ok: true } ? 0 : 1;
    }

    case "list":
    {
        var res = PipeClient.Send(new Request { Cmd = "list" });
        if (res == null) return Err("App not running.");
        foreach (var i in res.Items ?? []) Console.WriteLine(i);
        return 0;
    }

    case "ui":
        if (!EnsureApp()) return Err("Could not start TermIdentity app.");
        PipeClient.Send(new Request { Cmd = "show" });
        return 0;

    case "quit":
        PipeClient.Send(new Request { Cmd = "quit" });
        return Ok("TermIdentity stopped.");

    default:
        Console.Error.WriteLine($"Unknown command '{cmd}'.\n");
        Console.WriteLine(Usage);
        return 2;
}

static int Ok(string m) { if (m != "") Console.WriteLine(m); return 0; }
static int Err(string m) { Console.Error.WriteLine("termid: " + m); return 1; }

static Dictionary<string, string> ParseOpts(string[] a, out List<string> positional)
{
    var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    positional = [];
    for (int i = 0; i < a.Length; i++)
    {
        if (a[i].StartsWith("--") || (a[i].StartsWith('-') && a[i].Length > 1 && !char.IsDigit(a[i][1])))
        {
            var k = a[i].TrimStart('-');
            d[k] = i + 1 < a.Length ? a[++i] : "";
        }
        else positional.Add(a[i]);
    }
    return d;
}

static string? ApplyOpts(Preset p, Dictionary<string, string> o)
{
    if (o.TryGetValue("name", out var n)) p.Name = n;
    if (o.TryGetValue("emoji", out var e)) p.Emoji = e;
    if (o.TryGetValue("icon", out var i))
        p.Icon = i == "" || i == "none" ? null : Store.FindAsset("icons", i) ?? Store.FindAsset("stickers", i);
    if (o.ContainsKey("icon") && o["icon"] is not ("" or "none") && p.Icon == null) return $"Icon '{o["icon"]}' not found. See: termid assets icons";
    if (o.TryGetValue("sticker", out var s))
        p.Sticker = s == "" || s == "none" ? null : Store.FindAsset("stickers", s) ?? Store.FindAsset("icons", s);
    if (o.ContainsKey("sticker") && o["sticker"] is not ("" or "none") && p.Sticker == null) return $"Sticker '{o["sticker"]}' not found. See: termid assets stickers";
    if (o.TryGetValue("corner", out var c))
    {
        if (!Enum.TryParse<Corner>(c, true, out var cc)) return "corner must be TopLeft, TopRight, BottomLeft or BottomRight";
        p.Corner = cc;
    }
    if (o.TryGetValue("size", out var z) && int.TryParse(z, out var zz)) p.StickerSize = Math.Clamp(zz, 16, 1024);
    if (o.TryGetValue("opacity", out var op) && double.TryParse(op, System.Globalization.CultureInfo.InvariantCulture, out var oo)) p.Opacity = Math.Clamp(oo, 0.05, 1);
    return null;
}

static void SetTitle(string tag)
{
    if (OperatingSystem.IsWindows() && Native.ConsoleHwnd() != 0)
        try { Console.Title = tag; } catch (IOException) { }  // shared console → shell's tab/window title
    else if (!Console.IsOutputRedirected)
        Console.Write($"\u001b]0;{tag}\u0007");                // OSC 0: xterm-style title (Mac, mintty, iTerm2…)
}

static bool EnsureApp()
{
    if (PipeClient.Send(new Request { Cmd = "ping" }, 300) is { Ok: true }) return true;
    var dir = AppContext.BaseDirectory;
    var exe = OperatingSystem.IsWindows() ? "TermIdentity.exe" : "TermIdentity";
    var path = new[] { Path.Combine(dir, exe), Path.Combine(dir, "..", "app", exe) }.FirstOrDefault(File.Exists);
    if (path == null) return false;
    Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path)! });
    for (int i = 0; i < 40; i++)
    {
        Thread.Sleep(150);
        if (PipeClient.Send(new Request { Cmd = "ping" }, 300) is { Ok: true }) return true;
    }
    return false;
}

static class Native
{
    [DllImport("kernel32.dll")] static extern IntPtr GetConsoleWindow();
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr h, int cls, ref PBI info, int len, out int ret);

    [DllImport("kernel32.dll")] static extern bool FreeConsole();
    [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int n);
    [DllImport("kernel32.dll")] static extern bool SetStdHandle(int n, IntPtr h);
    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);

    [StructLayout(LayoutKind.Sequential)]
    struct PBI { public IntPtr R1, Peb, R2a, R2b, UniqueId, ParentId; }

    static long _borrowed;   // console window of the ancestor we looked at (we detach right away)
    public static long ConsoleHwnd() => _borrowed != 0 ? _borrowed : OperatingSystem.IsWindows() ? GetConsoleWindow() : 0;
    public static long ForegroundHwnd() => OperatingSystem.IsWindows() ? GetForegroundWindow() : 0;

    /// <summary>A console that shows on screen: a visible conhost window or a ConPTY (Windows Terminal, VS Code) one.</summary>
    public static bool UsableConsole()
    {
        var h = GetConsoleWindow();
        if (h == IntPtr.Zero) return false;
        var cls = new System.Text.StringBuilder(64);
        GetClassName(h, cls, cls.Capacity);
        return cls.ToString() == "PseudoConsoleWindow" || IsWindowVisible(h);
    }

    /// <summary>Attach to the console of the nearest ancestor that has a usable one. Returns its pid, or 0.</summary>
    public static int BorrowAncestorConsole()
    {
        // Keep our stdout/stderr pipes: output must go back to the caller (Claude Code), not into the terminal.
        var std = new[] { GetStdHandle(-10), GetStdHandle(-11), GetStdHandle(-12) };
        var seen = new HashSet<int>();
        int found = 0;
        for (int pid = ParentPid(), i = 0; pid > 4 && i < 16 && seen.Add(pid); pid = ParentPidOf(pid), i++)
        {
            FreeConsole();
            if (AttachConsole(pid) && UsableConsole()) { found = pid; _borrowed = GetConsoleWindow(); break; }
        }
        FreeConsole();
        SetStdHandle(-10, std[0]); SetStdHandle(-11, std[1]); SetStdHandle(-12, std[2]);
        return found;
    }

    public static string ProcessName(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return p.ProcessName.ToLowerInvariant(); } catch { return ""; }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool SetConsoleTitle(string t);

    /// <summary>Set the console title of another process (attach, set, detach).</summary>
    public static void SetTitleOf(int pid, string title)
    {
        FreeConsole();
        if (AttachConsole(pid)) SetConsoleTitle(title);
        FreeConsole();
    }

    static int ParentPidOf(int pid)
    {
        var h = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == IntPtr.Zero) return 0;
        try
        {
            var pbi = new PBI();
            return NtQueryInformationProcess(h, 0, ref pbi, Marshal.SizeOf<PBI>(), out _) == 0 ? (int)pbi.ParentId : 0;
        }
        finally { CloseHandle(h); }
    }

    public static int ParentPid()
    {
        if (OperatingSystem.IsWindows()) return ParentPidOf(Environment.ProcessId);
        // Mac / Linux
        var psi = new ProcessStartInfo("ps", $"-o ppid= -p {Environment.ProcessId}") { RedirectStandardOutput = true };
        using var ps = Process.Start(psi)!;
        return int.TryParse(ps.StandardOutput.ReadToEnd().Trim(), out var pp) ? pp : 0;
    }
}
