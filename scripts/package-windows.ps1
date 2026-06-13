# Package GoalsGuild Coach for Windows x64
param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$Version = "1.0.0"
$OutDir = "dist/windows-x64"

Write-Host "Building GoalsGuild Coach $Version for win-x64..."
dotnet publish src/Coach.App/Coach.App.csproj `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $OutDir

Write-Host "Published to $OutDir"
Write-Host "MSI: use WiX or Inno Setup to wrap $OutDir\Coach.App.exe"
