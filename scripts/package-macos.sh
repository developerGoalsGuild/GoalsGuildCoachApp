#!/usr/bin/env bash
# Package GoalsGuild Coach for macOS with optional sign, notarize, DMG, and S3 upload.
#
# Usage:
#   bash scripts/package-macos.sh [--arch arm64|x86_64] [--dmg] [--sign] [--notarize] [--upload]
#
# Environment (sign/notarize):
#   SIGNING_IDENTITY   Developer ID Application: ...
#   APPLE_ID           Apple ID email
#   APPLE_TEAM_ID      10-char team ID
#   APP_PASSWORD       app-specific password
#
# Environment (upload):
#   MACOS_RELEASE_PREFIX   s3://bucket/path/ (optional; skips upload if unset with --upload)

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
cd "$PROJECT_DIR"

ARCH="arm64"
MAKE_DMG=0
DO_SIGN=0
DO_NOTARIZE=0
DO_UPLOAD=0

while [ $# -gt 0 ]; do
    case "$1" in
        --arch) ARCH="${2:-arm64}"; shift 2 ;;
        --dmg) MAKE_DMG=1; shift ;;
        --sign) DO_SIGN=1; shift ;;
        --notarize) DO_NOTARIZE=1; DO_SIGN=1; shift ;;
        --upload) DO_UPLOAD=1; shift ;;
        arm64|x86_64) ARCH="$1"; shift ;;
        *) echo "Unknown arg: $1"; exit 1 ;;
    esac
done

RID="osx-$( [ "$ARCH" = "arm64" ] && echo arm64 || echo x64 )"
VERSION=$(grep -m1 '<Version>' src/Coach.App/Coach.App.csproj | sed 's/.*>\(.*\)<.*/\1/' || echo "1.0.0")
OUT_DIR="dist/macos-${ARCH}"
APP_NAME="GoalsGuild Coach.app"
BUNDLE="dist/${APP_NAME}"
DMG_NAME="GoalsGuild Coach-${VERSION}-${ARCH}.dmg"
ENTITLEMENTS="$SCRIPT_DIR/entitlements.plist"

echo "Building GoalsGuild Coach ${VERSION} for ${RID}..."
dotnet publish src/Coach.App/Coach.App.csproj \
  -c Release \
  -r "${RID}" \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o "${OUT_DIR}"

if [ -x "$SCRIPT_DIR/build-sck-helper.sh" ]; then
    bash "$SCRIPT_DIR/build-sck-helper.sh" "$ARCH" || echo "⚠ SCK helper build skipped (Swift/ScreenCaptureKit unavailable)"
fi

rm -rf "${BUNDLE}"
mkdir -p "${BUNDLE}/Contents/MacOS" "${BUNDLE}/Contents/Resources"
cp -R "${OUT_DIR}/"* "${BUNDLE}/Contents/MacOS/"
cp src/Coach.App/Assets/icon.icns "${BUNDLE}/Contents/Resources/icon.icns" 2>/dev/null || \
cp src/Coach.App/Assets/icon.png "${BUNDLE}/Contents/Resources/icon.png" 2>/dev/null || true

SCK_HELPER="dist/native/macos/sck-audio-helper-${ARCH}"
if [ -f "$SCK_HELPER" ]; then
    cp "$SCK_HELPER" "${BUNDLE}/Contents/MacOS/sck-audio-helper"
    chmod +x "${BUNDLE}/Contents/MacOS/sck-audio-helper"
    echo "  ✓ Bundled ScreenCaptureKit helper"
fi

cat > "${BUNDLE}/Contents/Info.plist" <<EOF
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
  <key>CFBundleIconFile</key><string>icon</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>LSMinimumSystemVersion</key><string>13.0</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSMicrophoneUsageDescription</key><string>GoalsGuild Coach transcribes your interview answers in real time.</string>
  <key>NSScreenCaptureDescription</key><string>GoalsGuild Coach captures system audio during calls for transcription.</string>
  <key>CFBundleURLTypes</key>
  <array>
    <dict>
      <key>CFBundleURLName</key><string>com.goalsguild.coach.activation</string>
      <key>CFBundleURLSchemes</key>
      <array><string>goalscoach</string></array>
    </dict>
  </array>
</dict>
</plist>
EOF

if [ "$DO_SIGN" -eq 1 ]; then
    if [ -z "${SIGNING_IDENTITY:-}" ]; then
        echo "❌ SIGNING_IDENTITY required for --sign"
        exit 1
    fi
    echo "🔏 Code signing..."
    find "$BUNDLE" \( -name "*.dylib" -o -name "sck-audio-helper" \) -print0 2>/dev/null | while IFS= read -r -d '' f; do
        codesign --sign "$SIGNING_IDENTITY" --timestamp --options runtime --force "$f" || true
    done
    if [ -f "$ENTITLEMENTS" ]; then
        codesign --sign "$SIGNING_IDENTITY" --timestamp --options runtime --entitlements "$ENTITLEMENTS" --deep --force "$BUNDLE"
    else
        codesign --sign "$SIGNING_IDENTITY" --timestamp --options runtime --deep --force "$BUNDLE"
    fi
    codesign --verify --verbose "$BUNDLE"
    echo "  ✓ Signed"
fi

ARTIFACT="$BUNDLE"
if [ "$MAKE_DMG" -eq 1 ]; then
    rm -f "$DMG_NAME"
    if command -v create-dmg &>/dev/null; then
        create-dmg --volname "GoalsGuild Coach" --window-size 600 400 \
            --icon "$APP_NAME" 150 185 --app-drop-link 450 185 \
            --no-internet-enable "$DMG_NAME" "$BUNDLE"
    else
        STAGING=$(mktemp -d)
        cp -R "$BUNDLE" "$STAGING/"
        ln -s /Applications "$STAGING/Applications"
        hdiutil create -volname "GoalsGuild Coach" -srcfolder "$STAGING" -ov -format UDZO "$DMG_NAME"
        rm -rf "$STAGING"
    fi
    ARTIFACT="$DMG_NAME"
    echo "Created $DMG_NAME"

    if [ "$DO_NOTARIZE" -eq 1 ]; then
        for var in APPLE_ID APPLE_TEAM_ID APP_PASSWORD; do
            if [ -z "${!var:-}" ]; then echo "❌ $var required for --notarize"; exit 1; fi
        done
        echo "🍎 Notarizing..."
        xcrun notarytool submit "$DMG_NAME" --apple-id "$APPLE_ID" --team-id "$APPLE_TEAM_ID" --password "$APP_PASSWORD" --wait
        xcrun stapler staple "$DMG_NAME"
        echo "  ✓ Notarized and stapled"
    fi
else
    echo "Created $BUNDLE"
fi

if [ "$DO_UPLOAD" -eq 1 ]; then
    if [ -z "${MACOS_RELEASE_PREFIX:-}" ]; then
        echo "⚠ MACOS_RELEASE_PREFIX not set — skipping upload"
    else
        DEST="${MACOS_RELEASE_PREFIX%/}/$(basename "$ARTIFACT")"
        aws s3 cp "$ARTIFACT" "$DEST" --content-type "application/octet-stream"
        echo "Uploaded $DEST"
    fi
fi
