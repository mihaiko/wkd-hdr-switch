@echo off
rem Double-click wrapper for cleanup.ps1.
rem -ExecutionPolicy Bypass lets the .ps1 run even if the system policy is Restricted.
rem -NoProfile skips loading the user's PowerShell profile (faster, more predictable).

setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "cleanup.ps1" %*
echo.
pause
