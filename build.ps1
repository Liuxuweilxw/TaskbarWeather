$ErrorActionPreference = 'Stop'

$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $RootDir

$DistDir = Join-Path $RootDir 'dist'
$SrcDir = Join-Path $RootDir 'src'
$ManifestPath = Join-Path $RootDir 'app.manifest'
$NetFxDir = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$WpfDir = Join-Path $NetFxDir 'WPF'
$CscPath = Join-Path $NetFxDir 'csc.exe'

if (-not (Test-Path $CscPath)) {
    Write-Error "Cannot find C# compiler at $CscPath"
    exit 1
}

$WindowsBaseDll = Join-Path $WpfDir 'WindowsBase.dll'
$PresentationCoreDll = Join-Path $WpfDir 'PresentationCore.dll'
$PresentationFrameworkDll = Join-Path $WpfDir 'PresentationFramework.dll'
$WindowsFormsIntegrationDll = Join-Path $WpfDir 'WindowsFormsIntegration.dll'
$SystemXamlDll = Join-Path $NetFxDir 'System.Xaml.dll'

foreach ($dll in @($WindowsBaseDll, $PresentationCoreDll, $PresentationFrameworkDll, $WindowsFormsIntegrationDll, $SystemXamlDll)) {
    if (-not (Test-Path $dll)) {
        Write-Error "Cannot find WPF assembly at $dll"
        exit 1
    }
}

# 1. Prepare clean dist folder (remove stale WebView2 DLLs and ui/ folder)
New-Item -ItemType Directory -Force -Path $DistDir | Out-Null
$StaleItems = @(
    (Join-Path $DistDir 'Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $DistDir 'Microsoft.Web.WebView2.WinForms.dll'),
    (Join-Path $DistDir 'WebView2Loader.dll'),
    (Join-Path $DistDir 'ui')
)
foreach ($stale in $StaleItems) {
    if (Test-Path $stale) {
        Remove-Item -Recurse -Force $stale
    }
}

# 2. Collect C# source files
$SourceFiles = Get-ChildItem -Path $SrcDir -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
if (-not $SourceFiles -or $SourceFiles.Count -eq 0) {
    Write-Error "No .cs source files found in $SrcDir"
    exit 1
}

$OutExe = Join-Path $DistDir 'TaskbarWeather.exe'

$CscArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    '/codepage:65001',
    "/win32manifest:$ManifestPath",
    "/out:$OutExe",
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Net.Http.dll',
    '/reference:System.Web.Extensions.dll',
    "/reference:$SystemXamlDll",
    "/reference:$WindowsBaseDll",
    "/reference:$PresentationCoreDll",
    "/reference:$PresentationFrameworkDll",
    "/reference:$WindowsFormsIntegrationDll"
) + $SourceFiles

Write-Host "Compiling TaskbarWeather.exe (Native WPF, $($SourceFiles.Count) source files)..."
& $CscPath @CscArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "Compilation failed with exit code $LASTEXITCODE"
    exit 1
}

Write-Host "Build succeeded: $OutExe"
exit 0
