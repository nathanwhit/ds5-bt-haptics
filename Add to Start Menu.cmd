@echo off
setlocal
cd /d "%~dp0" || exit /b 1
powershell.exe -NoProfile -File ".\StartMenu.ps1"
if errorlevel 1 (
    echo Could not create the Start menu shortcut. See the message above.
    pause
    exit /b 1
)
echo Search for DualSense Tray in the Windows Start menu.
pause
