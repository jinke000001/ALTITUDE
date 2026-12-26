#!/bin/zsh
set -euo pipefail
cd "${0:A:h}/../.."
mkdir -p .work/Phone
swiftc -swift-version 5 -O -whole-module-optimization -o .work/Phone/replay Tools/Phone/Mac/InputGate.swift Tests/Phone/Replay.swift
for file in "$@"; do
  .work/Phone/replay < "$file"
done
