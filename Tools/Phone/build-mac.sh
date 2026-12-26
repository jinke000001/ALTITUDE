#!/bin/zsh
# Compile a local arm64 bundle. No identity, login, provisioning or network.
set -euo pipefail
cd "${0:A:h}/../.."
work="$PWD/.work/Phone"
mkdir -p "$work"
python3 - <<'PY'
from pathlib import Path
import base64
page = Path('Tools/Phone/Web/Controller.html').read_bytes()
assert page.count(b'__PAD_SOCKET__') == 1
encoded = base64.b64encode(page).decode()
Path('.work/Phone/PadAssets.swift').write_text('import Foundation\nenum PadAssets { static let page = String(decoding: Data(base64Encoded: "' + encoded + '")!, as: UTF8.self) }\n')
PY
stage=$(mktemp -d "$work/mac.XXXXXXXX")
bundle="$stage/AltitudePhone.bundle"
mkdir -p "$bundle/Contents/MacOS"
cat > "$bundle/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>local.altitude.phone</string>
<key>CFBundleExecutable</key><string>AltitudePhone</string>
<key>CFBundlePackageType</key><string>BNDL</string>
<key>CFBundleName</key><string>AltitudePhone</string>
<key>CFBundleShortVersionString</key><string>1.0</string>
<key>CFBundleVersion</key><string>1</string>
<key>LSMinimumSystemVersion</key><string>13.0</string>
</dict></plist>
PLIST
binary="$bundle/Contents/MacOS/AltitudePhone"
swiftc -swift-version 5 -target arm64-apple-macos13.0 -parse-as-library -O -whole-module-optimization \
  -module-name AltitudePhone Tools/Phone/{Shared,Mac}/*.swift "$work/PadAssets.swift" \
  -Xlinker -bundle -o "$binary"
codesign --force --sign - --timestamp=none "$bundle"
codesign --verify --strict "$bundle"
file "$binary"
for entrypoint in az_open az_close az_state az_poll az_take az_qr az_capture az_samples; do
  nm -gU "$binary" | grep -F " _$entrypoint"
done
python3 - "$binary" <<'PY'
import ctypes as c,sys
server=c.CDLL(sys.argv[1])
out=(c.c_float*7)()
assert server.az_poll(out)==0 and out[4]==out[5]==-1
server.az_close()
print('PASS unloaded state, C ABI and quiet shutdown')
PY
if [[ "${1:-stage}" == install ]]; then
  dest="$PWD/Assets/Altitude/Phone/Plugins/AltitudePhone.bundle"
  mkdir -p "${dest:h}"
  if [[ -e "$dest" ]]; then
    mv "$dest" "$stage/previous-AltitudePhone.bundle"
  fi
  mv "$bundle" "$dest"
  echo "Installed $dest"
else
  echo "Staged locally $bundle"
fi
