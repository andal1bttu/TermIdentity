# TermIdentity PowerShell module: thin wrapper over termid.exe. Works in Windows PowerShell 5.1 and PowerShell 7.

$script:Tag = $null

function Get-TermIdExe {
    $candidates = @()
    if ($env:TERMIDENTITY_HOME) { $candidates += Join-Path $env:TERMIDENTITY_HOME 'termid.exe'; $candidates += Join-Path $env:TERMIDENTITY_HOME 'termid' }
    if ($env:LOCALAPPDATA) { $candidates += Join-Path $env:LOCALAPPDATA 'Programs\TermIdentity\termid.exe' }
    $candidates += '/Applications/TermIdentity.app/Contents/MacOS/termid'
    foreach ($c in $candidates) { if (Test-Path $c) { return $c } }
    $cmd = Get-Command termid -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($cmd) { return $cmd.Source }
    throw "termid not found. Run tools\install.ps1 or set `$env:TERMIDENTITY_HOME."
}

function Invoke-TermId {
    param([string[]]$ArgList)
    $exe = Get-TermIdExe
    $old = [Console]::OutputEncoding
    try {
        [Console]::OutputEncoding = [Text.Encoding]::UTF8   # emoji survive in 5.1
        $out = & $exe @ArgList 2>&1
        [pscustomobject]@{ Ok = ($LASTEXITCODE -eq 0); Output = ($out | ForEach-Object { "$_" }) }
    } finally { [Console]::OutputEncoding = $old }
}

function Get-LibraryDir {
    if ($IsMacOS) { Join-Path $HOME 'Library/Application Support/TermIdentity/library' }
    else { Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'TermIdentity\library' }
}

# Keep the tab/window title tag after prompts or tools (oh-my-posh, starship) overwrite it.
function Enable-TitleKeeper {
    if ($global:__TermIdentityPromptWrapped) { return }
    $global:__TermIdentityOriginalPrompt = $function:global:prompt
    $function:global:prompt = {
        $t = $global:__TermIdentityTag
        $result = & $global:__TermIdentityOriginalPrompt
        if ($t -and $Host.UI.RawUI.WindowTitle -ne $t) { $Host.UI.RawUI.WindowTitle = $t }
        $result
    }
    $global:__TermIdentityPromptWrapped = $true
}

function Set-Identity {
    <#
    .SYNOPSIS
    Give this terminal an icon (taskbar, title bar, Alt-Tab, tray), a sticker and a tab-title tag.
    .EXAMPLE
    Set-Identity -Preset API
    .EXAMPLE
    Set-Identity -Name "Logs" -Emoji "📜" -Icon dot-blue -Sticker frog-calm -Corner TopRight -Size 128
    .EXAMPLE
    Set-Identity -Name "Mine" -Icon C:\pics\me.png      # files are copied into the library
    #>
    [CmdletBinding()]
    param(
        [Parameter(Position = 0)][Alias('Theme')][string]$Preset,
        [string]$Name,
        [string]$Icon,
        [string]$Sticker,
        [string]$Emoji,
        [ValidateSet('TopLeft', 'TopRight', 'BottomLeft', 'BottomRight')][string]$Corner,
        [ValidateRange(16, 1024)][int]$Size,
        [ValidateRange(0.05, 1.0)][double]$Opacity
    )
    $a = @('set', '--pid', "$PID")
    if ($Preset) { $a += '--preset', $Preset }
    if ($Name) { $a += '--name', $Name }
    if ($PSBoundParameters.ContainsKey('Icon')) { $a += '--icon', $(if ($Icon) { $Icon } else { 'none' }) }
    if ($PSBoundParameters.ContainsKey('Sticker')) { $a += '--sticker', $(if ($Sticker) { $Sticker } else { 'none' }) }
    if ($PSBoundParameters.ContainsKey('Emoji')) { $a += '--emoji', $Emoji }
    if ($Corner) { $a += '--corner', $Corner }
    if ($Size) { $a += '--size', "$Size" }
    if ($PSBoundParameters.ContainsKey('Opacity')) { $a += '--opacity', $Opacity.ToString([Globalization.CultureInfo]::InvariantCulture) }

    $r = Invoke-TermId $a
    if (-not $r.Ok) { Write-Error ($r.Output -join "`n"); return }
    $tag = (Invoke-TermId @('get', '--pid', "$PID")).Output | Select-Object -First 1
    if ($tag) {
        $global:__TermIdentityTag = $tag
        $Host.UI.RawUI.WindowTitle = $tag
        Enable-TitleKeeper
    }
    $r.Output | Where-Object { $_ } | Write-Host -ForegroundColor DarkCyan
}

function Clear-Identity {
    [CmdletBinding()] param()
    $r = Invoke-TermId @('clear', '--pid', "$PID")
    $global:__TermIdentityTag = $null
    $r.Output | Write-Host -ForegroundColor DarkGray
}

function Get-Identity {
    [CmdletBinding()] param()
    (Invoke-TermId @('list')).Output
}

function Save-IdentityPreset {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory, Position = 0)][string]$Name,
        [string]$Icon, [string]$Sticker, [string]$Emoji,
        [ValidateSet('TopLeft', 'TopRight', 'BottomLeft', 'BottomRight')][string]$Corner,
        [ValidateRange(16, 1024)][int]$Size,
        [ValidateRange(0.05, 1.0)][double]$Opacity
    )
    $a = @('save', $Name)
    if ($Icon) { $a += '--icon', $Icon }
    if ($Sticker) { $a += '--sticker', $Sticker }
    if ($PSBoundParameters.ContainsKey('Emoji')) { $a += '--emoji', $Emoji }
    if ($Corner) { $a += '--corner', $Corner }
    if ($Size) { $a += '--size', "$Size" }
    if ($PSBoundParameters.ContainsKey('Opacity')) { $a += '--opacity', $Opacity.ToString([Globalization.CultureInfo]::InvariantCulture) }
    (Invoke-TermId $a).Output
}

function Get-IdentityPreset { (Invoke-TermId @('presets')).Output }

function Get-IdentityAsset {
    param([ValidateSet('icons', 'stickers')][string]$Kind = 'icons')
    (Invoke-TermId @('assets', $Kind)).Output
}

function Import-IdentityAsset {
    param([Parameter(Mandatory)][ValidateSet('icons', 'stickers')][string]$Kind,
          [Parameter(Mandatory, ValueFromPipeline)][string]$Path)
    process { (Invoke-TermId @('import', $Kind, (Resolve-Path $Path).Path)).Output }
}

function Start-TermIdentity { (Invoke-TermId @('app')).Output }
function Show-TermIdentity { (Invoke-TermId @('ui')).Output }
function Stop-TermIdentity { (Invoke-TermId @('quit')).Output }

# ---- tab completion ----
$assetCompleter = {
    param($cmd, $param, $word)
    $kind = if ($param -eq 'Icon') { 'icons' } else { 'stickers' }
    $dir = Join-Path (Get-LibraryDir) $kind
    if (Test-Path $dir) {
        Get-ChildItem $dir -File | Where-Object BaseName -like "$word*" |
            ForEach-Object { [Management.Automation.CompletionResult]::new($_.BaseName) }
    }
}
$presetCompleter = {
    param($cmd, $param, $word)
    $file = Join-Path (Split-Path (Get-LibraryDir)) 'presets.json'
    if (Test-Path $file) {
        (Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json) | ForEach-Object { $_.name } | Where-Object { $_ -like "$word*" } |
            ForEach-Object { $q = if ($_ -match '\s') { "'$_'" } else { $_ }; [Management.Automation.CompletionResult]::new($q, $_, 'ParameterValue', $_) }
    }
}
foreach ($c in 'Set-Identity', 'Save-IdentityPreset') {
    Register-ArgumentCompleter -CommandName $c -ParameterName Icon -ScriptBlock $assetCompleter
    Register-ArgumentCompleter -CommandName $c -ParameterName Sticker -ScriptBlock $assetCompleter
}
Register-ArgumentCompleter -CommandName Set-Identity -ParameterName Preset -ScriptBlock $presetCompleter

Set-Alias -Name sid -Value Set-Identity
Export-ModuleMember -Function Set-Identity, Clear-Identity, Get-Identity, Save-IdentityPreset, Get-IdentityPreset,
    Get-IdentityAsset, Import-IdentityAsset, Start-TermIdentity, Show-TermIdentity, Stop-TermIdentity -Alias sid
