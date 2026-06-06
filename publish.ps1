<#
.SYNOPSIS
    Build / publish the Pylontech Firmware Updater for one or more platforms.

.DESCRIPTION
    Desktop targets (Windows, Linux, macOS) are published self-contained and single-file,
    so each is one portable executable with the .NET runtime bundled in. Android produces
    an APK; iOS produces an .ipa (requires a Mac + Apple tooling).

.PARAMETER Target
    win | linux | osx | android | ios | desktop | all
      win      -> Windows x64, self-contained single-file .exe
      linux    -> Linux x64,  self-contained single-file
      osx      -> macOS arm64, self-contained single-file
      desktop  -> win + linux + osx
      android  -> APK (monitor-only build)
      ios      -> .ipa  (monitor-only build, needs macOS)
      all      -> every target above

.PARAMETER Configuration
    Debug | Release (default: Release)

.PARAMETER Output
    Output root folder (default: ./artifacts)

.EXAMPLE
    ./publish.ps1 win
.EXAMPLE
    ./publish.ps1 all -Configuration Release
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [ValidateSet('win', 'linux', 'osx', 'android', 'ios', 'desktop', 'all')]
    [string]$Target = 'win',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [string]$Output = "$PSScriptRoot/artifacts"
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$desktopProj = Join-Path $root 'src/PylonUpdater.Desktop/PylonUpdater.Desktop.csproj'
$androidProj = Join-Path $root 'src/PylonUpdater.Android/PylonUpdater.Android.csproj'
$iosProj     = Join-Path $root 'src/PylonUpdater.iOS/PylonUpdater.iOS.csproj'

function Write-Step($msg) { Write-Host "`n=== $msg ===" -ForegroundColor Cyan }

function Publish-Desktop([string]$rid) {
    $dest = Join-Path $Output $rid
    Write-Step "Desktop $rid (self-contained single-file)"
    dotnet publish $desktopProj `
        -c $Configuration `
        -r $rid `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -o $dest
    if ($LASTEXITCODE -ne 0) { throw "Desktop publish failed for $rid" }
    Write-Host "Output: $dest" -ForegroundColor Green
}

function Publish-Android {
    Write-Step "Android APK"
    if (-not (dotnet workload list 2>$null | Select-String -SimpleMatch 'android')) {
        Write-Warning "Android workload not installed. Run: dotnet workload install android"
        return
    }
    $dest = Join-Path $Output 'android'
    dotnet publish $androidProj -c $Configuration -o $dest
    if ($LASTEXITCODE -ne 0) { throw "Android publish failed" }
    Write-Host "Output: $dest" -ForegroundColor Green
}

function Publish-iOS {
    Write-Step "iOS .ipa"
    if (-not $IsMacOS) {
        Write-Warning "iOS can only be published on macOS with Apple build tools. Skipping."
        return
    }
    if (-not (dotnet workload list 2>$null | Select-String -SimpleMatch 'ios')) {
        Write-Warning "iOS workload not installed. Run: dotnet workload install ios"
        return
    }
    $dest = Join-Path $Output 'ios'
    dotnet publish $iosProj -c $Configuration -o $dest
    if ($LASTEXITCODE -ne 0) { throw "iOS publish failed" }
    Write-Host "Output: $dest" -ForegroundColor Green
}

New-Item -ItemType Directory -Force -Path $Output | Out-Null

switch ($Target) {
    'win'     { Publish-Desktop 'win-x64' }
    'linux'   { Publish-Desktop 'linux-x64' }
    'osx'     { Publish-Desktop 'osx-arm64' }
    'desktop' { Publish-Desktop 'win-x64'; Publish-Desktop 'linux-x64'; Publish-Desktop 'osx-arm64' }
    'android' { Publish-Android }
    'ios'     { Publish-iOS }
    'all' {
        Publish-Desktop 'win-x64'
        Publish-Desktop 'linux-x64'
        Publish-Desktop 'osx-arm64'
        Publish-Android
        Publish-iOS
    }
}

Write-Step "Done"
Write-Host "Artifacts in: $Output" -ForegroundColor Green
