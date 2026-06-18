# Build a Windows package with license checks disabled (internal/dev only).
# Requirements: current git branch must be build/no-license
#
# Usage:
#   pwsh scripts/package-no-license-windows.ps1

param(
    [ValidateSet("x64")]
    [string]$Arch = "x64"
)

$ErrorActionPreference = "Stop"
$ProjectDir = Split-Path -Parent $PSScriptRoot
$NoLicenseBranch = "build/no-license"
$MarkerName = "_no_license_build"

$currentBranch = ""
try {
    $currentBranch = git -C $ProjectDir rev-parse --abbrev-ref HEAD 2>$null
} catch {}

if ($currentBranch -ne $NoLicenseBranch) {
    Write-Error "No-license packages can only be built on branch $NoLicenseBranch. Current: $currentBranch"
}

$version = "1.0.0"
$csproj = Join-Path $ProjectDir "src/Coach.App/Coach.App.csproj"
if (Test-Path $csproj) {
    $match = Select-String -Path $csproj -Pattern '<Version>' | Select-Object -First 1
    if ($match -match '>([^<]+)<') { $version = $Matches[1] }
}

$outDir = Join-Path $ProjectDir "dist/windows-$Arch-NO-LICENSE"
$publishDir = Join-Path $outDir "publish"
Remove-Item -Recurse -Force $outDir -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $publishDir | Out-Null

Write-Host "Building NO-LICENSE GoalsGuild Coach $version (win-$Arch)..."
dotnet publish (Join-Path $ProjectDir "src/Coach.App/Coach.App.csproj") `
    -c Release `
    -r "win-$Arch" `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $publishDir

New-Item -ItemType File -Path (Join-Path $publishDir $MarkerName) -Force | Out-Null
$msiName = "GoalsGuild Coach-$version-windows-$Arch-NO-LICENSE.msi"
Write-Host "Published to $publishDir"
Write-Host "Marker: $MarkerName"
Write-Host "Expected MSI name when wrapped: $msiName"
Write-Host "Wrap with WiX or Inno Setup: $publishDir\Coach.App.exe"
