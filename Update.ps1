$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Run Update.cmd on Windows.' }
Push-Location $PSScriptRoot
$stage = Join-Path $PSScriptRoot ('.tray-build-' + [guid]::NewGuid())
$out = Join-Path $PSScriptRoot 'out'
$exe = Join-Path $out 'DualSenseTray.exe'
$previous = Join-Path $stage 'previous'
$restart = $false
try {
    $branch = git branch --show-current
    if ($LASTEXITCODE -ne 0 -or $branch -ne 'main') { throw 'Switch to main before updating.' }
    $changes = git status --porcelain
    if ($LASTEXITCODE -ne 0 -or $changes) { throw 'Check git status and save local changes before updating.' }
    git pull --ff-only origin main
    if ($LASTEXITCODE -ne 0) { throw 'Pull failed. The running app was left alone.' }

    $next = Join-Path $stage 'next'
    & "$PSScriptRoot\Build.ps1" -OutputFolder $next
    if (!(Test-Path (Join-Path $next 'DualSenseTray.exe'))) { throw 'Build output missing.' }

    $running = Get-Process -Name DualSenseTray -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -eq $exe } | Select-Object -First 1
    if ($running) {
        try { $signal = [Threading.EventWaitHandle]::OpenExisting('Local\DualSenseLocalTray.Update') }
        catch { throw 'Exit the older tray from its menu, then run Update.cmd again.' }
        try { [void]$signal.Set() } finally { $signal.Dispose() }
        if (!$running.WaitForExit(15000)) { throw 'Tray still busy. Close it and retry.' }
        $restart = $true
    }
    [void][IO.Directory]::CreateDirectory($out)
    [void][IO.Directory]::CreateDirectory($previous)
    $installed = @()
    try {
        foreach ($item in Get-ChildItem -LiteralPath $next -File) {
            $target = Join-Path $out $item.Name
            if (Test-Path -LiteralPath $target) {
                Move-Item -LiteralPath $target -Destination $previous
            }
            Move-Item -LiteralPath $item.FullName -Destination $target
            $installed += $target
        }
        Start-Process -FilePath $exe -WorkingDirectory $out
        $restart = $false
    } catch {
        foreach ($target in $installed) { Remove-Item -LiteralPath $target }
        foreach ($old in Get-ChildItem -LiteralPath $previous -File) {
            Move-Item -LiteralPath $old.FullName -Destination $out
        }
        Remove-Item -LiteralPath $previous
        throw
    }
    Remove-Item -LiteralPath $previous -Recurse -Force
} finally {
    Pop-Location
    if ((Test-Path $stage) -and !(Test-Path $previous)) { Remove-Item -LiteralPath $stage -Recurse -Force }
    if ($restart -and (Test-Path $exe)) { Start-Process -FilePath $exe -WorkingDirectory $out }
}
