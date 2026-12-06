<#
.SYNOPSIS
Install or update TermIdentity for the current user (Windows). No admin needed.

Works two ways:
  - from a release zip: copies the bundled files (no .NET SDK needed)
  - from the source repo (tools\install.ps1): builds with the .NET 8 SDK first

Installs:
  - app + termid       -> %LOCALAPPDATA%\Programs\TermIdentity
  - PowerShell module  -> Documents\WindowsPowerShell\Modules and Documents\PowerShell\Modules
  - user PATH entry    (for termid / termid.cmd in cmd and Git Bash)
.EXAMPLE
  .\install.ps1
.EXAMPLE
  .\install.ps1 -StartWithWindows
#>
param(
    [switch]$StartWithWindows,
    [switch]$AddToProfile,
    [switch]$SelfContained      # source mode only: bundle the .NET runtime
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$dest = Join-Path $env:LOCALAPPDATA 'Programs\TermIdentity'
$packaged = Test-Path (Join-Path $here 'TermIdentity.exe')

# Stop a running copy so its files can be replaced. A normal quit restores window icons.
$termidOld = Join-Path $dest 'termid.exe'
if (Test-Path $termidOld) { try { & $termidOld quit 2>$null | Out-Null } catch { }; Start-Sleep -Milliseconds 800 }
Get-Process TermIdentity -ErrorAction SilentlyContinue | Stop-Process -Force
New-Item -ItemType Directory -Force $dest | Out-Null
# Start clean. Leftover runtime files from a self-contained (zip) install break a framework-dependent build.
# Presets and images live in %APPDATA%\TermIdentity, not here.
if ((Resolve-Path $here).Path.TrimEnd('\') -ne (Resolve-Path $dest).Path.TrimEnd('\')) {
    Get-ChildItem $dest -Force | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
}

if ($packaged) {
    Write-Host "Installing from package: $here"
    Get-ChildItem $here | Where-Object Name -ne 'shell' | Copy-Item -Destination $dest -Recurse -Force
    $shellSrc = Join-Path $here 'shell'
} else {
    $root = Split-Path $here
    Write-Host "Building from source: $root"
    $sc = if ($SelfContained) { @('--self-contained', 'true', '-r', 'win-x64') } else { @('--self-contained', 'false') }
    foreach ($p in 'src\TermIdentity.App', 'src\termid') {
        dotnet publish (Join-Path $root $p) -c Release -o $dest @sc --nologo -v quiet
        if ($LASTEXITCODE) { throw "Build failed: $p (is the .NET 8 SDK installed?)" }
    }
    Copy-Item (Join-Path $here 'uninstall.ps1') $dest -Force
    $shellSrc = Join-Path $root 'shell'
}
Copy-Item (Join-Path $shellSrc 'termid.cmd'), (Join-Path $shellSrc 'termid.sh') $dest -Force

# PowerShell module for Windows PowerShell 5.1 and PowerShell 7
$docs = [Environment]::GetFolderPath('MyDocuments')
foreach ($m in 'WindowsPowerShell\Modules\TermIdentity', 'PowerShell\Modules\TermIdentity') {
    $md = Join-Path $docs $m
    New-Item -ItemType Directory -Force $md | Out-Null
    Copy-Item (Join-Path $shellSrc 'TermIdentity\*') $md -Force
}

$userPath = [Environment]::GetEnvironmentVariable('Path', 'User')
if (($userPath -split ';') -notcontains $dest) {
    [Environment]::SetEnvironmentVariable('Path', ($userPath.TrimEnd(';') + ";$dest"), 'User')
    Write-Host "Added $dest to your PATH. Open a new terminal to use termid."
}

if ($StartWithWindows) {
    $lnk = Join-Path ([Environment]::GetFolderPath('Startup')) 'TermIdentity.lnk'
    $ws = New-Object -ComObject WScript.Shell
    $s = $ws.CreateShortcut($lnk); $s.TargetPath = Join-Path $dest 'TermIdentity.exe'; $s.WorkingDirectory = $dest; $s.Save()
    Write-Host "TermIdentity will start when you sign in."
}

if ($AddToProfile) {
    $prof = $PROFILE.CurrentUserAllHosts
    if (-not (Test-Path $prof) -or -not (Select-String -Path $prof -SimpleMatch 'Import-Module TermIdentity' -Quiet)) {
        New-Item -ItemType File -Force $prof | Out-Null
        Add-Content $prof "`nImport-Module TermIdentity"
        Write-Host "Added 'Import-Module TermIdentity' to $prof"
    }
}

Start-Process (Join-Path $dest 'TermIdentity.exe')
Write-Host ""
Write-Host "TermIdentity installed to $dest" -ForegroundColor Green
Write-Host "Open a NEW terminal and run:  Set-Identity -Preset API" -ForegroundColor Green
