#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
BUILD="$ROOT/.build"
PROJECT="$(cd "${1:?usage: build-android-export.sh <exported project> [gradle task...]}" && pwd)"
shift
TASKS=("$@")
if [ ${#TASKS[@]} -eq 0 ]; then
  TASKS=(:launcher:assembleRelease)
fi
CMDLINE_TOOLS_URL="https://dl.google.com/android/repository/commandlinetools-mac-13114758_latest.zip"
mkdir -p "$BUILD/downloads"

property() {
  sed -n "s/^$1=//p" "$PROJECT/gradle.properties" | head -n 1
}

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

COMPILE_SDK="$(property unity.compileSdkVersion)"
BUILD_TOOLS="$(property unity.buildToolsVersion)"
NDK_VERSION="$(property unity.androidNdkVersion)"
yes | "$SDKMANAGER" --licenses >/dev/null 2>&1 || true
"$SDKMANAGER" --install "platforms;android-$COMPILE_SDK" "build-tools;$BUILD_TOOLS" "ndk;$NDK_VERSION" >/dev/null
NDK_HOME="$ANDROID_HOME/ndk/$NDK_VERSION"

printf 'sdk.dir=%s\n' "$ANDROID_HOME" > "$PROJECT/local.properties"
sed -i '' \
  -e "s#^unity.androidSdkPath=.*#unity.androidSdkPath=$ANDROID_HOME#" \
  -e "s#^unity.androidNdkPath=.*#unity.androidNdkPath=$NDK_HOME#" \
  -e "s#^unity.jdkPath=.*#unity.jdkPath=$JAVA_HOME#" \
  "$PROJECT/gradle.properties"
if [ "${WITHOUT_ANDROIDX:-0}" = "1" ]; then
  sed -i '' -e '/^android.useAndroidX=/d' -e '/^android.enableJetifier=/d' "$PROJECT/gradle.properties"
fi
find "$PROJECT" -name build.gradle -maxdepth 3 -exec sed -i '' "s#ndkPath \".*\"#ndkPath \"$NDK_HOME\"#" {} +

GRADLE_VERSION="$(sed -n 's#.*gradle-\([0-9.]*\)-bin.zip#\1#p' "$PROJECT/gradle/wrapper/gradle-wrapper.properties")"
GRADLE_HOME_DIR="$BUILD/gradle/gradle-$GRADLE_VERSION"
if [ ! -x "$GRADLE_HOME_DIR/bin/gradle" ]; then
  curl -fsSL "https://services.gradle.org/distributions/gradle-$GRADLE_VERSION-bin.zip" -o "$BUILD/downloads/gradle-$GRADLE_VERSION.zip"
  mkdir -p "$BUILD/gradle"
  unzip -q -o "$BUILD/downloads/gradle-$GRADLE_VERSION.zip" -d "$BUILD/gradle"
fi

"$GRADLE_HOME_DIR/bin/gradle" -p "$PROJECT" -g "$BUILD/gradle-home" \
  --no-daemon --console=plain --warning-mode=summary "${TASKS[@]}"
