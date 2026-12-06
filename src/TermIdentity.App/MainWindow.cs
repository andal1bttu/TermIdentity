using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using TermIdentity.Core;

namespace TermIdentity.App;

/// <summary>Shells · Themes (saved presets) · Library · Settings. Plain code UI, no bindings.</summary>
public sealed class MainWindow : Window
{
    static readonly string[] Corners = Enum.GetNames<Corner>();

    readonly TabControl _tabs = new();
    readonly ListBox _shells = new() { MinHeight = 200 };
    readonly ComboBox _shellPreset = new() { MinWidth = 180 };
    readonly TextBlock _status = new() { Foreground = Brushes.Gray, Margin = new Thickness(0, 6) };

    readonly ListBox _presets = new();
    readonly TextBox _name = new(), _emoji = new() { Width = 80, HorizontalAlignment = HorizontalAlignment.Left };
    readonly ComboBox _icon = new() { MinWidth = 260 }, _sticker = new() { MinWidth = 260 }, _corner = new() { ItemsSource = Corners };
    readonly Slider _size = new() { Minimum = 16, Maximum = 512, Width = 220 }, _opacity = new() { Minimum = 0.1, Maximum = 1, Width = 220 };
    readonly TextBlock _shellCmd = new() { FontFamily = Mono, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _themeCmd = new() { FontFamily = Mono, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _sizeLbl = new() { VerticalAlignment = VerticalAlignment.Center }, _opLbl = new() { VerticalAlignment = VerticalAlignment.Center };

    readonly WrapPanel _iconGrid = new(), _stickerGrid = new();

    readonly NumericUpDown _defSize = new() { Minimum = 16, Maximum = 512, Width = 140 }, _inset = new() { Minimum = 0, Maximum = 400, Width = 140 };
    readonly CheckBox _perTray = new() { Content = "One tray icon per tagged shell" };

    public MainWindow()
    {
        Title = "TermIdentity";
        Icon = App.DefaultIcon;
        Width = 860; Height = 760;
        _icon.ItemTemplate = AssetTemplate;
        _sticker.ItemTemplate = AssetTemplate;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _tabs.Items.Add(new TabItem { Header = "Shells", Content = ShellsTab() });
        _tabs.Items.Add(new TabItem { Header = "Themes", Content = PresetsTab() });
        _tabs.Items.Add(new TabItem { Header = "Library", Content = LibraryTab() });
        _tabs.Items.Add(new TabItem { Header = "Settings", Content = SettingsTab() });
        Content = new DockPanel { Margin = new Thickness(12), Children = { Dock(_status, Avalonia.Controls.Dock.Bottom), _tabs } };

        App.Manager.Changed += RefreshShells;
        Closed += (_, _) => App.Manager.Changed -= RefreshShells;
        RefreshAll();
    }

    // ---------- Shells ----------

    Control ShellsTab()
    {
        _shellPreset.SelectionChanged += (_, _) => _shellCmd.Text = _shellPreset.SelectedItem is string n ? $"{TerminalCmd(n)}      Claude Code:  {ClaudeCmd(n)}" : "";
        var top = new StackPanel
        {
            Spacing = 4, Margin = new Thickness(0, 0, 0, 8),
            Children =
            {
                Row(new TextBlock { Text = "Theme:", VerticalAlignment = VerticalAlignment.Center }, _shellPreset,
                    CopyBtn("Copy for terminal", () => TerminalCmd(_shellPreset.SelectedItem as string)),
                    CopyBtn("Copy for Claude Code", () => ClaudeCmd(_shellPreset.SelectedItem as string))),
                _shellCmd,
                new TextBlock { Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap,
                    Text = "Terminal: paste into PowerShell, cmd or bash and press Enter.  Claude Code: paste into the Claude Code prompt (the ! runs it as a shell command) and press Enter.\n" +
                           "Or press 'Tag a window…' and click any window." },
            },
        };
        var buttons = Row(
            Btn("Go to", () => { if (SelectedShell() is { } s) App.Manager.Focus(s); }),
            Btn("Remove", () => { if (SelectedShell() is { } s) App.Manager.Remove(s.Id); }),
            Btn("Apply theme to selected", ApplyPresetToShell),
            Btn("Tag a window…", StartPick));
        return new DockPanel
        {
            Children =
            {
                Dock(top, Avalonia.Controls.Dock.Top),
                Dock(buttons, Avalonia.Controls.Dock.Bottom),
                _shells,
            },
        };
    }

    void RefreshShells()
    {
        var sel = SelectedShell()?.Id;
        _shells.ItemsSource = App.Manager.All.OrderBy(i => i.Preset.Name).Select(i =>
        {
            var src = i.Preset.Icon ?? i.Preset.Sticker;
            return (Control)new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 10, Tag = i.Id,
                Children =
                {
                    new Image { Width = 28, Height = 28, Source = Thumb(src, 56) },
                    new TextBlock { Text = i.Describe(), FontFamily = Mono, VerticalAlignment = VerticalAlignment.Center },
                },
            };
        }).ToList();
        if (sel != null) SelectShell(sel);
    }

    ShellIdentity? SelectedShell() =>
        (_shells.SelectedItem as Control)?.Tag is string id ? App.Manager.All.FirstOrDefault(i => i.Id == id) : null;

    public void SelectShell(string id)
    {
        _tabs.SelectedIndex = 0;
        _shells.SelectedItem = (_shells.ItemsSource as IEnumerable<Control>)?.FirstOrDefault(c => (string?)c.Tag == id);
    }

    void ApplyPresetToShell()
    {
        if (SelectedShell() is not { } s || _shellPreset.SelectedItem is not string name || Store.FindPreset(name) is not { } p) return;
        App.Manager.UpdatePreset(s.Id, p);
        Status($"Applied '{name}'. Shell's tab title updates next time you run Set-Identity in it.");
    }

    public async void StartPick()
    {
        if (_shellPreset.SelectedItem is not string name || Store.FindPreset(name) is not { } p)
        {
            _tabs.SelectedIndex = 0;
            Status("Choose a theme first, then press 'Tag a window…'.");
            return;
        }
        Status("Click the terminal window to tag (15 s)…");
        WindowState = WindowState.Minimized;
        var hwnd = await App.Platform.PickWindowAsync(TimeSpan.FromSeconds(15));
        WindowState = WindowState.Normal;
        Activate();
        if (hwnd == 0) { Status("No window picked."); return; }
        App.Manager.AssignWindow(hwnd, p);
        Status($"Tagged window with '{p.TitleTag}'.");
    }

    // ---------- Presets ----------

    Control PresetsTab()
    {
        _presets.SelectionChanged += (_, _) => LoadPreset();
        _name.TextChanged += (_, _) => _themeCmd.Text = string.IsNullOrWhiteSpace(_name.Text) ? "" : $"{TerminalCmd(_name.Text.Trim())}      Claude Code:  {ClaudeCmd(_name.Text.Trim())}";
        _size.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) _sizeLbl.Text = $"{(int)_size.Value}px"; };
        _opacity.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) _opLbl.Text = $"{_opacity.Value:P0}"; };

        var form = new StackPanel
        {
            Spacing = 8, Margin = new Thickness(16, 0, 0, 0),
            Children =
            {
                new TextBlock { Text = "Use this theme", FontWeight = FontWeight.SemiBold },
                Row(CopyBtn("Copy for terminal", () => TerminalCmd(_name.Text?.Trim())),
                    CopyBtn("Copy for Claude Code", () => ClaudeCmd(_name.Text?.Trim()))),
                _themeCmd,
                new TextBlock { Text = "Edit", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 10, 0, 0) },
                Field("Name", _name),
                Field("Tab emoji", _emoji),
                Field("Icon", _icon),
                Field("Sticker", _sticker),
                Field("Sticker corner", _corner),
                Field("Sticker size", Row(_size, _sizeLbl)),
                Field("Opacity", Row(_opacity, _opLbl)),
                Row(Btn("Save", SavePreset), Btn("Duplicate", DuplicatePreset), Btn("Delete", DeletePreset)),
                new TextBlock { Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap,
                    Text = "Save stores the theme under the name above. A new name makes a new theme and leaves the old one as it was." },

            },
        };
        var list = new DockPanel { Width = 200, Children = { Dock(Btn("+ New theme", NewPreset), Avalonia.Controls.Dock.Top), _presets } };
        _presets.Margin = new Thickness(0, 6, 0, 0);
        return new DockPanel { Children = { Dock(list, Avalonia.Controls.Dock.Left), new ScrollViewer { Content = form } } };
    }

    void RefreshPresets()
    {
        var names = Store.LoadPresets().Select(p => p.Name).ToList();
        var sel = _presets.SelectedItem as string;
        _presets.ItemsSource = names;
        _shellPreset.ItemsSource = names;
        if (_shellPreset.SelectedIndex < 0 && names.Count > 0) _shellPreset.SelectedIndex = 0;
        _icon.ItemsSource = AssetItems("icons");
        _sticker.ItemsSource = AssetItems("stickers");
        if (sel != null && names.Contains(sel)) _presets.SelectedItem = sel;
        else if (names.Count > 0) _presets.SelectedIndex = 0;
        else NewPreset();
    }

    void LoadPreset()
    {
        if (_presets.SelectedItem is not string n || Store.FindPreset(n) is not { } p) return;
        _name.Text = p.Name; _emoji.Text = p.Emoji;
        SelectAsset(_icon, p.Icon); SelectAsset(_sticker, p.Sticker);
        _corner.SelectedItem = p.Corner.ToString();
        _size.Value = p.StickerSize; _opacity.Value = p.Opacity;
    }

    void NewPreset()
    {
        _presets.SelectedItem = null;
        _name.Text = ""; _emoji.Text = "";
        _icon.SelectedIndex = 0; _sticker.SelectedIndex = 0;
        _corner.SelectedItem = nameof(Corner.BottomRight);
        _size.Value = Store.LoadSettings().DefaultStickerSize; _opacity.Value = 1;
        _name.Focus();
    }

    void SavePreset()
    {
        var name = _name.Text?.Trim();
        if (string.IsNullOrEmpty(name)) { Status("Give the theme a name first."); return; }
        var p = new Preset
        {
            Name = name, Emoji = _emoji.Text?.Trim() ?? "",
            Icon = SelectedAsset(_icon),
            Sticker = SelectedAsset(_sticker),
            Corner = Enum.Parse<Corner>(_corner.SelectedItem as string ?? nameof(Corner.BottomRight)),
            StickerSize = (int)_size.Value, Opacity = Math.Round(_opacity.Value, 2),
        };
        Store.UpsertPreset(p);
        // live-update shells using this preset
        foreach (var s in App.Manager.All.Where(s => s.Preset.Name == name).ToList()) App.Manager.UpdatePreset(s.Id, p);
        RefreshPresets();
        _presets.SelectedItem = name;
        Status($"Saved theme '{name}'. Use the copy buttons above to apply it.");
    }

    void DuplicatePreset()
    {
        if (_presets.SelectedItem is not string n) { Status("Pick a theme to duplicate."); return; }
        var names = Store.LoadPresets().Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var copy = $"{n} copy";
        for (int k = 2; names.Contains(copy); k++) copy = $"{n} copy {k}";
        _presets.SelectedItem = null;   // keeps the form, detaches it from the original
        _name.Text = copy;
        _name.Focus();
        Status($"Copied '{n}'. Change what you like, then press Save.");
    }

    void DeletePreset()
    {
        if (_presets.SelectedItem is not string n) return;
        Store.DeletePreset(n);
        RefreshPresets();
        Status($"Deleted theme '{n}'.");
    }

    // ---------- Library ----------

    Control LibraryTab()
    {
        var bar = Row(
            Btn("Upload icons…", () => Upload("icons")),
            Btn("Upload stickers…", () => Upload("stickers")),
            Btn("Open library folder", () => Process.Start(new ProcessStartInfo(Paths.Library) { UseShellExecute = true })),
            Btn("Restore starter pack", () => { var n = Starter.Restore(); RefreshAll(); Status($"Restored {n} file(s)."); }));
        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = "Icons  (taskbar · title bar · Alt-Tab · tray)", FontWeight = FontWeight.SemiBold }, _iconGrid,
                new TextBlock { Text = "Stickers  (float on the terminal window)", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 12, 0, 0) }, _stickerGrid,
                new TextBlock { Foreground = Brushes.Gray, Text = "Formats: PNG, JPEG, SVG, ICO, BMP, GIF, WebP (animated ok), APNG (first frame), Lottie .json/.lottie. Right-click a tile to delete." },
            },
        };
        return new DockPanel { Children = { Dock(bar, Avalonia.Controls.Dock.Top), new ScrollViewer { Content = body, Margin = new Thickness(0, 8, 0, 0) } } };
    }

    void RefreshLibrary()
    {
        Fill(_iconGrid, "icons");
        Fill(_stickerGrid, "stickers");
    }

    void Fill(WrapPanel grid, string kind)
    {
        grid.Children.Clear();
        foreach (var a in Store.ListAssets(kind))
        {
            var tile = new Border
            {
                Width = 76, Height = 76, Margin = new Thickness(4), Padding = new Thickness(6), CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(24, 128, 128, 128)),
                Child = new Image { Source = Thumb(a, 128) },
            };
            ToolTip.SetTip(tile, Path.GetFileNameWithoutExtension(a));
            var del = new MenuItem { Header = $"Delete {Path.GetFileName(a)}" };
            del.Click += (_, _) => { File.Delete(Paths.Resolve(a)); RefreshAll(); };
            tile.ContextMenu = new ContextMenu { ItemsSource = new[] { del } };
            grid.Children.Add(tile);
        }
    }

    async void Upload(string kind)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = $"Add {kind}", AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType("Images") { Patterns = Paths.ImageExts.Select(e => "*" + e).ToList() }],
        });
        int n = 0;
        foreach (var f in files)
        {
            if (f.TryGetLocalPath() is not { } path) continue;
            try { Store.Import(kind, path); n++; }
            catch (Exception ex) { Status(ex.Message); }
        }
        RefreshAll();
        if (n > 0) Status($"Added {n} {kind}.");
    }

    // ---------- Settings ----------

    Control SettingsTab()
    {
        var s = Store.LoadSettings();
        _defSize.Value = s.DefaultStickerSize; _inset.Value = s.StickerInset; _perTray.IsChecked = s.PerShellTrayIcons;
        return new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Field("Default sticker size (px)", _defSize),
                Field("Sticker distance from edge (px)", _inset),
                _perTray,
                Btn("Save settings", () =>
                {
                    Store.SaveSettings(new Settings { DefaultStickerSize = (int)(_defSize.Value ?? 96), StickerInset = (int)(_inset.Value ?? 28), PerShellTrayIcons = _perTray.IsChecked == true });
                    App.Manager.ReloadSettings();
                    Status("Settings saved.");
                }),
                new TextBlock { Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Text = $"Data folder: {Paths.DataDir}\nLog: {Paths.LogFile}" },
            },
        };
    }

    // ---------- helpers ----------

    void RefreshAll() { RefreshShells(); RefreshPresets(); RefreshLibrary(); }

    void Status(string s) => _status.Text = s;

    const string None = "(none)";

    // Items are plain strings; the template builds visuals (a Control item can't sit in both list and selection box).
    static readonly Avalonia.Controls.Templates.FuncDataTemplate<string> AssetTemplate = new((a, _) =>
        new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            Children =
            {
                new Image { Width = 24, Height = 24, Source = a == None ? null : Thumb(a, 48) },
                new TextBlock { Text = a, VerticalAlignment = VerticalAlignment.Center },
            },
        });

    static List<string> AssetItems(string kind) =>
        [None, .. Store.ListAssets(kind), .. Store.ListAssets(kind == "icons" ? "stickers" : "icons")];

    static void SelectAsset(ComboBox box, string? a) => box.SelectedItem = a ?? None;

    static string? SelectedAsset(ComboBox box) => box.SelectedItem is string s && s != None ? s : null;

    static IImage? Thumb(string? asset, int px)
    {
        if (asset == null) return null;
        var path = Paths.Resolve(asset);
        return File.Exists(path) ? Images.Thumb(path, px) : null;
    }

    static Control Field(string label, Control c) =>
        new StackPanel { Spacing = 2, Children = { new TextBlock { Text = label, Foreground = Brushes.Gray, FontSize = 12 }, c } };

    static StackPanel Row(params Control[] cs)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 6) };
        foreach (var c in cs) p.Children.Add(c);
        return p;
    }

    static readonly FontFamily Mono = new("Cascadia Mono,Consolas,Menlo,monospace");

    static string Quote(string n) => n.Any(c => char.IsWhiteSpace(c) || c is '"' or '\'' or '&' or ';' or '|') ? $"\"{n.Replace("\"", "")}\"" : n;
    static string TerminalCmd(string? theme) => string.IsNullOrWhiteSpace(theme) ? "" : $"termid preset {Quote(theme)}";
    static string ClaudeCmd(string? theme) => string.IsNullOrWhiteSpace(theme) ? "" : $"! termid preset {Quote(theme)}";

    Button CopyBtn(string text, Func<string> cmd) => Btn(text, async () =>
    {
        var c = cmd();
        if (c == "") { Status("Pick or name a theme first."); return; }
        if (Clipboard != null) await Clipboard.SetTextAsync(c);
        Status($"Copied:  {c}");
    });

    static Button Btn(string text, Action a)
    {
        var b = new Button { Content = text };
        b.Click += (_, _) => a();
        return b;
    }

    static Control Dock(Control c, Dock d) { DockPanel.SetDock(c, d); return c; }
}
