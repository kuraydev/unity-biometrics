# AGENTS.md

Guidance for AI agents working on or with this repository.

## Integrating the package into a Unity project

Read `Documentation~/agent-integration.md` and follow it. It covers preconditions, install, what the package configures, usage, decision rules and the verification checklist. `llms.txt` is the index.

## Working on this repo

`com.unitybiometrics` is a Unity 6 UPM package (namespace `UnityBiometrics`) that wraps iOS LocalAuthentication and Android `BiometricPrompt`.

| Path | Contents |
| --- | --- |
| `Runtime/` | C# runtime: static API, client, types, mapping, platform bridges, Editor stub |
| `Editor/` | Settings asset and the iOS `Info.plist` and Android `gradle.properties` post-process steps |
| `Plugins/iOS/` | `UBBiometrics.mm` |
| `Plugins/Android/UnityBiometrics.androidlib/` | Android library: Java bridge, helper activity, manifest |
| `Tests/Editor/` | NUnit tests that run in the Test Runner and on .NET |
| `Tests~/` | Test harnesses for .NET and Android |
| `Samples~/BiometricsDemo/` | The UI Toolkit demo sample |
| `Example~/` | A full Unity project that builds the demo |
| `Documentation~/` | The agent integration guide and the README media |
| `Tools~/` | Verification scripts |

## Verify

```
bash Tools~/verify.sh
```

It checks the package layout, the example project, the iOS plugin, the C# code and tests, and the Android library. Documentation-only changes are covered by `python3 Tools~/package_check.py`.

## Rules

- Every asset and folder outside a `~` folder needs a `.meta` with a stable, unique GUID. `python3 Tools~/package_check.py --write` creates missing ones; files inside `~` folders do not get a `.meta`.
- No code comments in `.cs`, `.java`, `.mm`, `.gradle`, `.xml`, `.pro`, `.sh`, `.py`, `.uss`, `.tss` or `.uxml` files. The check fails on them. Put rationale in the commit message.
- `Tools~/package_check.py` rejects certain product wording in `Runtime/`, `Editor/`, `Plugins/`, `Samples~/` and `package.json`. Read `BANNED_WORDS` in the script before adding text there.
- The README's agent section must point at guide files that exist; the check enforces it.
- Keep the guide in step with the sources: every type, option and behaviour it names must match `Runtime/` and `Editor/`.
- Do not claim device testing beyond what the README states.
- Conventional commits, no attribution trailers.
