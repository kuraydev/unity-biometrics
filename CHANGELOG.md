# Changelog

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
