# Integration guide for AI agents

This file is written for a coding agent that is integrating `com.unitybiometrics` into a Unity project. Follow the steps in order. Every statement here was taken from the package sources in `Runtime/`, `Editor/` and `Plugins/`; if the installed package disagrees with this file, the installed sources win and you must say so in your report.

Package id `com.unitybiometrics`, namespace `UnityBiometrics`, Unity 6 only (`6000.0` or newer), iOS and Android. Everything else (Editor, standalone, WebGL) gets a stub backend.

## 1. Preconditions

Check each one and stop with a clear message if it fails. Do not work around a failed precondition.

| Check | Required | Where to look |
| --- | --- | --- |
| Unity version | 6000.0 or newer | `ProjectSettings/ProjectVersion.txt` |
| iOS target | iOS Build Support module installed, iOS 13 or newer | Unity Hub modules, Player Settings |
| Android target | Android Build Support module installed | Unity Hub modules |
| Android minimum API | 23 or newer for biometrics (the package builds at 22, biometrics need 23) | Player Settings, Other Settings, Minimum API Level |
| Scripting backend | iOS: IL2CPP, the only backend Unity has for iOS. Android: IL2CPP for ARM64. The package has no backend-specific code and a Mono player builds, but Unity's Mono backend only builds ARMv7, and Google Play requires 64-bit | Player Settings, Other Settings |

If the project targets only one platform, the other platform's checks do not apply. Ask the developer which platforms ship only when the project files do not make it clear.

## 2. Install

1. Open `Packages/manifest.json` and add this line to `dependencies`, keeping the JSON valid:

   ```json
   "com.unitybiometrics": "https://github.com/kuraydev/unity-biometrics.git#v0.1.0"
   ```

   Use the tag that matches the release the developer wants. Without a `#` suffix Unity tracks the default branch. For a local checkout use `"com.unitybiometrics": "file:../path/to/unity-biometrics"`.
2. Let Unity resolve the package (open the Editor, or run it in batch mode). Do not copy package files into `Assets/`.
3. Add nothing to the scene. There is no prefab and no component to place.

The package is private on GitHub until the maintainer makes it public. If the git URL fails to resolve with an authentication error, report that; do not substitute another source.

## 3. What the package configures by itself

Do not repeat any of this in the project.

| Platform | Done by the package |
| --- | --- |
| Android | `Plugins/Android/UnityBiometrics.androidlib` declares the `android.permission.USE_BIOMETRIC` permission, the `androidx.biometric:biometric:1.1.0` and `androidx.appcompat:appcompat:1.2.0` dependencies, and a transparent `com.unitybiometrics.BiometricsActivity` that hosts the prompt |
| Android | Unity 6 already writes `android.useAndroidX=true` to the generated `gradle.properties`; a Gradle post-process step (`IPostGenerateGradleAndroidProject`) appends it only when no such line exists, for example with a custom `gradleTemplate.properties` that drops it |
| iOS | `Plugins/iOS/UBBiometrics.mm` is compiled with ARC and linked against `LocalAuthentication` and `Security` through its import settings |
| iOS | A post-process step (`IPostprocessBuildWithReport`) adds `NSFaceIDUsageDescription` to the generated `Info.plist` when the key is missing |

The Android prompt runs in the helper activity, so the current activity does not have to be a `FragmentActivity`. It works with `UnityPlayerActivity`, `UnityPlayerGameActivity` and Unity embedded in another Android app.

### Setting the Face ID text

The default text is `This app uses Face ID to confirm it is you.` Change it by creating a settings asset with **Assets, Create, UnityBiometrics, Biometrics Settings** (a `BiometricsSettings` ScriptableObject, default file name `BiometricsSettings`), then editing `Face ID Usage Description`. Unticking `Add Face ID Usage Description` turns the post-process step off, and then you must manage the key yourself.

The step finds the asset anywhere in the project (`t:BiometricsSettings`); with no asset it uses the default text. A blank text falls back to the default. A key already present in `Info.plist` is never overwritten. Write a text that tells the user why the app asks, in the app's language; the default is a placeholder.

### Embedding host apps (Unity as a Library)

When Unity is embedded in a native host app, the post-process steps only edit Unity's generated project. The host app must add these itself:

- iOS host: `NSFaceIDUsageDescription` in the host app's `Info.plist`. Without it iOS terminates the app the first time Face ID is evaluated.
- Android host: `android.useAndroidX=true` must be in the host build's own root `gradle.properties`. The Unity-generated `gradle.properties` is not used by a host build, and without the flag the build fails at `checkReleaseDuplicateClasses` ("contains AndroidX dependencies, but the `android.useAndroidX` property is not enabled"), naming `androidx.biometric:biometric`. The permission, the dependencies and the helper activity come with the package's Android library.

## 4. Minimal correct usage

```csharp
using UnityBiometrics;
using UnityEngine;

public sealed class QuickUnlock : MonoBehaviour
{
    public async void Unlock()
    {
        var availability = await Biometrics.GetAvailabilityAsync();
        if (!availability.Available)
        {
            ShowPasswordScreen();
            return;
        }

        var result = await Biometrics.AuthenticateAsync(new AuthenticateOptions
        {
            Title = "Confirm it's you",
            Subtitle = "Unlock your saved settings",
            FallbackLabel = "Use password",
        });

        if (result.Success) OpenApp();
        else if (result.Reason == BiometricFailureReason.Cancelled) return;
        else ShowPasswordScreen();
    }

    void OpenApp() { }
    void ShowPasswordScreen() { }
}
```

Replace `OpenApp` and `ShowPasswordScreen` with the project's real flows. The `await` continues on the Unity main thread, so Unity APIs are safe afterwards.

Public surface, all static on `Biometrics` (the same methods, except `SetNative`, exist on `Biometrics.Default`, a `BiometricsClient`):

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

`Availability` has `Available`, `BiometryType` and `Reason` (an `AvailabilityReason?`, set only when unavailable). `BiometricResult` has `Success`, `Reason` (a `BiometricFailureReason?`, set only on failure) and `Message`. `AuthenticateOptions` fields: `Title` (required, not blank), `Subtitle`, `FallbackLabel`, `CancelLabel`, `TimeoutMs` (0 or less means 60000), `Strength` (`Strong` or `Weak`), `AllowDeviceCredential`, `EnrollmentKey`.

Enums:

- `BiometryType`: `None`, `FaceID`, `TouchID`, `OpticID`, `Fingerprint`, `Face`, `Iris`, `Multiple`.
- `AvailabilityReason`: `NotEnrolled`, `NoHardware`, `Lockout`, `WeakOnly`, `Unknown`.
- `BiometricFailureReason`: `Cancelled`, `Fallback`, `Failed`, `Lockout`, `Unavailable`, `Unsupported`, `Timeout`, `Busy`, `Error`.
- `EnrollmentKeyStatus`: `Valid`, `Missing`, `Invalidated`, `Unavailable`.

## 5. Decision rules

**Calls never throw.** The returned tasks do not fault. Do not wrap them in `try`/`catch` to handle biometric failures; branch on the result. A prompt that never answers resolves `Timeout` after `TimeoutMs` and is dismissed.

**Branch on `Reason`, never on `Message`.** `Message` is a platform diagnostic. Do not parse it and do not show it to users. A key-bound `AuthenticateAsync` reports a missing or invalidated key as `Error`; use `GetEnrollmentKeyStatusAsync` to tell the cases apart instead of reading the text.

**Always keep an app-owned fallback path.** Biometrics can be missing, not enrolled, locked out or denied. Every call site needs a route that works without them (a password, a PIN, a code entry).

| Reason | Typical handling |
| --- | --- |
| `Cancelled` | Stay put; the user, the system, the app going to the background, `Cancel()` or a key deletion ended the prompt |
| `Fallback` | The user tapped `FallbackLabel`; open the app's own alternative |
| `Failed` | iOS only: the face or finger was not recognised and the prompt closed; let the user try again or offer the fallback |
| `Lockout` | Too many failed attempts; offer the fallback |
| `Unavailable` | No hardware, nothing enrolled, Face ID denied for the app; offer the fallback |
| `Unsupported` | See below; change the options or offer the fallback |
| `Timeout` | Not answered within `TimeoutMs`; retry or offer the fallback |
| `Busy` | Another prompt is open; do not start a second one |
| `Error` | Invalid options or key name, a missing or invalidated key, anything unexpected |

**Defaults are strong biometrics, no device credential.** `Strength = Strong` and `AllowDeviceCredential = false`. Weak biometrics (Android Class 2) and the device passcode or PIN are opt-in per call. Do not turn them on unless the developer asked; they weaken what a success means. `Strength` is ignored on iOS.

**When `Unsupported` appears.** On Android 9 and 10, for `Strength = Strong` together with `AllowDeviceCredential = true`, because those versions cannot show that combination. Drop `AllowDeviceCredential`, use `Strength = Weak`, or route to the fallback. Do not retry the same options.

**`AllowDeviceCredential` side effects.** The fallback button opens the system passcode screen instead of returning `Fallback`, and Android shows no negative button.

**Labels.** `FallbackLabel` shows a button that resolves `Fallback`. `CancelLabel` is the Android negative button when `FallbackLabel` is empty (`Cancel` when both are empty) and resolves `Cancelled`.

**One prompt at a time.** A second call while one is open resolves `Busy`. Do not call from `Update`, and disable the trigger while a call is pending.

**Availability before offering the feature.** `GetAvailabilityAsync()` tells you whether to show a biometric option. `AvailabilityReason` values: `NotEnrolled`, `NoHardware`, `Lockout` (iOS reports lockout here), `WeakOnly` (Android, only weak biometrics while `Strong` was asked), `Unknown` (includes Face ID denied for the app).

### Enrollment keys

Use them when a quick-unlock setting must turn itself off after someone adds or removes a face or fingerprint.

```csharp
const string Key = "com.example.app.quickUnlock";

var created = await Biometrics.CreateEnrollmentKeyAsync(Key, new AuthenticateOptions { Title = "Turn on quick unlock" });
var status = await Biometrics.GetEnrollmentKeyStatusAsync(Key);
var result = await Biometrics.AuthenticateAsync(new AuthenticateOptions { Title = "Quick unlock", EnrollmentKey = Key });
await Biometrics.DeleteEnrollmentKeyAsync(Key);
```

- `CreateEnrollmentKeyAsync` shows one strong-biometric prompt and stores a snapshot of the current enrollment on success. A failed or cancelled create keeps an existing key with the same name. It ignores `Strength`, `AllowDeviceCredential` and `EnrollmentKey`.
- `GetEnrollmentKeyStatusAsync` and `IsEnrollmentKeyValidAsync` show no prompt. Status values: `Valid`, `Missing`, `Invalidated` (enrollment changed; the key is deleted by that call, so it reports `Invalidated` once and then `Missing`), `Unavailable` (cannot be checked now, or the name is invalid).
- `AuthenticateAsync` with `EnrollmentKey` requires `Strength = Strong` and `AllowDeviceCredential = false`, otherwise it resolves `Error`. It checks the key before and after the prompt and resolves `Error` when the key is missing or enrollment changed.
- When the status is `Invalidated` or `Missing`, turn the feature off in the app's own settings and send the user back to the fallback.
- `DeleteEnrollmentKeyAsync` also cancels an open prompt for the same key.

**Key-name rule.** A key name matches `[A-Za-z0-9._-]{1,128}`. Anything else resolves `Error` (`Unavailable` for the status call, a no-op for delete). Use a reverse-DNS name the app owns, for example `com.example.app.quickUnlock`. Do not build names from user input.

**Interop with react-native-biometric-gate.** Only when the app embeds Unity in a React Native host that also uses react-native-biometric-gate and the developer wants one shared state, use the fixed key name `com.kuraydev.biometricgate`. `GetEnrollmentKeyStatusAsync` is then `Valid` exactly when the React Native `isEnabled()` is `true`, create and delete are `enable()` and `disable()`, and `AuthenticateAsync` with that `EnrollmentKey` is `authenticate()`. For any other app use your own name so the two stay independent.

### Editor and stub backend

In the Editor and on any platform other than iOS and Android, `Biometrics` uses `StubBiometricsNative`: Face ID is reported available and every prompt succeeds. No device is needed to run flows, and nothing is verified about real hardware.

To exercise other paths, build a stub and install it with `Biometrics.SetNative`:

```csharp
var stub = new StubBiometricsNative
{
    Availability = new NativeAvailability(false, "none", "notEnrolled"),
    NextResult = new NativeResult(false, "fallback", null),
};
Biometrics.SetNative(stub);
stub.SetKeyStatus("com.example.app.quickUnlock", EnrollmentKeyStatus.Invalidated);
```

`NativeAvailability(available, biometryType, reason)` and `NativeResult(success, reason, message)` take the lowercase strings used by the native layer: biometry types `faceID`, `touchID`, `opticID`, `fingerprint`, `face`, `iris`, `multiple` (anything else is `None`); availability reasons `notEnrolled`, `noHardware`, `lockout`, `weakOnly` (anything else is `Unknown`); failure reasons `cancelled`, `fallback`, `lockout`, `unavailable`, `unsupported`, `timeout`, `busy` (anything else is `Error`).

`NeverAnswers = true` holds every prompt open so a test can exercise the timeout and `Cancel()`; `CompletePending(NativeResult)` answers it. `LastPrompt` and `CancelCount` record what the code asked. `SetNative` replaces the shared client, so call it before the code under test runs. For unit tests that should not touch shared state, build `new BiometricsClient(stub)` and pass it into the code instead of using the static class.

## 6. Common mistakes

- Wrapping calls in `try`/`catch` and treating a thrown exception as the failure path. Nothing is thrown.
- Branching on `Message`, or showing it to the user.
- Treating every `Success = false` as an error and forgetting that `Cancelled` is a normal outcome.
- Turning on `AllowDeviceCredential` or `Weak` by default.
- Combining `EnrollmentKey` with `AllowDeviceCredential = true` or `Strength = Weak`; that resolves `Error`.
- Using `Strong` with `AllowDeviceCredential` and not handling `Unsupported` on Android 9 and 10.
- Starting a second prompt before the first resolved (`Busy`).
- Using a key name with a space, a slash or more than 128 characters.
- Removing the app-owned fallback because the Editor stub always succeeds.
- Copying the package into `Assets/`, adding the Android permission or the Info.plist key by hand when the package already does it, or placing a component in the scene.
- Assuming a pass in the Editor says anything about a device.
- Forgetting `NSFaceIDUsageDescription` in an embedding iOS host app.

## 7. Verification checklist

Run each item and report the result of each one, with the command or Unity action you used. Mark anything you could not run as not run and say why; never mark it passed.

1. The package resolved: `Packages/manifest.json` has the entry and the Editor shows no package errors.
2. The project compiles in the Editor with no new errors or warnings from the new code.
3. A play-mode or edit-mode run of the new flow with the stub backend, covering success, `Fallback`, one other failure (set `NextResult`) and the unavailable path (set `Availability`).
4. An Android player build succeeds (Android Build Support installed, minimum API 23 or newer, IL2CPP with ARM64), and the merged manifest of the built project contains `android.permission.USE_BIOMETRIC`.
5. An iOS player build succeeds, and the generated Xcode project's `Info.plist` contains `NSFaceIDUsageDescription` with the intended text.
6. Every call site has a working non-biometric path.

Cannot be verified without a device or simulator, and must be reported as such: the real system prompt, a real enrollment change invalidating a key, lockout and timeout behaviour, Face ID permission denial, and `Unsupported` on Android 9 and 10. The package's author has run it on one iPhone 12. On Android the example project has been built into an APK (IL2CPP ARM64 and Mono ARMv7) but not run on a device or emulator yet. To try it, use the iOS Simulator (Features, Face ID, Enrolled, then Matching or Non-matching Face during a prompt) or an Android emulator with a PIN and a fingerprint set (`adb -e emu finger touch 1` during a prompt).

## 8. Sources to read when in doubt

- `Runtime/Biometrics.cs`: the static API.
- `Runtime/BiometricsClient.cs`: timeouts, `Busy`, never-throws delivery.
- `Runtime/BiometricsMapping.cs`: key-name and option validation, defaults.
- `Runtime/Types.cs`: the public types and enums.
- `Runtime/StubBiometricsNative.cs`: the Editor stub.
- `Editor/`: the post-process steps and `BiometricsSettings`.
- `Samples~/BiometricsDemo/BiometricsDemo.cs`: a complete caller.
