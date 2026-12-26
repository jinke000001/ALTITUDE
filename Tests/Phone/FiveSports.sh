#!/bin/zsh
set -euo pipefail
cd "${0:A:h}/../.."
base=.work/Phone
mkdir -p "$base" Evidence/Phone
if [[ -z "${SERIES:-}" ]]; then echo 'SERIES must be a new short evidence prefix'; exit 2; fi
if [[ ! "$SERIES" =~ '^[a-zA-Z0-9_-]{1,35}$' ]]; then exit 2; fi
if [[ -e "Evidence/Phone/$SERIES-swiftui-menu.png" ]]; then echo 'Use a fresh SERIES'; exit 2; fi
bundle="Assets/Altitude/Phone/Plugins/AltitudePhone.bundle"
ui="Tools/Phone/iOS/AltitudePad/PadViews.swift"
web="Tools/Phone/Web/Controller.html"
if [[ "$#" -gt 0 ]]; then
    [[ "$#" == 1 ]] && [[ "$1" == .work/Phone/preview-*/mac.*/AltitudePhone.bundle ]] && [[ "$1" != *..* ]] || exit 2
    bundle="$1"
    ui="${1:h:h}/PadViews.swift"
    web="${1:h:h}/Controller.html"
fi
stage=$(mktemp -d "$base/five.XXXXXXXX")
sed "s|Assets/Altitude/Phone/Plugins/AltitudePhone.bundle|$bundle|" Tests/Phone/PluginHarness.swift > "$stage/PluginHarness.swift"
codesign --verify --strict "$bundle"
shasum -a 256 "$bundle/Contents/MacOS/AltitudePhone" "$ui" "$web" Tools/Phone/iOS/AltitudePad/MotionSession.swift Tests/Phone/FiveSports.swift
swiftc -swift-version 5 -O -whole-module-optimization -o "$stage/five" Tools/Phone/Shared/*.swift \
  Tools/Phone/iOS/AltitudePad/MotionSession.swift "$ui" "$stage/PluginHarness.swift" Tests/Phone/FiveSports.swift
"$stage/five"
