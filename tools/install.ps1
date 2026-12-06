<#
.SYNOPSIS
Build and install TermIdentity for the current user (Windows). No admin needed.
  - app + termid  → %LOCALAPPDATA%\Programs\TermIdentity
  - PowerShell module → Documents\WindowsPowerShell\Modules and Documents\PowerShell\Modules
  - adds install folder to user PATH (for termid / termid.cmd in cmd and Git Bash)
  - optional: start with Windows
.EXAMPLE
  .\tools\install.ps1 -StartWithWindows
#>
param(
    [switch]$StartWithWindows,
    [switch]$SelfContained,
    [switch]$AddToProfile
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dest = Join-Path $env:LOCALAPPDATA 'Programs\TermIdentity'

# stop running copy so files can be replaced
$running = Get-Process TermIdentity -ErrorAction SilentlyContinue
if ($running) { $running | Stop-Process -Force; Start-Sleep -Milliseconds 500 }

$sc = if ($SelfContained) { @('--self-contained', 'true', '-r', 'win-x64') } else { @('--self-contained', 'false') }
foreach ($p in 'src\TermIdentity.App', 'src\termid') {
    dotnet publish (Join-Path $root $p) -c Release -o $dest @sc --nologo -v quiet
    if ($LASTEXITCODE) { throw "publish failed: $p" }
}
Copy-Item (Join-Path $root 'shell\termid.cmd') $dest -Force
Copy-Item (Join-Path $root 'shell\termid.sh') $dest -Force

$docs = [Environment]::GetFolderPath('MyDocuments')
foreach ($m in 'WindowsPowerShell\Modules\TermIdentity', 'PowerShell\Modules\TermIdentity') {
    $md = Join-Path $docs $m
    New-Item -ItemType Directory -Force $md | Out-Null
    Copy-Item (Join-Path $root 'shell\TermIdentity\*') $md -Force
}

$userPath = [Environment]::GetEnvironmentVariable('Path', 'User')
if (($userPath -split ';') -notcontains $dest) {
    [Environment]::SetEnvironmentVariable('Path', ($userPath.TrimEnd(';') + ";$dest"), 'User')
    Write-Host "Added $dest to user PATH (open a new terminal)."
}

if ($StartWithWindows) {
    $lnk = Join-Path ([Environment]::GetFolderPath('Startup')) 'TermIdentity.lnk'
    $ws = New-Object -ComObject WScript.Shell
    $s = $ws.CreateShortcut($lnk); $s.TargetPath = Join-Path $dest 'TermIdentity.exe'; $s.WorkingDirectory = $dest; $s.Save()
    Write-Host "Starts with Windows: $lnk"
}

if ($AddToProfile) {
    foreach ($prof in @($PROFILE.CurrentUserAllHosts)) {
        $line = 'Import-Module TermIdentity'
        if (-not (Test-Path $prof) -or -not (Select-String -Path $prof -SimpleMatch $line -Quiet)) {
            New-Item -ItemType File -Force $prof | Out-Null
            Add-Content $prof "`n$line"
            Write-Host "Added '$line' to $prof"
        }
    }
}

Start-Process (Join-Path $dest 'TermIdentity.exe')
Write-Host "Installed to $dest. Try:  Import-Module TermIdentity; Set-Identity -Preset API" -ForegroundColor Green
