<p align="center">
  <img src="Documentation~/media/banner.png" alt="unity-biometrics for Unity 6: Face ID, Touch ID and Android fingerprint in one call that never throws" width="100%">
</p>

<p align="center">
  <a href="./LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/License-MIT-green.svg?style=for-the-badge"></a>
  <a href="https://unity.com/"><img alt="Unity 6000.0+" src="https://img.shields.io/badge/Unity-6000.0%2B-black.svg?style=for-the-badge&logo=unity"></a>
  <a href="#-install"><img alt="Platform: iOS and Android" src="https://img.shields.io/badge/platform-iOS%20%7C%20Android-blue.svg?style=for-the-badge"></a>
</p>

<p align="center">Face ID, Touch ID, Optic ID and Android <code>BiometricPrompt</code> for Unity 6, as a Unity Package Manager package.<br>One typed result per prompt, enrollment-bound keys, a stub backend for the Editor.</p>

---

<p align="center">
  <img src="Documentation~/media/demo.gif" alt="Four chapters: one call shows the system prompt and returns a typed result; every failure is a typed reason; an enrollment-bound key is invalidated when a new face is added; install and integrate with an AI agent" width="100%">
  <br><sub><b>See how it works:</b> one call, a typed result, a typed reason for every failure, and enrollment-bound keys. The C# is the real API; the phone, the Face ID prompt and the Settings card are a sketch.</sub>
</p>

## 🌟 Highlights

- 🧬 **Strong biometrics by default**: weak biometrics (Android) and the device passcode / PIN are opt-in per call
- 🔎 **Availability**: is a biometric there, which kind, and if not, why
- 🛟 **Never throws**: every call resolves a typed result. A prompt that never answers resolves `Timeout` and is dismissed
- 🔑 **Enrollment-bound keys**: create a key under a name you choose (needs one successful scan), check that it is still valid, delete it. Adding a face or fingerprint in Settings invalidates it
- 🧵 **Main thread**: results are delivered on the Unity main thread, so `await` works in a `MonoBehaviour`
- 🧪 **Editor stub**: in the Editor and on other platforms a configurable stub answers, so you can build flows without a device
- 🧩 **No scene setup**: the Android helper activity, the permission, the `Info.plist` key and the Gradle flag are added by the package

## 🤔 Why

Native biometric prompts are two different APIs with different failure vocabularies. This package gives Unity one small async surface over both:

1. One `Task` per call that always completes, with the same nine failure reasons on both platforms, so a game branches on `Reason` instead of parsing platform errors.
2. Enrollment-bound keys, so a quick-unlock switch can turn itself off when someone adds a face or fingerprint after it was set up.
3. A stub backend, so the same code runs in the Editor.

It targets Unity 6 only. It has been run on one iPhone 12 by its author. On Android the example project has been exported from Unity 6 and built into an APK, but not run on a device or emulator yet; the rest is covered by compile and unit checks (see [Development](#-development)).

## 🤖 Integrate with an AI agent

Most developers will have a coding agent (Claude Code, Cursor, Codex, Copilot and similar) wire this in, so that is the first route. Give your agent this prompt:

```
Integrate the unity-biometrics package (com.unitybiometrics, https://github.com/kuraydev/unity-biometrics) into this Unity project. Read its agent integration guide first and follow it step by step. Fetch the guide from https://raw.githubusercontent.com/kuraydev/unity-biometrics/main/Documentation~/agent-integration.md. If you cannot fetch it, add "com.unitybiometrics": "https://github.com/kuraydev/unity-biometrics.git" to Packages/manifest.json, let Unity resolve packages, and read Library/PackageCache/com.unitybiometrics@*/Documentation~/agent-integration.md instead. When you finish, report the result of every item in the guide's verification checklist, and say which items you could not run.
```

Where the agent finds the guide:

| Pointer | When it works |
| --- | --- |
| `Library/PackageCache/com.unitybiometrics@<hash>/Documentation~/agent-integration.md` | After the package is in the project (for an embedded or local package, the folder under `Packages/` or the path in `manifest.json`) |
| `https://raw.githubusercontent.com/kuraydev/unity-biometrics/main/Documentation~/agent-integration.md` | The repo is private for now, so this URL works once it is public |

The agent adds the package to `Packages/manifest.json`, checks the Unity, Android and iOS preconditions, writes the calls with the app's own fallback path, and sets the Face ID text. To verify its work, check that the project compiles, that the Android and iOS player builds succeed, and read its checklist report. Real prompts still need a device or simulator, which the agent cannot check for you.

The rest of this README is the by-hand route, and the reference the guide points at.

## 📦 Install

Package Manager → **+** → **Add package from git URL**:

```
https://github.com/kuraydev/unity-biometrics.git
```

Or in `Packages/manifest.json`:

```json
"com.unitybiometrics": "https://github.com/kuraydev/unity-biometrics.git#v0.1.0"
```

| Requirement | Version |
| --- | --- |
| Unity | Unity 6 (6000.0) or newer |
| iOS | 13+ (Unity minimum) |
| Android | API 22+ to build, API 23+ for biometrics |

## 🛠️ Setup

### iOS

Nothing to do for a regular Unity iOS build. A post-process step adds `NSFaceIDUsageDescription` to the generated `Info.plist` when it is missing (iOS terminates the app the first time Face ID is evaluated without it).

To change the text, create **Assets → Create → UnityBiometrics → Biometrics Settings** and edit *Face ID Usage Description*, or untick *Add Face ID Usage Description* to manage the key yourself.

The plugin is `Plugins/iOS/UBBiometrics.mm`, compiled with ARC and linked against `LocalAuthentication` and `Security` through its import settings.

**Unity as a Library**: when Unity is embedded in another iOS app, the host app's `Info.plist` is the one iOS reads. The post-process step only edits Unity's generated project, so add `NSFaceIDUsageDescription` to the host app yourself.

### Android

Nothing to configure. The package ships an Android library (`Plugins/Android/UnityBiometrics.androidlib`) that declares:

- the `android.permission.USE_BIOMETRIC` permission,
- the `androidx.biometric:biometric:1.1.0` dependency,
- a transparent `com.unitybiometrics.BiometricsActivity` that hosts the prompt.

The prompt runs in that helper activity, so the current activity does not need to be a `FragmentActivity`. It works with `UnityPlayerActivity`, `UnityPlayerGameActivity`, and with Unity embedded in another Android app. Unity 6 already sets `android.useAndroidX=true` in the generated `gradle.properties`, and a Gradle post-process step adds it if a custom template dropped it. An app that embeds Unity must set it in its own root `gradle.properties`; without it the Gradle build stops with an AndroidX error naming `androidx.biometric`.

Use IL2CPP on Android. The package has no backend-specific code and builds with Mono too, but Unity's Mono backend only builds ARMv7, and Google Play requires ARM64.

## 🚀 Quick start

```csharp
using UnityBiometrics;

var availability = await Biometrics.GetAvailabilityAsync();
if (!availability.Available)
{
    Debug.Log($"No biometrics: {availability.Reason}");
    return;
}

var result = await Biometrics.AuthenticateAsync(new AuthenticateOptions
{
    Title = "Confirm it's you",
    Subtitle = "Unlock your saved settings",
    FallbackLabel = "Use password",
});

if (result.Success) Unlock();
else if (result.Reason == BiometricFailureReason.Fallback) ShowPasswordScreen();
```

## 📖 API

All members are on the static `Biometrics` class (namespace `UnityBiometrics`). `Biometrics.Default` is the underlying `BiometricsClient`; every method below except `SetNative` exists on it too.

```csharp
Task<Availability> GetAvailabilityAsync(BiometricStrength strength = BiometricStrength.Strong);
Task<BiometricResult> AuthenticateAsync(AuthenticateOptions options);
Task<BiometricResult> CreateEnrollmentKeyAsync(string keyName, AuthenticateOptions options);
Task<bool> IsEnrollmentKeyValidAsync(string keyName);
Task<EnrollmentKeyStatus> GetEnrollmentKeyStatusAsync(string keyName);
Task DeleteEnrollmentKeyAsync(string keyName);
void Cancel();
void SetNative(IBiometricsNative native);
```

None of the tasks fault. Await them from Unity code and the continuation runs on the main thread.

### `Availability`

| Member | Type | Notes |
| --- | --- | --- |
| `Available` | `bool` | |
| `BiometryType` | `BiometryType` | `FaceID`, `TouchID`, `OpticID`, `Fingerprint`, `Face`, `Iris`, `Multiple`, `None` |
| `Reason` | `AvailabilityReason?` | Set only when `Available` is `false` |

| `AvailabilityReason` | Meaning |
| --- | --- |
| `NotEnrolled` | Hardware is there, nothing enrolled (or no passcode set on iOS) |
| `NoHardware` | No biometric hardware |
| `Lockout` | Too many failed attempts (iOS reports this here) |
| `WeakOnly` | Android: only Class 2 (weak) biometrics while `Strong` was asked for |
| `Unknown` | Anything else, including Face ID denied for the app in Settings |

On Android `BiometryType` comes from the device's hardware features; `Multiple` means more than one is present, not that all of them are strong. `strength` is ignored on iOS.

### `AuthenticateOptions`

| Field | Default | iOS | Android |
| --- | --- | --- | --- |
| `Title` | required | `localizedReason` (with `Subtitle` on a second line) | Prompt title |
| `Subtitle` | `""` | Second line of the reason | Prompt subtitle |
| `FallbackLabel` | `""` | `localizedFallbackTitle`; empty hides the button | Negative button; tapping it resolves `Fallback` |
| `CancelLabel` | `""` | `localizedCancelTitle` | Negative button when `FallbackLabel` is empty (`"Cancel"` when both are empty); tapping it resolves `Cancelled` |
| `TimeoutMs` | `60000` | Timeout guard | Timeout guard |
| `Strength` | `Strong` | Ignored | `BIOMETRIC_STRONG` or `BIOMETRIC_WEAK` |
| `AllowDeviceCredential` | `false` | `deviceOwnerAuthentication` instead of `...WithBiometrics` | adds `DEVICE_CREDENTIAL`, no negative button |
| `EnrollmentKey` | `""` | Bind the prompt to an enrollment key | Bind the prompt to an enrollment key |

`TimeoutMs` of `0` or less means the default. When `AllowDeviceCredential` is on, tapping the fallback opens the system passcode screen instead of returning `Fallback`, and Android shows no negative button. On Android 9 and 10, `Strength = Strong` with `AllowDeviceCredential` resolves `Unsupported`. `EnrollmentKey` requires `Strength = Strong` and `AllowDeviceCredential = false`.

### `BiometricResult`

| Member | Type |
| --- | --- |
| `Success` | `bool` |
| `Reason` | `BiometricFailureReason?`, set when `Success` is `false` |
| `Message` | `string`, a platform diagnostic; do not branch on it or show it to users |

| `BiometricFailureReason` | When |
| --- | --- |
| `Cancelled` | The user or system dismissed the prompt, the app went to the background, `Cancel()` was called, or the key was deleted while its prompt was open |
| `Fallback` | The user tapped `FallbackLabel` |
| `Failed` | iOS: the face or finger was not recognised and the prompt closed. Android never returns it: a mismatch keeps the prompt open, and repeated mismatches end in `Lockout` |
| `Lockout` | Too many failed attempts (temporary or permanent) |
| `Unavailable` | No hardware, nothing enrolled, Face ID denied for the app, the requested authenticators cannot be used right now |
| `Unsupported` | Android 9 and 10 cannot show strong biometrics together with the device credential |
| `Timeout` | The prompt was not answered within `TimeoutMs`; it was dismissed |
| `Busy` | Another prompt is already open |
| `Error` | Invalid options or key name, an enrollment-bound key that is missing or invalidated (see `Message`), anything unexpected |

Only one prompt can be open at a time; a second call resolves `Busy`. The reasons are the same set the sibling react-native-biometrics-kit returns.

### Enrollment-bound keys

A key snapshots the biometric enrollment at the time it was created. It stays valid until a face or fingerprint is added or removed, then reports `Invalidated` from `GetEnrollmentKeyStatusAsync` once and is deleted.

```csharp
const string Key = "com.example.app.quickUnlock";

var created = await Biometrics.CreateEnrollmentKeyAsync(Key, new AuthenticateOptions { Title = "Turn on quick unlock" });

var status = await Biometrics.GetEnrollmentKeyStatusAsync(Key);

var result = await Biometrics.AuthenticateAsync(new AuthenticateOptions { Title = "Quick unlock", EnrollmentKey = Key });

await Biometrics.DeleteEnrollmentKeyAsync(Key);
```

| `EnrollmentKeyStatus` | Meaning |
| --- | --- |
| `Valid` | The key exists and enrollment has not changed |
| `Missing` | No key with this name (a half-present state is cleaned up and reported as missing) |
| `Invalidated` | Enrollment changed; the key was deleted by this call |
| `Unavailable` | It cannot be checked right now (for example the iOS Keychain is locked) or the name is invalid |

- `CreateEnrollmentKeyAsync` shows one strong-biometric prompt. On success it stores the snapshot; on failure or cancel an existing key with the same name is kept.
- `IsEnrollmentKeyValidAsync` is `true` while the key is `Valid`; `GetEnrollmentKeyStatusAsync` gives the detail. Neither shows a prompt.
- `CreateEnrollmentKeyAsync` ignores `Strength`, `AllowDeviceCredential` and `EnrollmentKey`.
- `AuthenticateAsync` with `EnrollmentKey` checks the key before the prompt and again after it, and resolves `Error` if the key is missing or enrollment changed (the key is deleted; the message says which).
- `DeleteEnrollmentKeyAsync` cancels a prompt that is open for the same key. A create that is still in flight for that key cannot store its key afterwards. If the timeout guard fires during a create, a success that still arrives later is rolled back.

Key names must match `[A-Za-z0-9._-]{1,128}`; anything else resolves `Error` (`Unavailable` / no-op for the status and delete calls). Use a reverse-DNS name you own.

How a key is stored:

| | iOS | Android |
| --- | --- | --- |
| Snapshot | `evaluatedPolicyDomainState` in a Keychain generic password, service = key name, account = `policyDomainState`, `kSecAttrAccessibleWhenUnlockedThisDeviceOnly` | AES-256-GCM key in `AndroidKeyStore`, alias = `<key name>.key.<uuid>`, `setUserAuthenticationRequired(true)`, `setInvalidatedByBiometricEnrollment(true)`, `AUTH_BIOMETRIC_STRONG` on API 30+ |
| Enabled flag | `NSUserDefaults` bool `<key name>.enabled` | `SharedPreferences` file `<key name>`, bool `enabled`, string `keyAlias` |

The `NSUserDefaults` flag sits next to the Keychain item because the Keychain survives app deletion and `NSUserDefaults` does not, so a reinstall starts without the key. On Android, a key-bound success is only reported after the cipher unlocked by the prompt actually encrypts.

### Sharing state with react-native-biometric-gate

An app that embeds Unity inside a React Native host can share one key between this package and [react-native-biometric-gate](https://github.com/kuraydev/react-native-biometric-gate). That library stores its state with the layout above under the fixed name `com.kuraydev.biometricgate`:

| Platform | react-native-biometric-gate storage |
| --- | --- |
| iOS | Keychain service `com.kuraydev.biometricgate`, account `policyDomainState`; `NSUserDefaults` key `com.kuraydev.biometricgate.enabled` |
| Android | `SharedPreferences` file `com.kuraydev.biometricgate`, keys `enabled` and `keyAlias`; Keystore alias prefix `com.kuraydev.biometricgate.key.` |

So pass `"com.kuraydev.biometricgate"` as the key name to opt in:

- `GetEnrollmentKeyStatusAsync("com.kuraydev.biometricgate")` is `Valid` exactly when the React Native `isEnabled()` is `true`.
- `CreateEnrollmentKeyAsync` / `DeleteEnrollmentKeyAsync` with that name are the React Native `enable()` / `disable()`.
- `AuthenticateAsync` with `EnrollmentKey = "com.kuraydev.biometricgate"` is the React Native `authenticate()`; an `Error` whose message says no enrollment key exists corresponds to its `notEnabled`.

Any other key name keeps the two libraries independent. The native code is namespaced (`com.unitybiometrics` Java package, `UBBiometrics` Objective-C class and `UBBiometrics_*` C symbols), so both libraries can be linked into the same app.

## 🧪 Editor and unsupported platforms

In the Editor and on platforms other than iOS and Android, `Biometrics` uses `StubBiometricsNative`. By default it reports Face ID as available and every prompt succeeds. Configure it to try other paths:

```csharp
var stub = new StubBiometricsNative
{
    Availability = new NativeAvailability(false, "none", "notEnrolled"),
    NextResult = new NativeResult(false, "fallback", null),
};
Biometrics.SetNative(stub);
stub.SetKeyStatus("com.example.app.quickUnlock", EnrollmentKeyStatus.Invalidated);
```

`NeverAnswers = true` holds every prompt open (to try the timeout guard and `Cancel()`); `CompletePending(...)` answers it later. Implement `IBiometricsNative` yourself to plug in any other backend, or build a `BiometricsClient` directly for tests.

## 🎛️ Sample

Package Manager → Biometrics → Samples → **Biometrics Demo** → Import. Add the `BiometricsDemo` component to any GameObject and enter Play Mode or build to a device. The component builds its own UI Toolkit panel at runtime (no scene setup, no PanelSettings asset), so the project needs the built-in **UI Elements** module, which Unity 6 enables by default.

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="Documentation~/media/screen-dark.png">
    <img src="Documentation~/media/screen-light.png" alt="The demo screen after a successful authentication, shown in the theme that matches your GitHub appearance" width="260">
  </picture>
</p>

<p align="center"><sub>The demo screen as a still, light or dark to match your GitHub theme, captured from <code>Example~</code> in the Unity 6 Editor with the stub backend.</sub></p>

- The big ring authenticates and then shows the latest result: a check, a cross, or a neutral or amber state for cancel, fallback, timeout and busy.
- The chip above it shows availability; tap it to check again and log the result.
- **Weak** (Android) and **Passcode / PIN** set `Strength` and `AllowDeviceCredential` for the next prompt.
- While a prompt is on screen the ring pulses and **Cancel prompt** calls `Biometrics.Cancel()`.
- The key card creates, checks, uses and deletes an enrollment-bound key and shows its status.
- **History** opens a bottom sheet with every call and its typed result.
- It follows the system light or dark appearance on iOS and Android until you tap the moon / sun button, which switches themes and remembers the choice.
- It honours reduced motion (iOS Reduce Motion, Android animator duration scale 0): the prompt halo holds still and the press, result and sheet animations snap. A small `Plugins/iOS/BiometricsDemoSystem.mm` in the sample reads the iOS settings; the package runtime does not include it.

The screen is `Resources/BiometricsDemo/BiometricsDemo.uxml` and `BiometricsDemo.uss`, set in Inter and JetBrains Mono (SIL Open Font License, licence files next to the fonts). The display logic lives in `BiometricsDemoModel.cs`, which has no Unity dependency.

A full Unity project that builds to a device with no setup lives in [`Example~`](Example~/README.md).

## 📱 Testing on devices

- **iOS Simulator**: Features → Face ID → Enrolled, then Matching / Non-matching Face during a prompt. Toggle Enrolled off and on to invalidate a key. The app must be code signed for the Keychain to work.
- **Android emulator**: set a PIN, add a fingerprint in Settings, then `adb -e emu finger touch 1` during a prompt. Add a second fingerprint to invalidate a key.

## 🧰 Development

The package's own checks run with `bash Tools~/verify.sh`:

- package layout: every asset and folder has a `.meta` with a stable, unique GUID,
- the iOS plugin compiles and links for device and simulator, and exports every entry point the C# side imports,
- the C# code compiles for iOS and Android against small Unity API stubs, and the NUnit tests in `Tests/Editor` pass on .NET,
- the Android library builds with AGP 8.3 (Unity 6) and AGP 7.4, and its JUnit tests pass.

`Tools~/package_check.py --write` creates `.meta` files for new assets. The example project lists the package under `testables`, so the tests in `Tests/Editor` run in the Unity Test Runner (EditMode) when `Example~` is open, or from the command line:

```
Unity -projectPath Example~ -runTests -testPlatform EditMode -testResults Build/editmode-results.xml
```

## 📄 License

MIT © [FreakyCoder](https://github.com/kuraydev)
