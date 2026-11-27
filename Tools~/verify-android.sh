#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
BUILD="$ROOT/.build"
HARNESS="$ROOT/Tests~/android"
CMDLINE_TOOLS_URL="https://dl.google.com/android/repository/commandlinetools-mac-13114758_latest.zip"
mkdir -p "$BUILD/downloads"

java_major() {
  "$1/bin/java" -version 2>&1 | sed -n 's/.*version "\([0-9]*\).*/\1/p' | head -n 1
}

if [ -z "${JAVA_HOME:-}" ] || [ "$(java_major "$JAVA_HOME")" != "17" ]; then
  SYSTEM_JAVA="$(/usr/libexec/java_home -v 17 2>/dev/null || true)"
  if [ -n "$SYSTEM_JAVA" ] && [ "$(java_major "$SYSTEM_JAVA")" = "17" ]; then
    export JAVA_HOME="$SYSTEM_JAVA"
  elif command -v brew >/dev/null 2>&1; then
    brew list openjdk@17 >/dev/null 2>&1 || HOMEBREW_NO_AUTO_UPDATE=1 brew install --quiet openjdk@17
    export JAVA_HOME="$(brew --prefix openjdk@17)/libexec/openjdk.jdk/Contents/Home"
  fi
fi
echo "JAVA_HOME=${JAVA_HOME:-unset}"

export ANDROID_HOME="$BUILD/android-sdk"
export ANDROID_SDK_ROOT="$ANDROID_HOME"
export ANDROID_USER_HOME="$BUILD/android-user"
SDKMANAGER="$ANDROID_HOME/cmdline-tools/latest/bin/sdkmanager"
if [ ! -x "$SDKMANAGER" ]; then
  curl -fsSL "$CMDLINE_TOOLS_URL" -o "$BUILD/downloads/cmdline-tools.zip"
  rm -rf "$ANDROID_HOME/cmdline-tools"
  mkdir -p "$ANDROID_HOME/cmdline-tools"
  unzip -q "$BUILD/downloads/cmdline-tools.zip" -d "$ANDROID_HOME/cmdline-tools"
  mv "$ANDROID_HOME/cmdline-tools/cmdline-tools" "$ANDROID_HOME/cmdline-tools/latest"
fi
yes | "$SDKMANAGER" --licenses >/dev/null 2>&1 || true
"$SDKMANAGER" --install "platforms;android-34" "build-tools;34.0.0" "build-tools;30.0.3" >/dev/null

gradle_bin() {
  local version="$1"
  local home="$BUILD/gradle/gradle-$version"
  if [ ! -x "$home/bin/gradle" ]; then
    curl -fsSL "https://services.gradle.org/distributions/gradle-$version-bin.zip" -o "$BUILD/downloads/gradle-$version.zip"
    mkdir -p "$BUILD/gradle"
    unzip -q -o "$BUILD/downloads/gradle-$version.zip" -d "$BUILD/gradle"
  fi
  echo "$home/bin/gradle"
}

run_gradle() {
  local gradle_version="$1" agp_version="$2"
  shift 2
  "$(gradle_bin "$gradle_version")" \
    -p "$HARNESS" \
    -g "$BUILD/gradle-home" \
    --project-cache-dir "$BUILD/android/project-cache-$gradle_version" \
    -PagpVersion="$agp_version" \
    -PkuraydevBiometricsResDir="$RES_WITHOUT_META" \
    --no-daemon --console=plain --warning-mode=summary \
    "$@"
}

RES_WITHOUT_META="$BUILD/android/res-without-meta"
rm -rf "$RES_WITHOUT_META"
mkdir -p "$RES_WITHOUT_META"
rsync -a --exclude "*.meta" "$ROOT/Plugins/Android/KuraydevBiometrics.androidlib/res/" "$RES_WITHOUT_META/"

run_gradle 8.7 8.3.2 :biometrics:testDebugUnitTest :biometrics:assembleRelease
echo "Android library built and unit-tested with AGP 8.3.2 (Unity 6 toolchain)"

run_gradle 7.5.1 7.4.2 :biometrics:assembleRelease
echo "Android library built with AGP 7.4.2 (Unity 2022.3 toolchain)"
