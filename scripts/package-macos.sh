#!/usr/bin/env bash
# Package GoalsGuild Coach for macOS (arm64 or x86_64).
set -euo pipefail

ARCH="${1:-arm64}"
RID="osx-$( [ "$ARCH" = "arm64" ] && echo arm64 || echo x64 )"
VERSION=$(grep -m1 '<Version>' src/Coach.App/Coach.App.csproj 2>/dev/null | sed 's/.*>\(.*\)<.*/\1/' || echo "1.0.0")
VERSION="${VERSION:-1.0.0}"
OUT_DIR="dist/macos-${ARCH}"

echo "Building GoalsGuild Coach ${VERSION} for ${RID}..."
dotnet publish src/Coach.App/Coach.App.csproj \
  -c Release \
  -r "${RID}" \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o "${OUT_DIR}"

APP_NAME="GoalsGuild Coach.app"
BUNDLE="dist/${APP_NAME}"
rm -rf "${BUNDLE}"
mkdir -p "${BUNDLE}/Contents/MacOS" "${BUNDLE}/Contents/Resources"

cp -R "${OUT_DIR}/"* "${BUNDLE}/Contents/MacOS/"
cp src/Coach.App/Assets/icon.png "${BUNDLE}/Contents/Resources/icon.png" 2>/dev/null || true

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
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
EOF

echo "Created ${BUNDLE}"
echo "Optional DMG: hdiutil create -volname 'GoalsGuild Coach' -srcfolder '${BUNDLE}' -ov -format UDZO 'dist/GoalsGuild-Coach-${VERSION}-${ARCH}.dmg'"
