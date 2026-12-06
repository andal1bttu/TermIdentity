<#
.SYNOPSIS
Remove TermIdentity for the current user. Keeps your presets and images unless -RemoveData is given.
.EXAMPLE
  & "$env:LOCALAPPDATA\Programs\TermIdentity\uninstall.ps1"
.EXAMPLE
  & "$env:LOCALAPPDATA\Programs\TermIdentity\uninstall.ps1" -RemoveData
#>
param([switch]$RemoveData)
$ErrorActionPreference = 'Continue'
$dest = Join-Path $env:LOCALAPPDATA 'Programs\TermIdentity'

$termid = Join-Path $dest 'termid.exe'
if (Test-Path $termid) { & $termid quit 2>$null | Out-Null; Start-Sleep -Milliseconds 800 }   # restores window icons
Get-Process TermIdentity -ErrorAction SilentlyContinue | Stop-Process -Force

$docs = [Environment]::GetFolderPath('MyDocuments')
foreach ($m in 'WindowsPowerShell\Modules\TermIdentity', 'PowerShell\Modules\TermIdentity') {
    Remove-Item (Join-Path $docs $m) -Recurse -Force -ErrorAction SilentlyContinue
}
Remove-Item (Join-Path ([Environment]::GetFolderPath('Startup')) 'TermIdentity.lnk') -Force -ErrorAction SilentlyContinue

$userPath = [Environment]::GetEnvironmentVariable('Path', 'User')
$kept = ($userPath -split ';') | Where-Object { $_ -and $_ -ne $dest }
[Environment]::SetEnvironmentVariable('Path', ($kept -join ';'), 'User')

if ($RemoveData) { Remove-Item (Join-Path $env:APPDATA 'TermIdentity') -Recurse -Force -ErrorAction SilentlyContinue }

# The script may live inside $dest, so delete that folder after this process exits.
Start-Process cmd.exe -ArgumentList "/c timeout /t 2 >nul & rmdir /s /q `"$dest`"" -WindowStyle Hidden
Write-Host "TermIdentity removed.$(if (-not $RemoveData) { " Your presets and images are still in $env:APPDATA\TermIdentity." })"
