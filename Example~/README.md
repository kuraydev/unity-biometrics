# Biometrics example project

A ready-to-build Unity project that shows the real Face ID, Touch ID and BiometricPrompt dialogs. It references the package in this repository by local path and reuses `Samples~/BiometricsDemo/BiometricsDemo.cs` through a symlink, so there is one demo source.

## Run it

1. In Unity Hub, **Add → Add project from disk** and pick this `Example~` folder. Use Unity 6 (6000.3.16f1 or newer).
2. **File → Build Settings**, switch to **Android** or **iOS**, then **Build And Run** with a device connected.
3. iOS: pick your signing team in Player Settings first. The `NSFaceIDUsageDescription` key is added to `Info.plist` by the package's post-process step.
4. Android: the bundle id is `com.kuraydev.biometricsexample`, minimum API 25, IL2CPP, ARM64.
5. Or use the **Biometrics Example** menu (**Build iOS** / **Build Android**), which writes to `Build/`. Set `BIOMETRICS_EXAMPLE_TEAM` to your Apple team id to sign the iOS build automatically.

## What to try

- **Check availability** reports the biometric type or why it is unavailable.
- **Authenticate** shows the system prompt. Toggle weak biometrics (Android) and device passcode / PIN first to see each variant.
- **Create key**, **Check key**, **Authenticate with key**, **Delete key**: an enrollment-bound key. Enrol another face or fingerprint, then check the key to see it invalidated.
- **Cancel prompt** dismisses an open prompt. Every result is appended to the log at the bottom.

## Emulators

- **iOS Simulator**: Features → Face ID → Enrolled, then Matching Face or Non-matching Face while the prompt is open.
- **Android emulator**: Settings → set a PIN and add a fingerprint, then run `adb -e emu finger touch 1` while the prompt is open.

On Windows the `BiometricsDemo.cs` symlink needs Developer Mode and `git config core.symlinks true`.
