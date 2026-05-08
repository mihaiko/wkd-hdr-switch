# WKD HDR Switch full cleanup. Removes:
#   - Running WkdHdrSwitch process (if any)
#   - Autostart registry entry  HKCU\Software\Microsoft\Windows\CurrentVersion\Run\WkdHdrSwitch
#   - Settings folder           %LOCALAPPDATA%\WkdHdrSwitch (settings.json, logs, marker)
#
# Does NOT remove the WkdHdrSwitch.exe itself - delete that by hand if you don't
# want to keep the app installed.
#
# Usage:
#   .\cleanup.ps1            # interactive (asks before doing anything)
#   .\cleanup.ps1 -Force     # no prompt

param([switch]$Force)

$ErrorActionPreference = 'Stop'

$runKey   = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$valueName = 'WkdHdrSwitch'
$dataDir  = Join-Path $env:LOCALAPPDATA 'WkdHdrSwitch'

Write-Host ''
Write-Host 'WKD HDR Switch cleanup' -ForegroundColor Cyan
Write-Host ''
Write-Host 'This will remove:'
Write-Host "  - Running WkdHdrSwitch.exe process (if any)"
Write-Host "  - Autostart registry value:  $runKey\$valueName"
Write-Host "  - Settings + log folder:     $dataDir"
Write-Host ''
Write-Host 'It will NOT delete the EXE - remove that manually if no longer wanted.' -ForegroundColor Yellow
Write-Host ''

if (-not $Force) {
    $reply = Read-Host 'Proceed? (y/N)'
    if ($reply -ne 'y' -and $reply -ne 'Y') {
        Write-Host 'Cancelled.' -ForegroundColor DarkGray
        exit 1
    }
    Write-Host ''
}

$procs = Get-Process -Name WkdHdrSwitch -ErrorAction SilentlyContinue
if ($procs) {
    Write-Host "Stopping $($procs.Count) running WkdHdrSwitch process(es)..."
    foreach ($p in $procs) {
        try { Stop-Process -Id $p.Id -Force -ErrorAction Stop } catch { Write-Host "  failed pid=$($p.Id): $_" -ForegroundColor Red }
    }
    Start-Sleep -Milliseconds 500
} else {
    Write-Host 'No running WkdHdrSwitch process.' -ForegroundColor DarkGray
}

$existing = Get-ItemProperty -Path $runKey -Name $valueName -ErrorAction SilentlyContinue
if ($existing) {
    try {
        Remove-ItemProperty -Path $runKey -Name $valueName -Force -ErrorAction Stop
        Write-Host "Removed autostart entry."
    } catch {
        Write-Host "Failed to remove autostart entry: $_" -ForegroundColor Red
    }
} else {
    Write-Host 'No autostart entry present.' -ForegroundColor DarkGray
}

if (Test-Path $dataDir) {
    try {
        Remove-Item -Path $dataDir -Recurse -Force -ErrorAction Stop
        Write-Host "Removed $dataDir."
    } catch {
        Write-Host "Failed to remove $dataDir : $_" -ForegroundColor Red
        Write-Host '  (some files may be locked, try again in a few seconds)' -ForegroundColor DarkYellow
    }
} else {
    Write-Host 'No settings folder present.' -ForegroundColor DarkGray
}

Write-Host ''
Write-Host 'Done.' -ForegroundColor Green
