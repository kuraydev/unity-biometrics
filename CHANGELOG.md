# Changelog

## Unreleased

- A key-bound `AuthenticateAsync` on an invalidated enrollment key now says "The enrollment key was invalidated by a biometric enrollment change" even after `GetEnrollmentKeyStatusAsync` has reported `Invalidated`, instead of "No enrollment key with this name". The reason stays `Error`. Android and iOS keep an invalidation marker until the key is created again or deleted.

## 0.1.0

- First release. Package `com.unitybiometrics`, namespace and assemblies `UnityBiometrics`, Unity 6.
- `GetAvailabilityAsync`, `AuthenticateAsync`, `CreateEnrollmentKeyAsync`, `IsEnrollmentKeyValidAsync`, `GetEnrollmentKeyStatusAsync`, `DeleteEnrollmentKeyAsync`, `Cancel`.
- Strong biometrics only by default; weak biometrics (Android) and the device passcode / PIN are opt-in.
- Typed results that never throw, with `BiometricFailureReason` `Cancelled`, `Fallback`, `Failed`, `Lockout`, `Unavailable`, `Unsupported`, `Timeout`, `Busy`, `Error`, the same set as react-native-biometrics-kit. A prompt that never answers resolves `Timeout`; a second prompt while one is open resolves `Busy`. Results are delivered on the main thread.
- Enrollment-bound keys under a caller-supplied name matching `[A-Za-z0-9._-]{1,128}`, invalidated when biometric enrollment changes. `CreateEnrollmentKeyAsync` ignores `Strength` and `AllowDeviceCredential`; a key-bound `AuthenticateAsync` reports an invalidated or missing key as `Error` with a message.
- iOS: LocalAuthentication plugin with the `UB` symbol prefix, enrollment snapshot in the Keychain, `NSFaceIDUsageDescription` post-process step, `LAErrorInvalidContext` mapped to `Cancelled`, `LAErrorAuthenticationFailed` (a face or finger that was not recognised) mapped to `Failed`.
- Android: `BiometricPrompt` hosted in the package's own transparent activity in the `com.unitybiometrics` Java package, Keystore key invalidated by biometric enrollment. The negative button resolves `Fallback` with a `FallbackLabel` and `Cancelled` with a `CancelLabel` or none. Android 9 and 10 resolve `Unsupported` for `Strength = Strong` with `AllowDeviceCredential`. Android never resolves `Failed`: a mismatch keeps the prompt open, and repeated mismatches end in `Lockout`.
- Editor and unsupported platforms: configurable stub backend.
- Biometrics Demo sample: a UI Toolkit screen with one biometric ring that shows the latest result, weak and passcode options, an enrollment-key card, a history sheet, light and dark themes that follow the system appearance until toggled, reduced-motion support, and Inter / JetBrains Mono fonts (OFL). It needs the UI Elements module.
- Example project in `Example~` that links the demo sample and adds **Capture Screens** and **Capture Motion** menus.
- Agent integration: an "Integrate with an AI agent" README section, `Documentation~/agent-integration.md`, `llms.txt` and `AGENTS.md`.
