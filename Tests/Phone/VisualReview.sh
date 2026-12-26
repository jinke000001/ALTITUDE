#!/bin/zsh
set -euo pipefail
cd "${0:A:h}/../.."
mkdir -p .work/Phone Evidence/Phone
swiftc -swift-version 5 -o .work/Phone/ui-review Tools/Phone/Shared/*.swift Tools/Phone/iOS/AltitudePad/{PadViews,MotionSession}.swift Tests/Phone/VisualReview.swift
.work/Phone/ui-review "$@"
