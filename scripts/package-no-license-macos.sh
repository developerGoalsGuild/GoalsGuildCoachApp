#!/usr/bin/env bash
# Build a macOS package with license checks disabled (internal/dev only).
#
# Requirements:
#   - Current git branch must be build/no-license
#
# Usage:
#   bash scripts/package-no-license-macos.sh [--arch arm64|x86_64] [--dmg]

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
NO_LICENSE_BRANCH="build/no-license"
MARKER_REL="_no_license_build"

CURRENT_BRANCH="$(git -C "$PROJECT_DIR" rev-parse --abbrev-ref HEAD 2>/dev/null || true)"
if [ "$CURRENT_BRANCH" != "$NO_LICENSE_BRANCH" ]; then
    echo "❌ No-license packages can only be built on branch $NO_LICENSE_BRANCH."
    echo "   Current branch: ${CURRENT_BRANCH:-unknown}"
    echo "   Run: git checkout $NO_LICENSE_BRANCH"
    exit 1
fi

ARCH="arm64"
MAKE_DMG=0
for arg in "$@"; do
    case "$arg" in
        --arch) shift; ARCH="${1:-arm64}"; shift || true ;;
        --dmg) MAKE_DMG=1 ;;
        arm64|x86_64) ARCH="$arg" ;;
    esac
done

VERSION=$(grep -m1 '<Version>' "$PROJECT_DIR/src/Coach.App/Coach.App.csproj" | sed 's/.*>\(.*\)<.*/\1/' || echo "1.0.0")
VERSION="${VERSION:-1.0.0}"
RID="osx-$( [ "$ARCH" = "arm64" ] && echo arm64 || echo x64 )"
OUT_DIR="$PROJECT_DIR/dist/macos-${ARCH}-build"
APP_BUNDLE="$OUT_DIR/GoalsGuildCoach-NO-LICENSE.app"
MARKER="$APP_BUNDLE/Contents/MacOS/$MARKER_REL"

echo "Building NO-LICENSE GoalsGuild Coach ${VERSION} (${ARCH})..."

if [ -x "$SCRIPT_DIR/build-sck-helper.sh" ]; then
    bash "$SCRIPT_DIR/build-sck-helper.sh" "$ARCH" || echo "⚠ SCK helper build skipped"
fi

dotnet publish "$PROJECT_DIR/src/Coach.App/Coach.App.csproj" \
  -c Release \
  -r "$RID" \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o "$OUT_DIR/publish"

rm -rf "$APP_BUNDLE"
mkdir -p "$APP_BUNDLE/Contents/MacOS" "$APP_BUNDLE/Contents/Resources"
cp -R "$OUT_DIR/publish/"* "$APP_BUNDLE/Contents/MacOS/"
touch "$MARKER"

SCK_HELPER="$PROJECT_DIR/dist/native/macos/sck-audio-helper-${ARCH}"
if [ -f "$SCK_HELPER" ]; then
    cp "$SCK_HELPER" "$APP_BUNDLE/Contents/MacOS/sck-audio-helper"
    chmod +x "$APP_BUNDLE/Contents/MacOS/sck-audio-helper"
fi

cp "$PROJECT_DIR/src/Coach.App/Assets/icon.icns" "$APP_BUNDLE/Contents/Resources/icon.icns" 2>/dev/null || \
cp "$PROJECT_DIR/src/Coach.App/Assets/icon.png" "$APP_BUNDLE/Contents/Resources/icon.png" 2>/dev/null || true

cat > "$APP_BUNDLE/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>GoalsGuildCoach-NO-LICENSE</string>
  <key>CFBundleDisplayName</key><string>GoalsGuild Coach (NO LICENSE)</string>
  <key>CFBundleIdentifier</key><string>com.goalsguild.coach.nolicense</string>
  <key>CFBundleVersion</key><string>${VERSION}</string>
  <key>CFBundleShortVersionString</key><string>${VERSION}</string>
  <key>CFBundleExecutable</key><string>Coach.App</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>LSMinimumSystemVersion</key><string>13.0</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSMicrophoneUsageDescription</key><string>GoalsGuild Coach transcribes your interview answers in real time.</string>
  <key>NSScreenCaptureDescription</key><string>GoalsGuild Coach captures system audio during calls for transcription.</string>
  <key>CFBundleURLTypes</key>
  <array>
    <dict>
      <key>CFBundleURLName</key><string>com.goalsguild.coach.nolicense.activation</string>
      <key>CFBundleURLSchemes</key>
      <array><string>goalscoach</string></array>
    </dict>
  </array>
</dict>
</plist>
EOF

DMG_PATH="$PROJECT_DIR/dist/GoalsGuild Coach-${VERSION}-${ARCH}-NO-LICENSE.dmg"
if [ "$MAKE_DMG" -eq 1 ]; then
    hdiutil create -volname "GoalsGuild Coach (NO LICENSE)" -srcfolder "$APP_BUNDLE" -ov -format UDZO "$DMG_PATH"
    echo "Created $DMG_PATH"
else
    echo "Created $APP_BUNDLE"
    echo "Optional DMG: bash $0 --arch $ARCH --dmg"
fi
