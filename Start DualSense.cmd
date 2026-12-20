@echo off
cd /d "%~dp0"
if not exist "out\DualSenseTray.exe" (
    powershell.exe -NoProfile -File ".\Build.ps1"
    if errorlevel 1 (
        echo Build failed. See README.md for manual build instructions.
        pause
        exit /b 1
    )
)
start "" "%~dp0out\DualSenseTray.exe"
