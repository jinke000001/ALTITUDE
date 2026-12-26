#!/bin/zsh
set -euo pipefail
cd "${0:A:h}/../.."
[[ .work/Phone/PadAssets.swift -nt Tools/Phone/Web/Controller.html ]] || Tools/Phone/build-mac.sh
swiftc -swift-version 5 -O -whole-module-optimization -o .work/Phone/motion-check Tools/Phone/{Shared,Mac}/*.swift .work/Phone/PadAssets.swift Tools/Phone/iOS/AltitudePad/MotionSession.swift Tests/Phone/{Scanner,MotionCheck}.swift
.work/Phone/motion-check "$@"
