using System.Text.Json;
using System.Text.Json.Serialization;

namespace TermIdentity.Core;

public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>A saved look: icon + sticker + tab tag. Asset refs are library-relative, e.g. "icons/rocket.svg".</summary>
public sealed class Preset
{
    public string Name { get; set; } = "";
    public string Emoji { get; set; } = "";
    public string? Icon { get; set; }
    public string? Sticker { get; set; }
    public Corner Corner { get; set; } = Corner.BottomRight;
    public int StickerSize { get; set; } = 96;   // px at 100% scaling
    public double Opacity { get; set; } = 1.0;

    /// <summary>Text the shell puts in its window/tab title. App matches on it to know which tab is active.</summary>
    [JsonIgnore]
    public string TitleTag => string.IsNullOrWhiteSpace(Emoji) ? Name : $"{Emoji} {Name}";

    public Preset Clone() => (Preset)MemberwiseClone();
}

/// <summary>One message from termid / module to the app. One JSON line per pipe connection.</summary>
public sealed class Request
{
    public string Cmd { get; set; } = "";       // set | clear | list | presets | assets | save | ping | quit
    public int Pid { get; set; }                // shell process id
    public long ConsoleHwnd { get; set; }       // GetConsoleWindow() from the shell's console (Windows)
    public long ForegroundHwnd { get; set; }    // window in front when the command ran
    public string? PresetName { get; set; }
    public Preset? Preset { get; set; }         // inline overrides
    public bool FollowSelectedTab { get; set; } // title is not ours (Claude Code): remember the selected tab instead
}

public sealed class Response
{
    public bool Ok { get; set; } = true;
    public string Message { get; set; } = "";
    public List<string>? Items { get; set; }

    public static Response Fail(string msg) => new() { Ok = false, Message = msg };
}

public static class Json
{
    public static readonly JsonSerializerOptions Opts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = false,
    };
    public static readonly JsonSerializerOptions Pretty = new(Opts) { WriteIndented = true };
}
