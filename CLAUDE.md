# CLAUDE.md: TermIdentity repo

Notes for Claude working in this repo.

## Where the rest lives
- Planning notes, dev logs, user tasks and the full CLAUDE.md: the owner's Obsidian vault at `G:\My Drive\Obsidian\Andalib Master Vault\Vibe Coded Apps\Powershell Identity Manager` (Google Drive). Read its `CLAUDE.md` first when it exists on this PC.
- Never put build output in the vault. This repo sits outside it on purpose (`C:\Dev\TermIdentity`).

## Layout
- `src/TermIdentity.App`: Avalonia tray app. Window tracking, icons, stickers, UI, pipe server.
- `src/TermIdentity.Core`: presets ("themes" in the UI), library, settings, pipe messages.
- `src/termid`: CLI used by every shell.
- `shell/`: PowerShell module, `termid.sh`, `termid.cmd`.
- `tools/`: `install.ps1`, `uninstall.ps1`, `package.ps1`, `gen_starter.py`, `probe.ps1`.

## Build, install, release
```powershell
dotnet build
.\tools\install.ps1      # build + install for this user (wipes %LOCALAPPDATA%\Programs\TermIdentity first)
.\tools\package.ps1      # self-contained zip in dist\
git push                 # push BEFORE the release: gh tags remote main as it is
gh release create v<ver> dist\TermIdentity-<ver>-win-x64.zip --title "TermIdentity <ver>" --notes-file <file>
```
- Version: `Directory.Build.props`.
- Stop the app with `termid quit` (restores icons), not Stop-Process.
- `git push` can crash in msys `sh.exe` (credential helper). Retry.

## Gotchas
- Pins: Avalonia 11.3.23, SkiaSharp 2.88.9, Svg.Skia 4.8.0, SkiaSharp.Skottie 2.88.9. Svg.Skia 4.9+ needs SkiaSharp 3. No `WithInterFont()`.
- ConPTY console window: class `PseudoConsoleWindow`, 0x0. The real window is its root owner.
- Taskbar icon needs a per-window AppUserModelID + RelaunchIconResource.
- Sticker z-order: place right above the owner (`GW_HWNDPREV`) on every move.
- Windows Terminal tabs match by title tag. Claude Code rewrites the title, so for Claude Code sessions the app follows the tab by UIA RuntimeId (`TabId`).
- Claude Code: `termid` sees `CLAUDECODE=1`, attaches to the ancestor console (claude.exe), detaches, restores std handles, tags the claude pid.
- Testing `termid` from inside Claude Code tags the user's own window. Clear it after.
- cmd: `termid` resolves to termid.exe (PATHEXT). A detached `termid __title` sets the title again after cmd restores it.
- Git Bash pid: `/proc/$$/winpid`. PowerShell 5.1: UTF-8 output encoding around `termid`.
- README: no em dashes, no contractions. Screenshots show only our windows.

## Keep it light (v0.3.0, see vault note "Performance")
- WinEvent hooks are per process (`Watch`), never system-wide. A classic console window reports the shell's pid; hook its conhost (`NtQueryInformationProcess` class 49).
- Never call UI Automation on title changes or timers. Tab switches raise `EVENT_OBJECT_FOCUS`/`SELECTION`; only then query, on the `UIA` thread, against the cached tab strip.
- UIA is native COM (`Platform/Uia.cs`), no WPF. Vtable checked: `ConnectionTimeout` reads 2000, `TransactionTimeout` 20000.
- Rendering is Software + RedirectionSurface. `RenderPace` slows Avalonia's timer by reflection (60/4/1 fps). Recheck it after any Avalonia upgrade.
- `Images.Thumb` renders the first frame only. Stickers render at the window's DPI.
- Test beside the user's app: set `TERMIDENTITY_INSTANCE=<name>` for both the app and `termid` (own pipe and mutex).
