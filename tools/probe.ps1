<#
.SYNOPSIS
Dev check: lists tagged windows, their current icon handles and visible sticker windows, and saves a screenshot.
.EXAMPLE
  .\tools\probe.ps1 -Shot C:\temp\shot.png
#>
param([string]$Shot)
Add-Type -Namespace TI -Name W -MemberDefinition @'
[DllImport("user32.dll")] public static extern System.IntPtr SendMessage(System.IntPtr h, int m, System.IntPtr w, System.IntPtr l);
[DllImport("user32.dll")] public static extern bool GetWindowRect(System.IntPtr h, out RECT r);
[DllImport("user32.dll")] public static extern System.IntPtr GetWindow(System.IntPtr h, uint cmd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(System.IntPtr h);
public struct RECT { public int L, T, R, B; }
'@
$termid = Join-Path (Split-Path $PSScriptRoot) 'artifacts\win\termid.exe'
"--- termid list"; & $termid list
"--- sticker windows (TermIdentity process)"
$app = Get-Process TermIdentity -ErrorAction SilentlyContinue
if ($app) {
    Add-Type -AssemblyName UIAutomationClient
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $app.Id)
    [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $cond) | ForEach-Object {
        $h = [IntPtr]$_.Current.NativeWindowHandle; $r = New-Object TI.W+RECT; [void][TI.W]::GetWindowRect($h, [ref]$r)
        $owner = [TI.W]::GetWindow($h, 4)
        "hwnd=$h visible=$([TI.W]::IsWindowVisible($h)) rect=($($r.L),$($r.T))-($($r.R),$($r.B)) owner=$owner"
    }
}
if ($Shot) {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $b = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Left, $b.Top, 0, 0, $bmp.Size)
    $bmp.Save($Shot); "screenshot: $Shot"
}
