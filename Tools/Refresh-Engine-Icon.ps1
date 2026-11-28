# Refreshes the Infinity Engine icon on the Desktop, window and taskbar after a rebuild.
# Run from anywhere:  powershell -ExecutionPolicy Bypass -File Tools\Refresh-Engine-Icon.ps1
#
# Windows caches shell and taskbar icons by path and AppUserModelID. A rebuilt executable can therefore
# keep showing the previous icon even though the .ico embedded in it is new. This script recreates the
# Desktop shortcut, asks Explorer to refresh its icon cache, and can optionally restart Explorer.

param(
    [string]$ExePath = "",
    [switch]$RestartExplorer
)

$ErrorActionPreference = "Stop"

& (Join-Path $PSScriptRoot "Create-Desktop-Shortcut.ps1") -ExePath $ExePath

if ($RestartExplorer) {
    Write-Host "Restarting Explorer to clear the taskbar icon cache..."
    Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 800
    Start-Process explorer.exe
}

Write-Host ""
Write-Host "Icon refresh complete."
Write-Host "If a pinned taskbar button still shows the old icon, unpin it and pin the rebuilt editor again."
