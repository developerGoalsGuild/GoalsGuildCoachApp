#!/usr/bin/env bash
# Build ScreenCaptureKit audio helper for macOS arm64/x86_64.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
SRC="$PROJECT_DIR/native/macos/sck-audio-helper/main.swift"
OUT_DIR="$PROJECT_DIR/dist/native/macos"
ARCH="${1:-$(uname -m)}"

mkdir -p "$OUT_DIR"
OUT="$OUT_DIR/sck-audio-helper-$ARCH"

if [ "$ARCH" = "arm64" ]; then
  SDK_ARCH="arm64"
elif [ "$ARCH" = "x86_64" ]; then
  SDK_ARCH="x86_64"
else
  echo "Unsupported arch: $ARCH"
  exit 1
fi

echo "Building sck-audio-helper for $ARCH..."
swiftc -O -target "$SDK_ARCH-apple-macos13.0" \
  -framework ScreenCaptureKit \
  -framework CoreMedia \
  -framework AVFoundation \
  -framework CoreGraphics \
  -o "$OUT" "$SRC"

echo "Created $OUT"
