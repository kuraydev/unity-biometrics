#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
BUILD="$ROOT/.build"
PROJECTS="$ROOT/Tests~/dotnet"
export DOTNET_ROOT="$BUILD/dotnet-sdk"
export DOTNET_CLI_HOME="$BUILD/dotnet-home"
export NUGET_PACKAGES="$BUILD/nuget"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
mkdir -p "$BUILD"

if [ ! -x "$DOTNET_ROOT/dotnet" ]; then
  curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$BUILD/dotnet-install.sh"
  bash "$BUILD/dotnet-install.sh" --channel 8.0 --install-dir "$DOTNET_ROOT" --no-path
fi
DOTNET="$DOTNET_ROOT/dotnet"

for platform in UNITY_IOS UNITY_ANDROID; do
  "$DOTNET" build "$PROJECTS/Biometrics.Platform.csproj" -p:UnityPlatform="$platform" -nologo -v:minimal
  echo "C# compiles with $platform"
done

"$DOTNET" test "$PROJECTS/Biometrics.Tests.csproj" -nologo -v:minimal --logger "console;verbosity=normal"
echo "C# tests passed"
