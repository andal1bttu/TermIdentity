namespace TermIdentity.Core;

public static class Paths
{
    /// <summary>Set TERMIDENTITY_INSTANCE to run a second copy (testing) with its own pipe and single-instance lock.</summary>
    public static string Instance { get; } = Environment.GetEnvironmentVariable("TERMIDENTITY_INSTANCE") ?? "";
    public static string PipeName { get; } = Instance == "" ? "TermIdentity.v1" : "TermIdentity.v1." + Instance;

    /// <summary>%APPDATA%\TermIdentity on Windows, ~/Library/Application Support/TermIdentity on Mac.</summary>
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TermIdentity");

    public static string Library => Path.Combine(DataDir, "library");
    public static string Icons => Path.Combine(Library, "icons");
    public static string Stickers => Path.Combine(Library, "stickers");
    public static string Cache => Path.Combine(DataDir, "cache");
    public static string PresetsFile => Path.Combine(DataDir, "presets.json");
    public static string SettingsFile => Path.Combine(DataDir, "settings.json");
    public static string LogFile => Path.Combine(DataDir, "termidentity.log");

    public static readonly string[] ImageExts = [".png", ".jpg", ".jpeg", ".svg", ".gif", ".webp", ".apng", ".json", ".lottie", ".ico", ".bmp"];

    public static string Resolve(string assetRef) => Path.Combine(Library, assetRef.Replace('/', Path.DirectorySeparatorChar));

    public static void Ensure()
    {
        Directory.CreateDirectory(Icons);
        Directory.CreateDirectory(Stickers);
        Directory.CreateDirectory(Cache);
    }
}
