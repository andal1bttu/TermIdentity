using System.Text.Json;

namespace TermIdentity.Core;

public sealed class Settings
{
    public int DefaultStickerSize { get; set; } = 96;
    public int StickerInset { get; set; } = 28;       // px from window edge (clears scrollbar)
    public bool PerShellTrayIcons { get; set; } = true;
}

/// <summary>Presets, settings and the asset library on disk.</summary>
public static class Store
{
    public static List<Preset> LoadPresets() => Load<List<Preset>>(Paths.PresetsFile) ?? [];
    public static void SavePresets(IEnumerable<Preset> p) => Save(Paths.PresetsFile, p.OrderBy(x => x.Name).ToList());

    public static Settings LoadSettings() => Load<Settings>(Paths.SettingsFile) ?? new Settings();
    public static void SaveSettings(Settings s) => Save(Paths.SettingsFile, s);

    public static Preset? FindPreset(string name) =>
        LoadPresets().FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static void UpsertPreset(Preset preset)
    {
        var all = LoadPresets();
        all.RemoveAll(p => p.Name.Equals(preset.Name, StringComparison.OrdinalIgnoreCase));
        all.Add(preset);
        SavePresets(all);
    }

    public static void DeletePreset(string name)
    {
        var all = LoadPresets();
        all.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        SavePresets(all);
    }

    /// <summary>Library refs like "icons/rocket.svg" for kind "icons" or "stickers".</summary>
    public static List<string> ListAssets(string kind)
    {
        var dir = Path.Combine(Paths.Library, kind);
        if (!Directory.Exists(dir)) return [];
        return Directory.EnumerateFiles(dir)
            .Where(f => Paths.ImageExts.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Select(f => $"{kind}/{Path.GetFileName(f)}")
            .OrderBy(x => x).ToList();
    }

    /// <summary>Accepts "rocket", "rocket.svg" or "icons/rocket.svg"; returns the library ref or null.</summary>
    public static string? FindAsset(string kind, string? nameOrRef)
    {
        if (string.IsNullOrWhiteSpace(nameOrRef)) return null;
        if (File.Exists(nameOrRef)) return Import(kind, nameOrRef);   // a path to a file on disk
        var all = ListAssets(kind);
        var n = nameOrRef.Replace('\\', '/');
        return all.FirstOrDefault(a => a.Equals(n, StringComparison.OrdinalIgnoreCase))
            ?? all.FirstOrDefault(a => Path.GetFileName(a).Equals(n, StringComparison.OrdinalIgnoreCase))
            ?? all.FirstOrDefault(a => Path.GetFileNameWithoutExtension(a).Equals(n, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Copies a user file into the library and returns its ref.</summary>
    public static string Import(string kind, string file)
    {
        var ext = Path.GetExtension(file).ToLowerInvariant();
        if (!Paths.ImageExts.Contains(ext)) throw new InvalidOperationException($"Unsupported file type {ext}");
        var dir = Path.Combine(Paths.Library, kind);
        Directory.CreateDirectory(dir);
        var full = Path.GetFullPath(file);
        if (Path.GetDirectoryName(full)!.Equals(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase))
            return $"{kind}/{Path.GetFileName(full)}";
        var baseName = Path.GetFileNameWithoutExtension(file);
        var dest = Path.Combine(dir, baseName + ext);
        for (int i = 2; File.Exists(dest); i++) dest = Path.Combine(dir, $"{baseName}-{i}{ext}");
        File.Copy(file, dest);
        return $"{kind}/{Path.GetFileName(dest)}";
    }

    static T? Load<T>(string file)
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize<T>(File.ReadAllText(file), Json.Pretty) : default; }
        catch { return default; }
    }

    static void Save<T>(string file, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(value, Json.Pretty));
    }
}
