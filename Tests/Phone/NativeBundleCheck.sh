#!/bin/zsh
set -euo pipefail
cd "${0:A:h}/../.."
mkdir -p .work/Phone Evidence/Phone
staging=$(mktemp -d "$PWD/.work/Phone/native.XXXXXXXX")
export SERIES="${SERIES:-${staging:t}}"
if [[ -e "Evidence/Phone/$SERIES-native-synthetic.csv" ]]; then
    echo 'Choose a fresh SERIES. No existing evidence overwritten.'
    exit 2
fi
swiftc -swift-version 5 -O -whole-module-optimization -o "$staging/check-bundle" Tools/Phone/Shared/*.swift Tools/Phone/iOS/AltitudePad/MotionSession.swift Tests/Phone/{PluginHarness,SoakClock,NativeBundleCheck}.swift
exec "$staging/check-bundle" "$@"
