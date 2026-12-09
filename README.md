<p align="center">
  <img src="assets/logo/ShellID_Logo.png" alt="TermIdentity logo" width="160">
</p>

<h1 align="center">TermIdentity</h1>

<p align="center">Give every terminal window its own icon, sticker and tab name, so you can tell them apart at a glance.</p>

<p align="center">
  <img src="docs/images/terminal-sticker.png" alt="A PowerShell window with a rocket icon, the tab title '🚀 API' and a cat sticker in the corner" width="640">
</p>

When ten PowerShell windows are open, they all look the same. TermIdentity tags each one:

| Where | What you see |
|---|---|
| Taskbar button | The icon you picked, on its own button |
| Title bar and Alt-Tab | The same icon |
| System tray | One tray icon per tagged shell. Click it to jump to that terminal |
| Window or tab title | An emoji and a name, such as `🚀 API` |
| Inside the window | A sticker pinned to a corner. It follows the window and lets clicks pass through |

In Windows Terminal, the icon and sticker follow whichever tab is in front. It also works in a terminal where Claude Code is already running ([Inside Claude Code](#inside-claude-code)).

> **Platform:** Windows 10 and 11. Mac support is planned but not built yet.

---

## Contents
- [Install](#install)
- [Quick start](#quick-start)
- [Inside Claude Code](#inside-claude-code)
- [PowerShell commands](#powershell-commands)
- [bash, zsh, Git Bash and cmd](#bash-zsh-git-bash-and-cmd)
- [The app window](#the-app-window)
- [Themes](#themes)
- [Your own icons and stickers](#your-own-icons-and-stickers)
- [Make a terminal tag itself on open](#make-a-terminal-tag-itself-on-open)
- [Troubleshooting](#troubleshooting)
- [Uninstall](#uninstall)
- [Build from source](#build-from-source)
- [How it works](#how-it-works)

---

## Install

1. Open the [latest release](../../releases/latest) and download `TermIdentity-<version>-win-x64.zip`.
2. Right-click the zip, choose **Properties**, tick **Unblock** if you see it, then press **OK**. This stops Windows from blocking the scripts inside.
3. Extract the zip to any folder.
4. In that folder, right-click `install.ps1` and choose **Run with PowerShell**. Or run:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\install.ps1
   ```
5. Open a **new** terminal window. The installer added TermIdentity to your PATH, and only new windows see that.

The zip includes the .NET runtime, so you do not need to install .NET. You do not need admin rights.

| Option | Effect |
|---|---|
| `.\install.ps1 -StartWithWindows` | Also start TermIdentity when you sign in |
| `.\install.ps1 -AddToProfile` | Also add `Import-Module TermIdentity` to your PowerShell profile (not needed, the module loads on first use) |

The installer puts:
- the app and the `termid` command in `%LOCALAPPDATA%\Programs\TermIdentity`
- the PowerShell module in `Documents\WindowsPowerShell\Modules` and `Documents\PowerShell\Modules`
- your themes and images (created on first run) in `%APPDATA%\TermIdentity`

> **Windows SmartScreen:** the app is not code-signed yet. If Windows shows "Windows protected your PC", choose **More info**, then **Run anyway**.

> **Updating:** download the new zip and run its `install.ps1`. Your themes and images stay.

---

## Quick start

In a new PowerShell window:

```powershell
Set-Identity -Preset API
```

The window now shows a rocket on its taskbar button, `🚀 API` in its title and a cat sticker in the bottom-right corner. Open a second window and try another theme:

```powershell
Set-Identity -Preset Git
```

Five themes come built in: **API**, **Database**, **Build**, **Git** and **Prod**. Make your own in the app (see [Themes](#themes)).

**Rather not type?** Open the app from its tray icon, pick a theme, and press **Copy for terminal** or **Copy for Claude Code**. Paste the copied line and press Enter.

To remove the identity from a window:

```powershell
Clear-Identity
```

The TermIdentity app starts by itself the first time you run a command. It sits in the system tray.

> **Do not see the tray icons?** Windows 11 hides new tray icons behind the `^` arrow. Open **Settings > Personalization > Taskbar > Other system tray icons** and turn on **TermIdentity**.

---

## Inside Claude Code

Claude Code takes over the terminal it runs in, so you cannot type `Set-Identity` there. Use the `!` prefix instead. It runs one shell command from the Claude Code prompt:

```text
! termid preset API
```

Or press **Copy for Claude Code** in the app and paste.

| What | How |
|---|---|
| Tag the terminal that runs Claude Code | `! termid preset <theme>` |
| One-off look | `! termid set --name Review --icon beaker --sticker robot-calm` |
| Remove it | `! termid clear` |

How this differs from a normal shell:
- The identity belongs to the Claude Code session. It goes away when you quit Claude Code, and the shell you started Claude from stays untagged.
- Claude Code writes its own tab title (a spinner and the topic), so the tab does not show `🚀 API`. The icon, sticker and tray icon still follow that tab in Windows Terminal.
- Moving between tabs needs nothing extra. Plain shell tabs use `Set-Identity` or `termid`. Claude Code tabs use `! termid`. Each tab keeps its own look.

---

## PowerShell commands

Works in Windows PowerShell 5.1 and PowerShell 7.

| Command | What it does |
|---|---|
| `Set-Identity -Preset <name>` | Apply a saved theme to this window (`-Theme` works too) |
| `Set-Identity -Name <text> -Icon <icon> -Sticker <sticker>` | Make a one-off identity |
| `Clear-Identity` | Remove this window's identity |
| `Get-Identity` | List all tagged shells |
| `Save-IdentityPreset <name> ...` | Save a theme (same options as `Set-Identity`) |
| `Get-IdentityPreset` | List themes |
| `Get-IdentityAsset icons` or `stickers` | List icon or sticker names |
| `Import-IdentityAsset icons <file>` | Add a file to the library |
| `Show-TermIdentity` | Open the app window |
| `Start-TermIdentity` / `Stop-TermIdentity` | Start or stop the background app |

`sid` is a short alias for `Set-Identity`. Press **Tab** after `-Icon`, `-Sticker` or `-Preset` to complete names.

### Set-Identity options

| Option | Values | Default |
|---|---|---|
| `-Preset` | A saved theme name | |
| `-Name` | Text for the title | Current folder name |
| `-Emoji` | Any emoji, shown before the name | none |
| `-Icon` | Library name (`rocket`), library path (`icons/rocket.svg`) or a file path | none |
| `-Sticker` | Same as `-Icon` | none |
| `-Corner` | `TopLeft`, `TopRight`, `BottomLeft`, `BottomRight` | `BottomRight` |
| `-Size` | Sticker size in pixels, 16 to 1024 | 96 |
| `-Opacity` | 0.05 to 1 | 1 |

Options you add after `-Preset` change only this window, not the saved theme.

### Examples

```powershell
# Theme, but with a bigger sticker in another corner
Set-Identity -Preset Build -Corner TopRight -Size 160

# A one-off look
Set-Identity -Name Logs -Emoji "📜" -Icon dot-blue -Sticker frog-calm

# Your own picture as the icon (copied into the library)
Set-Identity -Name Mine -Icon "C:\Pictures\me.png"

# Save a new theme, then use it
Save-IdentityPreset Docs -Emoji "📚" -Icon beaker -Sticker robot-calm
Set-Identity -Preset Docs
```

---

## bash, zsh, Git Bash and cmd

All shells use the `termid` command underneath.

**Git Bash** (and other bash or zsh on Windows): add this line to `~/.bashrc`, then open a new tab:

```bash
source "$LOCALAPPDATA/Programs/TermIdentity/termid.sh"
```

```bash
termid preset Git
termid set --name Logs --icon dot-blue --sticker frog-calm --corner BottomLeft
termid clear
```

**cmd:**

```bat
termid preset Build
termid set --name Deploy --icon flame --sticker ghost-alert
termid clear
```

**Full `termid` reference:**

```text
termid set [--name N] [--icon I] [--sticker S] [--emoji E] [--corner C] [--size PX] [--opacity 0-1] [--preset P]
termid preset NAME           apply a saved theme (termid theme NAME works too)
termid save NAME [options]   save a theme (does not apply it)
termid clear                 remove identity from this shell
termid list                  list tagged shells
termid presets               list themes
termid assets icons|stickers list the library
termid import icons|stickers FILE
termid app | ui | quit       start the app / open its window / stop it
```

**VS Code terminal:** works with any of the shells above. To see the name on the VS Code terminal tab, add this to your VS Code `settings.json`:

```json
"terminal.integrated.tabs.title": "${sequence}"
```

---

## The app window

Open it from the tray icon, or run `Show-TermIdentity`.

| Tab | Use it to |
|---|---|
| **Shells** | Pick a theme and copy its command (**Copy for terminal**, **Copy for Claude Code**). See tagged shells, jump to one, remove one, or apply a different theme. **Tag a window** lets you tag any open window: pick a theme, press the button, then click the window |
| **Themes** | Make new themes and edit them: name, emoji, icon, sticker, corner, size, opacity. Each theme has its own copy buttons |
| **Library** | Upload icons and stickers, open the library folder, restore the starter pack. Right-click a tile to delete it |
| **Settings** | Default sticker size, sticker distance from the window edge, one tray icon per shell on or off |

<p>
  <img src="docs/images/app-themes.png" alt="Themes tab" width="410">
  <img src="docs/images/app-shells.png" alt="Shells tab with copy buttons" width="410">
</p>

Each tagged shell also gets its own tray icon. Left-click it to jump to that terminal (it also selects the right Windows Terminal tab). Right-click for **Go to this terminal**, **Edit** and **Remove identity**.

---

## Themes

A theme saves a look so you can apply it with one word. The commands call it a preset.

To make a new theme in the app:
1. Open the **Themes** tab.
2. Press **+ New theme** for a blank one, or select a theme and press **Duplicate** to start from it.
3. Set the name, emoji, icon, sticker, corner, size and opacity.
4. Press **Save**.
5. Press **Copy for terminal** or **Copy for Claude Code**, paste the line and press Enter.

**Save** stores the theme under the name in the **Name** box. A new name makes a new theme, so the built-in themes stay as they were. To get rid of a theme, select it and press **Delete**.

| Field | Example |
|---|---|
| Name | `API` |
| Emoji | `🚀` |
| Icon | `icons/rocket.svg` |
| Sticker | `stickers/cat-happy.svg` |
| Corner | `BottomRight` |
| Size | `96` |
| Opacity | `1.0` |

You can also save a theme from a shell with `Save-IdentityPreset` or `termid save`. Themes are stored in `%APPDATA%\TermIdentity\presets.json`.

---

## Your own icons and stickers

Supported files:

| Format | Animated |
|---|---|
| PNG, JPEG, SVG, ICO, BMP | No |
| GIF, WebP | Yes |
| Lottie (`.json`, `.lottie`) | Yes |
| APNG | Shows the first frame for now |

Three ways to add them:
- **Library** tab, then **Upload icons** or **Upload stickers**
- `Import-IdentityAsset stickers "C:\Pictures\dog.gif"`
- Pass a file path straight to `-Icon` or `-Sticker`

Any image works as an icon or a sticker. Square images with a transparent background look best.

**Starter pack:** 50 icons (glyphs, colour dots, numbers, DEV/QA/PRD badges) and 32 stickers (cat, dog, robot, ghost, blob and frog in five moods each, plus an animated GIF and a Lottie heart). List them with `Get-IdentityAsset icons` and `Get-IdentityAsset stickers`.

---

## Make a terminal tag itself on open

In Windows Terminal, open **Settings**, pick a profile, and set its **Command line** to:

```text
powershell.exe -NoExit -Command "Set-Identity -Preset API"
```

Every new tab from that profile now opens with the API look.

---

## Troubleshooting

| Problem | Fix |
|---|---|
| `Set-Identity` or `termid` is not found | Open a new terminal window. Check that `%LOCALAPPDATA%\Programs\TermIdentity` is in your PATH |
| Scripts are blocked when installing | Unblock the zip before extracting, or run `powershell -ExecutionPolicy Bypass -File .\install.ps1` |
| No tray icons | Windows 11 hides them. See the tip in [Quick start](#quick-start) |
| Sticker missing on a Windows Terminal tab | That tab is not in front, or your prompt changed the title. Switch to the tab, or run `Set-Identity` again |
| The taskbar still shows an old icon | The app was closed by force. Close that window, or run `Set-Identity` again. Use `Stop-TermIdentity` to quit cleanly |
| The wrong window got tagged | Shells without their own console window (VS Code, mintty) use the window in front. Run the command with the right window in front, or use **Tag a window** in the app |
| Nothing happens in Claude Code | Put `!` before the command (`! termid preset API`). Without it, Claude reads the line as a message |
| Nothing happens | Run `Start-TermIdentity`, then look at `%APPDATA%\TermIdentity\termidentity.log` |
| Admin PowerShell windows | Not tested yet. Windows may block a normal app from changing an elevated window |

---

## Uninstall

```powershell
& "$env:LOCALAPPDATA\Programs\TermIdentity\uninstall.ps1"              # keeps your presets and images
& "$env:LOCALAPPDATA\Programs\TermIdentity\uninstall.ps1" -RemoveData  # removes them too
```

---

## Build from source

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and Windows.

```powershell
git clone <this repo>
cd TermIdentity
.\tools\install.ps1          # builds and installs for your user
.\tools\package.ps1          # builds the release zip into dist\
python tools\gen_starter.py  # regenerates the starter pack and the app icon (needs Pillow)
```

| Path | Contents |
|---|---|
| `src/TermIdentity.App` | Tray app (Avalonia): window tracking, icons, stickers, UI, pipe server |
| `src/TermIdentity.Core` | Presets, library, settings, pipe messages |
| `src/termid` | Command-line client used by every shell |
| `shell/` | PowerShell module, bash/zsh and cmd wrappers |
| `assets/` | Logo and starter pack |
| `tools/` | Install, uninstall, package, starter-pack generator, test probe |

Working on it with Claude Code? `CLAUDE.md` lists the build steps and the quirks found so far.

---

## How it works

1. Your shell runs `termid`. Because `termid` shares the shell's console, it can find the console window.
2. `termid` sends one JSON message over a local named pipe to the tray app, and starts the app if needed.
3. The app finds the real window. For Windows Terminal that is the owner of the hidden console window.
4. It sets the window icon, gives the window its own taskbar group with that icon, adds a tray icon, and opens a click-through sticker window owned by the terminal window.
5. The shell sets its title to the tag (for example `🚀 API`). Windows Terminal shows the active tab's title as the window title, so the app knows which tab is in front and swaps icon and sticker to match.
6. When the shell exits, the app removes the tray icon and sticker and puts the original icon back.

Inside Claude Code, the command runs in a short-lived shell with no console. `termid` then looks up its parent processes, finds the console of the `claude` process, and tags that session. Claude Code sets its own tab title, so the app remembers the Windows Terminal tab itself (through UI Automation) instead of matching the title.

The app stays light. It listens only to the programs that show a tagged window, so other apps never wake it. It asks Windows Terminal for the selected tab only when a tab switch happens, not on every title change, and that question costs well under a millisecond. Drawing runs on the CPU and slows to one frame a second when nothing moves. Measured on Windows 11 with two Claude Code tabs: about 0.6% of one CPU core and 45 to 90 MB of memory (v0.2.0: about 8% and 140 MB).

Built with .NET 8, [Avalonia](https://avaloniaui.net/), SkiaSharp, Svg.Skia and Skottie.
