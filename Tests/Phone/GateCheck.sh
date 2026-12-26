#!/bin/zsh
set -euo pipefail
cd "${0:A:h}/../.."
mkdir -p .work/Phone
swiftc -swift-version 5 -O -whole-module-optimization -o .work/Phone/gate-check Tools/Phone/Shared/*.swift Tools/Phone/Mac/{Pairing,InputGate}.swift Tests/Phone/GateCheck.swift
.work/Phone/gate-check
