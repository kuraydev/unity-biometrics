# Changelog

## Unreleased

- Added an agent integration path: an "Integrate with an AI agent" section at the top of the README with a copy-paste prompt, `Documentation~/agent-integration.md` (a step-by-step guide for coding agents), `llms.txt` and `AGENTS.md`. `Tools~/package_check.py` fails when the README's agent section points at a missing guide or `llms.txt` links to a missing file.

- Breaking: the package id is now `com.unitybiometrics` (was `com.kuraydev.biometrics`), the C# namespace and assembly names are `UnityBiometrics` (was `Kuraydev.Biometrics`), and the Android Java package is `com.unitybiometrics` (was `com.kuraydev.biometrics`). The Android library folder is `UnityBiometrics.androidlib`, the iOS plugin and its symbols use the `UB` prefix, and the example bundle id is `com.unitybiometrics.example`. Update `Packages/manifest.json`, `using` directives, assembly definition references and any ProGuard rules that name the old package.
- Breaking: `BiometricFailureReason` is now `Cancelled`, `Fallback`, `Lockout`, `Unavailable`, `Unsupported`, `Timeout`, `Busy`, `Error`, the same set as react-native-biometrics-kit. `Invalidated` and `KeyMissing` are removed; a key-bound `AuthenticateAsync` reports them as `Error` with a message, and `GetEnrollmentKeyStatusAsync` still returns `Invalidated` / `Missing`.
- A prompt that never answers resolves `Timeout` (was `Error`); a second prompt resolves `Busy` (was `Error`).
- Android 9 and 10 resolve `Unsupported` for `Strength = Strong` with `AllowDeviceCredential`.
- Android honours `CancelLabel`: the negative button resolves `Fallback` with a `FallbackLabel` and `Cancelled` with a `CancelLabel` or none.
- Key names must match `[A-Za-z0-9._-]{1,128}` on C#, iOS and Android.
- `CreateEnrollmentKeyAsync` ignores `Strength` and `AllowDeviceCredential`.
- Added `IsEnrollmentKeyValidAsync`.
- iOS maps `LAErrorInvalidContext` to `Cancelled`.
- The Biometrics Demo sample is a UI Toolkit screen instead of IMGUI: one biometric ring that shows the latest result, weak and passcode options, an enrollment-key card, a history sheet, light and dark themes, and Inter / JetBrains Mono fonts (OFL). It needs the UI Elements module.
- The example project links the whole `Samples~/BiometricsDemo` folder and adds a **Capture Screens** menu that saves every demo state as a PNG, and a **Capture Motion** menu that records the demo flows as frame sequences.
- README rewritten with animations and stills in `Documentation~/media`; `Tools~/package_check.py` verifies the files it references exist.

## 0.1.0

- First release.
- `GetAvailabilityAsync`, `AuthenticateAsync`, `CreateEnrollmentKeyAsync`, `GetEnrollmentKeyStatusAsync`, `DeleteEnrollmentKeyAsync`, `Cancel`.
- Strong biometrics only by default; weak biometrics (Android) and the device passcode / PIN are opt-in.
- Typed results that never throw, a timeout guard and main-thread delivery.
- Enrollment-bound keys under a caller-supplied name, invalidated when biometric enrollment changes.
- iOS: LocalAuthentication plugin, enrollment snapshot in the Keychain, `NSFaceIDUsageDescription` post-process step.
- Android: `BiometricPrompt` hosted in the package's own transparent activity, Keystore key invalidated by biometric enrollment.
- Editor and unsupported platforms: configurable stub backend.
- Biometrics Demo sample.
