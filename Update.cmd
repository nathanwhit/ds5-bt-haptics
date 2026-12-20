@echo off
setlocal
cd /d "%~dp0" || exit /b 1
(
  powershell.exe -NoProfile -File ".\Update.ps1"
  if errorlevel 1 (
    echo Update failed. See the message above.
    pause
    exit /b 1
  )
  exit /b 0
)
