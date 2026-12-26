#!/bin/zsh
set -euo pipefail
cd "${0:A:h}/../.."
base="$PWD/.work/Phone"
mkdir -p "$base"
swiftc -swift-version 5 -O -whole-module-optimization -o "$base/feed-check" Tools/Phone/Shared/*.swift Tools/Phone/iOS/AltitudePad/MotionSession.swift Tests/Phone/FeedCheck.swift
export DOTNET_CLI_HOME="$base/dotnet-home" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_NOLOGO=1 NUGET_PACKAGES="$base/nuget"
sdk="$(command -v dotnet || true)"
if [[ -z "$sdk" ]]; then
  export DOTNET_ROOT='/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64'
  sdk="$DOTNET_ROOT/dotnet"
fi
"$sdk" run --project Tests/Phone/BridgeCheck.csproj -c Release -- "$@"
