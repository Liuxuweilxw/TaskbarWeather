param(
    [switch]$Rebuild
)

$ErrorActionPreference = 'Stop'
$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$ExePath = Join-Path $RootDir 'dist\TaskbarWeather.exe'
$BuildScript = Join-Path $RootDir 'build.ps1'

if ($Rebuild -or -not (Test-Path $ExePath)) {
    & powershell -ExecutionPolicy Bypass -File $BuildScript
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

Start-Process -FilePath $ExePath -WorkingDirectory (Split-Path -Parent $ExePath)
