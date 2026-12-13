#!/bin/zsh
set -eu
cd "$(dirname "$0")"
share=${1:-}
if [[ -z "$share" ]]; then
  read "share?SMB URL (smb://host/share): "
fi
if [[ "$share" != smb://*/* || "$share" == *@* ]]; then
 echo 'Use smb://host/share without credentials'; exit 1
fi
xcode-select -p >/dev/null || { echo 'Run xcode-select --install first'; exit 1; }
dest="$HOME/Applications/MW Relay.app"
mkdir -p "$dest/Contents/MacOS" "$HOME/Library/LaunchAgents"
xcrun swiftc -swift-version 5 Clip.swift -o "$dest/Contents/MacOS/MW-Relay"
cat > "$dest/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>local.mwrelay.desktop</string>
<key>CFBundleExecutable</key><string>MW-Relay</string>
<key>CFBundleName</key><string>MW Relay</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>0.5.0</string>
<key>LSUIElement</key><true/>
</dict></plist>
PLIST
xattr -d com.apple.FinderInfo "$dest" 2>/dev/null || true
codesign --force --sign - "$dest"
defaults write local.mwrelay.desktop share -string "$share"
plist="$HOME/Library/LaunchAgents/local.mwrelay.login.plist"
plutil -create xml1 "$plist"
plutil -insert Label -string local.mwrelay.login "$plist"
plutil -insert RunAtLoad -bool YES "$plist"
plutil -insert ProgramArguments -array "$plist"
plutil -insert ProgramArguments.0 -string /usr/bin/open "$plist"
plutil -insert ProgramArguments.1 -string "$dest" "$plist"
plutil -lint "$plist"
open "$dest"
open -R "$dest"
