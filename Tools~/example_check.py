import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
EXAMPLE = os.path.join(ROOT, "Example~")
errors = []


def read(relative):
    with open(os.path.join(EXAMPLE, relative), encoding="utf-8") as handle:
        return handle.read()


def check_yaml_text(relative, text):
    if not text.startswith("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"):
        errors.append("bad YAML header: " + relative)
    if "\t" in text:
        errors.append("tab in YAML: " + relative)
    for number, line in enumerate(text.splitlines(), 1):
        if line.strip() and (len(line) - len(line.lstrip(" "))) % 2:
            errors.append("odd indent in %s:%d" % (relative, number))
    try:
        import yaml
    except ImportError:
        return
    body = "\n".join(l for l in text.splitlines() if not l.startswith("%"))
    body = re.sub(r"^--- !u!\d+ &\d+", "---", body, flags=re.MULTILINE)
    try:
        list(yaml.safe_load_all(body))
    except yaml.YAMLError as exc:
        errors.append("YAML parse error in %s: %s" % (relative, exc))


manifest = json.loads(read("Packages/manifest.json"))
dependencies = manifest.get("dependencies", {})
target = dependencies.get("com.kuraydev.biometrics", "")
if not target.startswith("file:"):
    errors.append("manifest must reference the package by file:")
else:
    resolved = os.path.normpath(os.path.join(EXAMPLE, "Packages", target[len("file:"):]))
    if resolved != ROOT:
        errors.append("manifest path resolves to %s, expected %s" % (resolved, ROOT))
for module in ("com.unity.modules.imgui", "com.unity.modules.androidjni", "com.unity.modules.uielements"):
    if module not in dependencies:
        errors.append("manifest missing " + module)

if not re.match(r"^m_EditorVersion: 6000\.\d+\.\d+f\d+\n", read("ProjectSettings/ProjectVersion.txt")):
    errors.append("ProjectVersion.txt must name a Unity 6 editor")

settings = read("ProjectSettings/ProjectSettings.asset")
check_yaml_text("ProjectSettings/ProjectSettings.asset", settings)
for needle in (
    "Android: com.kuraydev.biometricsexample",
    "iPhone: com.kuraydev.biometricsexample",
    "AndroidMinSdkVersion: 25",
    "AndroidTargetArchitectures: 2",
):
    if needle not in settings:
        errors.append("ProjectSettings.asset missing " + needle)
if not re.search(r"scriptingBackend:\n    Android: 1\n", settings):
    errors.append("Android must use IL2CPP")

build = read("ProjectSettings/EditorBuildSettings.asset")
check_yaml_text("ProjectSettings/EditorBuildSettings.asset", build)

guids = {}
for directory, folders, files in os.walk(os.path.join(EXAMPLE, "Assets"), followlinks=True):
    for name in folders + files:
        full = os.path.join(directory, name)
        relative = os.path.relpath(full, EXAMPLE)
        if name.endswith(".meta"):
            base = full[: -len(".meta")]
            if not os.path.lexists(base):
                errors.append("orphan meta: " + relative)
            continue
        meta = full + ".meta"
        if not os.path.exists(meta):
            errors.append("missing meta: " + relative)
            continue
        text = open(meta, encoding="utf-8").read()
        match = re.search(r"^guid: ([0-9a-f]{32})$", text, re.MULTILINE)
        if not match:
            errors.append("bad guid: " + relative + ".meta")
            continue
        if match.group(1) in guids:
            errors.append("duplicate guid %s: %s and %s" % (match.group(1), relative, guids[match.group(1)]))
        guids[match.group(1)] = relative
        if os.path.isdir(full) and "folderAsset: yes" not in text:
            errors.append("folder meta without folderAsset: " + relative)
        if full.endswith(".unity"):
            check_yaml_text(relative, open(full, encoding="utf-8").read())

scenes = re.findall(r"- enabled: 1\n    path: (\S+)\n    guid: ([0-9a-f]{32})", build)
if not scenes:
    errors.append("no scene in EditorBuildSettings")
for path, guid in scenes:
    if guids.get(guid) != path:
        errors.append("build scene %s does not match guid %s" % (path, guid))
    if not os.path.isfile(os.path.join(EXAMPLE, path)):
        errors.append("build scene missing: " + path)

demo = os.path.join(EXAMPLE, "Assets", "BiometricsDemo")
shared = os.path.join(ROOT, "Samples~", "BiometricsDemo")
if not os.path.islink(demo) or os.path.realpath(demo) != os.path.realpath(shared):
    errors.append("Assets/BiometricsDemo must be a symlink to Samples~/BiometricsDemo")
for name in ("BiometricsDemo.uxml", "BiometricsDemo.uss", "BiometricsDemoTheme.tss"):
    if not os.path.isfile(os.path.join(shared, "Resources", "BiometricsDemo", name)):
        errors.append("sample resource missing: " + name)

for error in errors:
    print(error)
print("example check: %d assets, %d problems" % (len(guids), len(errors)))
sys.exit(1 if errors else 0)
