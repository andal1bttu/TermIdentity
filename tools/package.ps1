<#
.SYNOPSIS
Build the Windows release zip: dist\TermIdentity-<version>-win-x64.zip
Self-contained (bundles .NET), so the target PC needs no .NET install.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.Version
$name = "TermIdentity-$version-win-x64"
$out = Join-Path $root "dist\$name"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue

foreach ($p in 'src\TermIdentity.App', 'src\termid') {
    dotnet publish (Join-Path $root $p) -c Release -r win-x64 --self-contained true -o $out --nologo -v quiet
    if ($LASTEXITCODE) { throw "publish failed: $p" }
}
Get-ChildItem $out -Filter *.pdb | Remove-Item
# Not used at run time: ANGLE (the app draws on the CPU) and the debug symbol reader.
Remove-Item (Join-Path $out 'av_libglesv2.dll'), (Join-Path $out 'Microsoft.DiaSymReader.Native.amd64.dll') -ErrorAction SilentlyContinue
Copy-Item (Join-Path $root 'tools\install.ps1'), (Join-Path $root 'tools\uninstall.ps1') $out
Copy-Item (Join-Path $root 'shell') $out -Recurse
@"
TermIdentity $version for Windows

Install:   right-click install.ps1 > Run with PowerShell
           or:  powershell -ExecutionPolicy Bypass -File .\install.ps1
Then open a NEW terminal and run:  Set-Identity -Preset API

Full guide: see README.md in the GitHub repository.
"@ | Set-Content -Encoding utf8 (Join-Path $out 'READ ME FIRST.txt')

$zip = "$out.zip"
Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive -Path "$out\*" -DestinationPath $zip
"{0}  {1:N1} MB" -f $zip, ((Get-Item $zip).Length / 1MB)
