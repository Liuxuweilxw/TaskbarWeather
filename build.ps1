$ErrorActionPreference = 'Stop'

$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $RootDir

$WebView2Version = '1.0.4402.50'
$LibDir = Join-Path $RootDir 'lib\webview2'
$ZipPath = Join-Path $LibDir 'package.zip'
$PkgDir = Join-Path $LibDir 'pkg'
$DistDir = Join-Path $RootDir 'dist'
$DistUiDir = Join-Path $DistDir 'ui'
$SrcDir = Join-Path $RootDir 'src'
$UiDir = Join-Path $RootDir 'ui'
$ManifestPath = Join-Path $RootDir 'app.manifest'
$CscPath = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path $CscPath)) {
    Write-Error "Cannot find C# compiler at $CscPath"
    exit 1
}

# 1. Download and extract Microsoft.Web.WebView2 NuGet package if needed
if (-not (Test-Path $PkgDir)) {
    New-Item -ItemType Directory -Force -Path $LibDir | Out-Null
    $Url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$WebView2Version/microsoft.web.webview2.$WebView2Version.nupkg"
    if (-not (Test-Path $ZipPath)) {
        Write-Host "Downloading Microsoft.Web.WebView2 $WebView2Version..."
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri $Url -OutFile $ZipPath -UseBasicParsing -TimeoutSec 120
    }
    Write-Host "Extracting WebView2 SDK..."
    New-Item -ItemType Directory -Force -Path $PkgDir | Out-Null
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($ZipPath, $PkgDir)
}

# 2. Locate managed DLLs (prefer net462, fallback to net45) and native loader (win-x64)
$TfmCandidates = @('net462', 'net45', 'net46', 'net472')
$ManagedDir = $null
foreach ($tfm in $TfmCandidates) {
    $candidate = Join-Path $PkgDir "lib\$tfm"
    if ((Test-Path (Join-Path $candidate 'Microsoft.Web.WebView2.Core.dll')) -and
        (Test-Path (Join-Path $candidate 'Microsoft.Web.WebView2.WinForms.dll'))) {
        $ManagedDir = $candidate
        break
    }
}

if (-not $ManagedDir) {
    Write-Error "Could not locate net462/net45 WebView2 DLLs inside $PkgDir\lib"
    Get-ChildItem (Join-Path $PkgDir 'lib') -ErrorAction SilentlyContinue | ForEach-Object { Write-Host $_.FullName }
    exit 1
}

$CoreDll = Join-Path $ManagedDir 'Microsoft.Web.WebView2.Core.dll'
$WinFormsDll = Join-Path $ManagedDir 'Microsoft.Web.WebView2.WinForms.dll'
$LoaderDll = Join-Path $PkgDir 'runtimes\win-x64\native\WebView2Loader.dll'

if (-not (Test-Path $LoaderDll)) {
    Write-Error "Could not locate WebView2Loader.dll at $LoaderDll"
    exit 1
}

Write-Host "Using WebView2 managed DLLs from: $ManagedDir"
Write-Host "Using WebView2 native loader: $LoaderDll"

# 3. Prepare dist folder
New-Item -ItemType Directory -Force -Path $DistDir | Out-Null
New-Item -ItemType Directory -Force -Path $DistUiDir | Out-Null

# 4. Collect C# source files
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
    "/reference:$CoreDll",
    "/reference:$WinFormsDll"
) + $SourceFiles

Write-Host "Compiling TaskbarWeather.exe ($($SourceFiles.Count) source files)..."
& $CscPath @CscArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "Compilation failed with exit code $LASTEXITCODE"
    exit 1
}

# 5. Copy runtime DLLs and UI assets to dist
Copy-Item -Force -Path $CoreDll -Destination $DistDir
Copy-Item -Force -Path $WinFormsDll -Destination $DistDir
Copy-Item -Force -Path $LoaderDll -Destination $DistDir

if (Test-Path $UiDir) {
    if (Test-Path $DistUiDir) {
        Remove-Item -Recurse -Force $DistUiDir
    }
    New-Item -ItemType Directory -Force -Path $DistUiDir | Out-Null
    Copy-Item -Recurse -Force -Path (Join-Path $UiDir '*') -Destination $DistUiDir
}

Write-Host "Build succeeded: $OutExe"
exit 0
