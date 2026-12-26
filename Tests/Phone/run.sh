#!/bin/zsh
# Local tests only. --same-host additionally tests the exact installed Mac
# plug-in on a physical private interface, using transient same-machine clients.
set -euo pipefail
cd "${0:A:h}/../.."
case "${1:-}" in
    ""|--same-host) ;;
    *) echo 'usage: Tests/Phone/run.sh [--same-host]'; exit 2 ;;
esac
mkdir -p .work/Phone Evidence/Phone
dir=$(mktemp -d "$PWD/Evidence/Phone/run-XXXXXXXX")
export SERIES="${dir:t}"
unset FIVE_SPORTS
exec > >(tee "$dir/report.log") 2>&1
echo "Synthetic tests $SERIES only. No iPhone and no Unity operator."
Tests/Phone/prepare.sh
node Tests/Phone/PhoneWandCheck.mjs
codesign --verify --strict Assets/Altitude/Phone/Plugins/AltitudePhone.bundle
shasum -a 256 Assets/Altitude/Phone/{PhoneLink.cs,Plugins/AltitudePhone.bundle/Contents/MacOS/AltitudePhone}
swiftc -swift-version 5 -O -o .work/Phone/secure-check Tools/Phone/Shared/LinkTransport.swift Tests/Phone/SecureSocket.swift
.work/Phone/secure-check
swiftc -swift-version 5 -O -o .work/Phone/orient Tools/Phone/{Shared/LinkTransport,Mac/Pairing}.swift Tests/Phone/TextureOrientation.swift
.work/Phone/orient
Tests/Phone/GateCheck.sh
Tests/Phone/Harness.sh
node Tests/Phone/SessionCheck.cjs
node Tests/Phone/BrowserCheck.cjs
FIVE_SPORTS=1 node Tests/Phone/BrowserCheck.cjs
Tests/Phone/MotionCheck.sh --strict --quick
Tests/Phone/Replay.sh
python3 -B Tests/Phone/AnalyzeCheck.py
python3 -B Tests/Phone/FramesCheck.py
if [[ "${1:-}" == --same-host ]]; then
    Tests/Phone/BridgeCheck.sh
    Tests/Phone/BridgeCheck.sh --touch
    for source in motion touch; do
        file="Evidence/Phone/$SERIES-bridge-$source-synthetic/phone.csv"
        python3 Tools/Phone/analyze.py "$file" --source simulation
        .work/Phone/replay < "$file"
    done
    Tests/Phone/WebKitCheck.sh
    Tests/Phone/FiveSports.sh
    Tests/Phone/NativeBundleCheck.sh --pairings
fi
echo "PASS synthetic regression only. Evidence/Phone/$SERIES"
