#!/bin/bash
# Builds a .deb installer from the self-contained publish output (Debian/Ubuntu, x64).
# Usage: scripts/make-linux-deb.sh <publish-dir> <version> <output.deb>
set -euo pipefail

[ $# -eq 3 ] || { echo "usage: $0 <publish-dir> <version> <output.deb>" >&2; exit 1; }

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PUBLISH_DIR="$1"
# In Debian versions "~" sorts before the release: 1.1.0~beta < 1.1.0.
VERSION="${2/-/\~}"
OUTPUT="$3"
NAME="appium-setup-manager"
ICONS="$ROOT/src/AppiumSetupManager/Assets/Icons"

[ -f "$PUBLISH_DIR/AppiumSetupManager" ] || { echo "publish output not found at $PUBLISH_DIR — run dotnet publish first" >&2; exit 1; }

STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT
chmod 755 "$STAGE"

install -Dm755 "$PUBLISH_DIR/AppiumSetupManager" "$STAGE/opt/$NAME/AppiumSetupManager"
install -Dm644 "$ROOT/LICENSE" "$STAGE/usr/share/doc/$NAME/copyright"
for size in 256 512; do
  install -Dm644 "$ICONS/app-$size.png" "$STAGE/usr/share/icons/hicolor/${size}x${size}/apps/$NAME.png"
done

mkdir -p "$STAGE/usr/bin" "$STAGE/usr/share/applications" "$STAGE/DEBIAN"
ln -s "/opt/$NAME/AppiumSetupManager" "$STAGE/usr/bin/$NAME"

cat > "$STAGE/usr/share/applications/$NAME.desktop" <<DESKTOP
[Desktop Entry]
Type=Application
Name=Appium Setup Manager
Comment=Set up and maintain an Appium environment
Exec=$NAME
Icon=$NAME
Terminal=false
Categories=Development;
StartupWMClass=AppiumSetupManager
DESKTOP

# .NET needs ICU and OpenSSL, whose package names differ per release; the X11 and font libraries are Avalonia's.
cat > "$STAGE/DEBIAN/control" <<CONTROL
Package: $NAME
Version: $VERSION
Architecture: amd64
Maintainer: Raymond Maharjan <57377566+rays63@users.noreply.github.com>
Section: devel
Priority: optional
Depends: libc6, libgcc-s1, libstdc++6, zlib1g, ca-certificates, libssl3t64 | libssl3, libicu78 | libicu76 | libicu74 | libicu72 | libicu70, libx11-6, libice6, libsm6, libfontconfig1
Description: Set up and maintain an Appium environment
 Detects, installs, repairs and updates the tools Appium needs.
CONTROL

dpkg-deb --build --root-owner-group "$STAGE" "$OUTPUT"
