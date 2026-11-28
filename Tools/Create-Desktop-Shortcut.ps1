# Creates a Desktop shortcut to the Infinity Engine editor with the Infinity Engine icon.
# Run from anywhere:  powershell -ExecutionPolicy Bypass -File Tools\Create-Desktop-Shortcut.ps1

param([string]$ExePath = "")

$root = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($ExePath)) {
    $candidate = Get-ChildItem -Path (Join-Path $root "Build\Editor") -Filter *.exe -File -Recurse -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($null -eq $candidate) {
        throw "Build the editor first, then run this script again."
    }
    $ExePath = $candidate.FullName
}

$ExePath = (Resolve-Path $ExePath).Path
$icon = Join-Path $root "Prowl.Editor\Resources\Branding\InfinityEngine.ico"
$desktop = [Environment]::GetFolderPath("Desktop")
$link = Join-Path $desktop "Infinity Engine.lnk"

# Remove the previous shortcut first. Windows otherwise keeps the old icon cached for the same .lnk path.
if (Test-Path $link) { Remove-Item $link -Force }

$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($link)
$shortcut.TargetPath = $ExePath
$shortcut.WorkingDirectory = Split-Path -Parent $ExePath
$shortcut.IconLocation = "$icon,0"
$shortcut.Description = "Infinity Engine"
$shortcut.Save()

# The PNG master is also placed on the Desktop, so the mark is available for docs and store pages.
$png = Join-Path $root "Prowl.Editor\Resources\Branding\InfinityEngine.png"
if (Test-Path $png) { Copy-Item $png (Join-Path $desktop "Infinity Engine.png") -Force }

# Ask Explorer to drop its icon cache for this shell change. Without this, a rebuilt executable can keep
# showing the previous icon until Explorer restarts.
try { ie4uinit.exe -show } catch { }
try {
    Add-Type -Namespace Win32 -Name Shell -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("shell32.dll")]
public static extern void SHChangeNotify(int eventId, int flags, System.IntPtr item1, System.IntPtr item2);
'@
    [Win32.Shell]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
} catch { }

Write-Host "Created $link"
