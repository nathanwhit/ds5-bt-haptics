param([string]$OutputFolder = 'out')
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Use Windows x64 with the .NET 8 SDK.' }
Push-Location $PSScriptRoot
try {
    function Publish-LocalProject($project) {
        $lock = Join-Path (Split-Path $project) 'packages.lock.json'
        $locked = Test-Path $lock
        $options = @('restore', $project, '--configfile', 'NuGet.Config', '-p:NuGetAuditMode=all')
        if ($locked) { $options += '--locked-mode' }
        dotnet @options
        if ($LASTEXITCODE -ne 0) {
            if (!$locked -and (Test-Path $lock)) { Remove-Item $lock }
            throw 'Restore failed.'
        }
        dotnet publish $project -c Release --no-restore -o $OutputFolder
        if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    }
    Publish-LocalProject DS5BtHaptics/DS5BtHaptics.csproj
    $cli = Join-Path $OutputFolder 'ds5-bt-haptics.exe'
    & $cli selftest
    if ($LASTEXITCODE -ne 0) { throw 'Self-test failed.' }
    Publish-LocalProject tray/Tray.csproj
    Get-FileHash (Join-Path $OutputFolder 'DualSenseTray.exe')
    Get-FileHash $cli
} finally { Pop-Location }
