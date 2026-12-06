# TermIdentity

Gives each terminal its own icon, sticker and tab tag, so you can tell ten PowerShell windows apart.

- Icon on the taskbar button, title bar, Alt-Tab and a tray icon per shell
- Sticker: a click-through image pinned to a corner of the window that moves with it
- Tab tag: emoji + name in the tab title. Windows Terminal tabs swap icon and sticker when you switch tabs
- Library: 50 starter icons, 32 starter stickers, plus your own PNG, JPEG, SVG, GIF, WebP, APNG, Lottie
- Presets: save a look once, apply it with one command

Status: Windows MVP works. Mac code is a stub (see `src/TermIdentity.App/Platform/MacPlatform.cs`).

## Install (Windows)

Needs the .NET 8 SDK.

```powershell
.\tools\install.ps1                    # app + termid + PowerShell module, adds to user PATH
.\tools\install.ps1 -StartWithWindows  # also start at sign-in
```

## Use

```powershell
Set-Identity -Preset API
Set-Identity -Name Logs -Emoji "📜" -Icon dot-blue -Sticker frog-calm -Corner TopRight -Size 128
Set-Identity -Name Mine -Icon C:\pics\me.png     # any file is copied into the library
Clear-Identity
Show-TermIdentity                                # open the app window
```

bash / zsh: `source termid.sh`, then `termid preset API`. cmd: `termid preset API`.

## Layout

| Path | What |
|---|---|
| `src/TermIdentity.App` | Avalonia tray app: window tracking, icons, stickers, UI, pipe server |
| `src/TermIdentity.Core` | Presets, library, settings, pipe protocol |
| `src/termid` | CLI that every shell calls |
| `shell/` | PowerShell module, bash/zsh and cmd wrappers |
| `assets/starter` | Starter pack, made by `tools/gen_starter.py` |
| `tools/` | install, starter generator, `probe.ps1` dev check |

Full design notes and the to-do list live in the Obsidian vault folder `Powershell Identity Manager`.
