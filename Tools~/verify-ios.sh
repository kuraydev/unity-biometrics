#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="$ROOT/.build/ios"
SOURCE="$ROOT/Plugins/iOS/UBBiometrics.mm"
BRIDGE="$ROOT/Runtime/IosBiometricsNative.cs"
MIN_IOS="13.0"
mkdir -p "$OUT"

compile() {
  local sdk="$1" target="$2" name="$3"
  local sysroot
  sysroot="$(xcrun --sdk "$sdk" --show-sdk-path)"
  xcrun --sdk "$sdk" clang++ -x objective-c++ -std=c++17 -fobjc-arc -fmodules \
    -target "$target" -isysroot "$sysroot" \
    -Wall -Wextra -Werror -Wno-unused-parameter -Wno-#warnings -Wunguarded-availability-new \
    -c "$SOURCE" -o "$OUT/$name.o"
  xcrun --sdk "$sdk" clang++ -dynamiclib -target "$target" -isysroot "$sysroot" \
    -framework Foundation -framework LocalAuthentication -framework Security \
    -install_name "@rpath/lib$name.dylib" \
    "$OUT/$name.o" -o "$OUT/lib$name.dylib"
}

compile iphoneos "arm64-apple-ios$MIN_IOS" UBBiometrics-device
compile iphonesimulator "arm64-apple-ios$MIN_IOS-simulator" UBBiometrics-simulator

EXPORTS="$(xcrun nm -gU "$OUT/libUBBiometrics-device.dylib")"
IMPORTS="$(sed -n 's/.*static extern void \(UBBiometrics_[A-Za-z]*\)(.*/\1/p' "$BRIDGE")"
if [ -z "$IMPORTS" ]; then
  echo "no DllImport entry points found in $BRIDGE"
  exit 1
fi
for symbol in $IMPORTS; do
  if ! printf '%s\n' "$EXPORTS" | grep -q " _$symbol\$"; then
    echo "missing iOS export for C# import: $symbol"
    exit 1
  fi
  echo "iOS export ok: $symbol"
done
echo "iOS plugin compiled and linked for device and simulator"
