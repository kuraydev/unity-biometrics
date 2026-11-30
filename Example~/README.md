# Biometrics example project

A ready-to-build Unity project that shows the real Face ID, Touch ID and BiometricPrompt dialogs. It references the package in this repository by local path, and `Assets/BiometricsDemo` is a symlink to `Samples~/BiometricsDemo`, so the example and the package sample share one copy of the screen (C#, UXML, USS, fonts and icons). `Assets/Scripts/ExampleBootstrap.cs` adds the `BiometricsDemo` component when the scene loads, so the scene itself stays empty.

## Run it

1. In Unity Hub, **Add → Add project from disk** and pick this `Example~` folder. Use Unity 6 (6000.3.16f1 or newer).
2. **File → Build Settings**, switch to **Android** or **iOS**, then **Build And Run** with a device connected.
3. iOS: pick your signing team in Player Settings first. The `NSFaceIDUsageDescription` key is added to `Info.plist` by the package's post-process step.
4. Android: the bundle id is `com.unitybiometrics.example`, minimum API 25, IL2CPP, ARM64.
5. Or use the **Biometrics Example** menu (**Build iOS** / **Build Android**), which writes to `Build/`. Set `BIOMETRICS_EXAMPLE_TEAM` to your Apple team id to sign the iOS build automatically.
6. **Export Android Project** writes a Gradle project to `Build/AndroidProject` (IL2CPP, ARM64); **Export Android Project (Mono)** writes `Build/AndroidProjectMono` (Mono, ARMv7, because Unity's Mono backend has no ARM64 Android build). Both restore the Player Settings afterwards. Set `BIOMETRICS_EXAMPLE_STRIPPING` (for example `High`) to export with another managed stripping level. From the repository root, `bash Tools~/build-android-export.sh Example~/Build/AndroidProject` builds an exported project with its own Android SDK, NDK and Gradle under `.build`.

## What to try

- **The ring** shows the system prompt and then the result: a check with the time it took, or the failure reason with the platform message.
- **The availability chip** above the ring checks again and logs the biometric type or why it is unavailable.
- **Weak** (Android) and **Passcode / PIN** change the next prompt. Toggle them before tapping the ring.
- **Cancel prompt** replaces the options while a prompt is on screen and dismisses it.
- **Create**, **Status**, **Use key**, **Delete**: an enrollment-bound key. Enrol another face or fingerprint, then tap **Status** to see it invalidated.
- **History** opens every result in a bottom sheet; the row under the key card shows the latest one.
- **The moon / sun button** switches light and dark. Until you tap it, the screen follows the system appearance on iOS and Android.
- **Reduced motion**: with iOS Reduce Motion on, or the Android animator duration scale off, the halo holds still and transitions snap.

## Screens without a device

**Biometrics Example → Capture Screens** enters Play Mode with the stub backend, walks the screen through resting, prompt in flight, success, failure, history, unavailable and fingerprint in both themes, and writes 1170 × 2532 PNGs to `Build/Capture`.

**Biometrics Example → Capture Motion** records frame sequences of short flows (tap and succeed, a failed prompt, the history sheet, creating and checking a key, the theme switch) to `Build/Motion/<flow>` as numbered PNGs with a `list.txt` of frame times. The stub answers instantly, so each prompt is held open for 1.3 seconds before it is answered; set `CAPTURE_PROMPT_DELAY` (seconds) to change that. Encode them with `ffmpeg` and `img2webp` if you need a recording.

## Emulators

- **iOS Simulator**: Features → Face ID → Enrolled, then Matching Face or Non-matching Face while the prompt is open.
- **Android emulator**: Settings → set a PIN and add a fingerprint, then run `adb -e emu finger touch 1` while the prompt is open.

On Windows the `Assets/BiometricsDemo` symlink needs Developer Mode and `git config core.symlinks true`.
