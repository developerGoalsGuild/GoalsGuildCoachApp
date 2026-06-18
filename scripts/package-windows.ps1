# Package GoalsGuild Coach for Windows with optional MSI (WiX) and S3 upload.
param(
    [string]$Configuration = "Release",
    [switch]$BuildMsi,
    [switch]$SkipUpload
)

$ErrorActionPreference = "Stop"
$ProjectDir = Split-Path -Parent $PSScriptRoot
Set-Location $ProjectDir

$Version = "1.0.0"
$csproj = Join-Path $ProjectDir "src/Coach.App/Coach.App.csproj"
if (Test-Path $csproj) {
    $match = Select-String -Path $csproj -Pattern '<Version>' | Select-Object -First 1
    if ($match -match '>([^<]+)<') { $Version = $Matches[1] }
}

$OutDir = Join-Path $ProjectDir "dist/windows-x64"
$PublishDir = Join-Path $OutDir "publish"
Remove-Item -Recurse -Force $OutDir -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $PublishDir | Out-Null

Write-Host "Building GoalsGuild Coach $Version for win-x64..."
dotnet publish $csproj `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $PublishDir

# Register protocol hint for packaged exe
Write-Host "Published to $PublishDir"
Write-Host "goalscoach:// will register on first run when not launched via dotnet.exe"

$ExePath = Join-Path $PublishDir "Coach.App.exe"
$MsiName = "GoalsGuild Coach-$Version-windows-x64.msi"
$MsiPath = Join-Path $OutDir $MsiName

if ($BuildMsi) {
    $WixDir = Join-Path $ProjectDir "scripts/wix"
    $ProductWxs = Join-Path $WixDir "Product.wxs"
    if (-not (Test-Path $ProductWxs)) {
        Write-Warning "WiX source not found at $ProductWxs — copy publish folder manually or install WiX and add Product.wxs"
    }
    else {
        $WixObj = Join-Path $OutDir "wixobj"
        New-Item -ItemType Directory -Path $WixObj -Force | Out-Null
        & candle.exe -out "$WixObj\Product.wixobj" -dPublishDir=$PublishDir -dVersion=$Version $ProductWxs
        & light.exe -out $MsiPath "$WixObj/Product.wixobj"
        Write-Host "Created $MsiPath (Start Menu shortcut + goalscoach:// protocol)"
    }
}

$ArtifactPath = if ($BuildMsi -and (Test-Path $MsiPath)) { $MsiPath } else { $ExePath }
$ArtifactName = Split-Path $ArtifactPath -Leaf

if ($SkipUpload) {
    Write-Host "Skipping upload (-SkipUpload)."
    exit 0
}

$Prefix = $env:WINDOWS_RELEASE_PREFIX
if ([string]::IsNullOrWhiteSpace($Prefix)) {
    Write-Host "WINDOWS_RELEASE_PREFIX not set — skipping S3 upload."
    Write-Host "Artifact: $ArtifactPath"
    exit 0
}

if (-not $Prefix.EndsWith("/")) { $Prefix = "$Prefix/" }
$Destination = "$Prefix$ArtifactName"
aws s3 cp $ArtifactPath $Destination `
    --content-type "application/octet-stream" `
    --content-disposition "attachment; filename=`"$ArtifactName`""
Write-Host "Uploaded $Destination"
