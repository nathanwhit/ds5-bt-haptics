$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Run this script on Windows.' }

$exe = Join-Path $PSScriptRoot 'out\DualSenseTray.exe'
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) {
    & "$PSScriptRoot\Build.ps1"
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Tray build output missing.' }
}

$programs = [Environment]::GetFolderPath([Environment+SpecialFolder]::Programs)
if (!$programs) { throw 'Could not locate your Start menu Programs folder.' }
$link = Join-Path $programs 'DualSense Tray.lnk'
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($link)
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = Split-Path -Parent $exe
$shortcut.Arguments = ''
$shortcut.IconLocation = "$exe,0"
$shortcut.Description = 'DualSense wireless haptics and DS4Windows switching'
$shortcut.Save()
if (!(Test-Path -LiteralPath $link) -or $shell.CreateShortcut($link).TargetPath -ne $exe) {
    throw 'Could not verify the saved shortcut.'
}
Write-Host "Shortcut saved to $link"
