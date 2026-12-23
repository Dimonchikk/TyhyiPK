#!/bin/bash
# Збирає «Тихий ПК» для Mac: одна програма для Intel і Apple Silicon, macOS 11 і новіші.
set -euo pipefail
cd "$(dirname "$0")"
VER=$(sed -n 's/.*static let version = "\(.*\)".*/\1/p' Sources/Core.swift)
rm -rf build && mkdir -p build/icon.iconset
SDK=$(xcrun --show-sdk-path)
for A in x86_64 arm64; do
  xcrun swiftc -swift-version 5 -O -whole-module-optimization -parse-as-library -target "$A-apple-macos11.0" -sdk "$SDK" \
    -framework AppKit -framework SwiftUI -framework IOKit -framework UserNotifications -framework CryptoKit -framework AVFoundation -framework Carbon -framework CoreMedia Sources/*.swift -o "build/bin-$A"
done
B="build/Тихий ПК.app"
mkdir -p "$B/Contents/MacOS" "$B/Contents/Resources"
lipo -create build/bin-x86_64 build/bin-arm64 -output "$B/Contents/MacOS/TyhyiPK"
"$B/Contents/MacOS/TyhyiPK" --icon build/icon.iconset
iconutil -c icns build/icon.iconset -o "$B/Contents/Resources/AppIcon.icns"
cat > "$B/Contents/Info.plist" <<P
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>ua.brychnik.tyhyipk</string>
<key>CFBundleName</key><string>Тихий ПК</string>
<key>CFBundleDisplayName</key><string>Тихий ПК</string>
<key>CFBundleExecutable</key><string>TyhyiPK</string>
<key>CFBundleIconFile</key><string>AppIcon</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>$VER</string>
<key>CFBundleVersion</key><string>$VER</string>
<key>CFBundleDevelopmentRegion</key><string>uk</string>
<key>LSMinimumSystemVersion</key><string>11.0</string>
<key>LSApplicationCategoryType</key><string>public.app-category.utilities</string>
<key>NSHighResolutionCapable</key><true/>
<key>NSAppleEventsUsageDescription</key><string>Щоб очистити Кошик, коли ти натиснеш цю кнопку.</string>
<key>NSDownloadsFolderUsageDescription</key><string>Щоб знайти старі інсталятори й порахувати, скільки місця вони займають.</string>
<key>NSDocumentsFolderUsageDescription</key><string>Щоб порахувати, скільки місця займають документи.</string>
<key>NSDesktopFolderUsageDescription</key><string>Щоб зберегти звіт про Mac і порахувати зайняте місце.</string>
<key>NSMicrophoneUsageDescription</key><string>Щоб виміряти, наскільки гучно працює комп'ютер. Звук не записується й нікуди не надсилається.</string>
<key>NSHumanReadableCopyright</key><string>© Дмитро Бричнік, ліцензія MIT</string>
</dict></plist>
P
codesign --force --deep --sign - "$B"
codesign --verify --deep --strict "$B"
lipo -archs "$B/Contents/MacOS/TyhyiPK"
ditto -ck --keepParent "$B" build/TyhyiPK-mac.zip
mkdir build/dmg && ditto "$B" "build/dmg/Тихий ПК.app" && ln -s /Applications build/dmg/Applications
hdiutil create -quiet -volname "Тихий ПК" -srcfolder build/dmg -format UDZO build/TyhyiPK-mac.dmg
