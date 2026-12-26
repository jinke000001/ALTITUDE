#!/bin/bash
set -euo pipefail
base="$(cd "$(dirname "$0")/.." && pwd)"
export DOTNET_CLI_HOME="$base/.work/dotnet-home" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_NOLOGO=1 NUGET_PACKAGES="$base/.work/nuget"
if command -v dotnet >/dev/null; then exec dotnet "$@"; fi
export DOTNET_ROOT='/Users/Shared/Epic Games/UE_5.9/Engine/Binaries/ThirdParty/DotNet/10.0/mac-arm64'
exec "$DOTNET_ROOT/dotnet" "$@"
