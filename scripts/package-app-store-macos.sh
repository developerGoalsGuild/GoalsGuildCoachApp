#!/usr/bin/env bash
# Package GoalsGuild Coach for Mac App Store sandbox edition.
# Sets APP_STORE_EDITION=1 for the publish step.
#
# Usage:
#   bash scripts/package-app-store-macos.sh [--arch arm64]

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
ARCH="${1:-arm64}"
if [ "$ARCH" = "--arch" ]; then ARCH="${2:-arm64}"; fi

export APP_STORE_EDITION=1
export GOALSGUILD_APP_STORE=1

RID="osx-$( [ "$ARCH" = "arm64" ] && echo arm64 || echo x64 )"
VERSION=$(grep -m1 '<Version>' "$PROJECT_DIR/src/Coach.App/Coach.App.csproj" | sed 's/.*>\(.*\)<.*/\1/' || echo "1.0.0")
OUT_DIR="$PROJECT_DIR/dist/app-store-${ARCH}"

echo "Building App Store edition ${VERSION} for ${RID}..."
APP_STORE_EDITION=1 dotnet publish "$PROJECT_DIR/src/Coach.App/Coach.App.csproj" \
  -c Release \
  -r "$RID" \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o "$OUT_DIR/publish"

BUNDLE="$OUT_DIR/GoalsGuild Coach.app"
rm -rf "$BUNDLE"
mkdir -p "$BUNDLE/Contents/MacOS" "$BUNDLE/Contents/Resources"
cp -R "$OUT_DIR/publish/"* "$BUNDLE/Contents/MacOS/"

cat > "$BUNDLE/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>GoalsGuild Coach</string>
  <key>CFBundleDisplayName</key><string>GoalsGuild Coach</string>
  <key>CFBundleIdentifier</key><string>com.goalsguild.coach</string>
  <key>CFBundleVersion</key><string>${VERSION}</string>
  <key>CFBundleShortVersionString</key><string>${VERSION}</string>
  <key>CFBundleExecutable</key><string>Coach.App</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
EOF

echo "Created $BUNDLE (App Store edition — sign with Apple Distribution before upload)"
