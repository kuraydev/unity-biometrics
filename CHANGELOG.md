# Changelog

## Unreleased

- Breaking: `BiometricFailureReason` is now `Cancelled`, `Fallback`, `Lockout`, `Unavailable`, `Unsupported`, `Timeout`, `Busy`, `Error`, the same set as react-native-biometrics-kit. `Invalidated` and `KeyMissing` are removed; a key-bound `AuthenticateAsync` reports them as `Error` with a message, and `GetEnrollmentKeyStatusAsync` still returns `Invalidated` / `Missing`.
- A prompt that never answers resolves `Timeout` (was `Error`); a second prompt resolves `Busy` (was `Error`).
- Android 9 and 10 resolve `Unsupported` for `Strength = Strong` with `AllowDeviceCredential`.
- Android honours `CancelLabel`: the negative button resolves `Fallback` with a `FallbackLabel` and `Cancelled` with a `CancelLabel` or none.
- Key names must match `[A-Za-z0-9._-]{1,128}` on C#, iOS and Android.
- `CreateEnrollmentKeyAsync` ignores `Strength` and `AllowDeviceCredential`.
- Added `IsEnrollmentKeyValidAsync`.
- iOS maps `LAErrorInvalidContext` to `Cancelled`.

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
