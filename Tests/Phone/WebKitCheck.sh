#!/bin/zsh
set -euo pipefail
cd "${0:A:h}/../.."
mkdir -p .work/Phone Evidence/Phone
swiftc -swift-version 5 -O -o .work/Phone/wk-check Tests/Phone/{PluginHarness,WebKitCheck}.swift
.work/Phone/wk-check
