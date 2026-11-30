import hashlib
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
PACKAGE_NAME = "com.unitybiometrics"
TAIL = "  userData: \n  assetBundleName: \n  assetBundleVariant: \n"

PLUGIN_HEAD = (
    "PluginImporter:\n"
    "  externalObjects: {}\n"
    "  serializedVersion: 2\n"
    "  iconMap: {}\n"
    "  executionOrder: {}\n"
    "  defineConstraints: []\n"
    "  isPreloaded: 0\n"
    "  isOverridable: 0\n"
    "  isExplicitlyReferenced: 0\n"
    "  validateReferences: 1\n"
    "  platformData:\n"
)

ANY_OFF = "  - first:\n      Any: \n    second:\n      enabled: 0\n      settings: {}\n"
EDITOR_OFF = "  - first:\n      Editor: Editor\n    second:\n      enabled: 0\n      settings:\n        DefaultValueInitialized: true\n"
ANDROID_ON = "  - first:\n      Android: Android\n    second:\n      enabled: 1\n      settings: {}\n"
ANDROID_OFF = "  - first:\n      Android: Android\n    second:\n      enabled: 0\n      settings: {}\n"
IOS_ON = (
    "  - first:\n      iPhone: iOS\n    second:\n      enabled: 1\n      settings:\n"
    "        AddToEmbeddedBinaries: false\n"
    "        CPU: AnyCPU\n"
    "        CompileFlags: -fobjc-arc\n"
    "        FrameworkDependencies: LocalAuthentication;Security;\n"
)

BANNED_WORDS = re.compile(r"\bgates?\b|parental|\bkids?\b|puzzle|grown-?ups?|biometricgate", re.IGNORECASE)
COMMENT_PATTERNS = {
    ".cs": re.compile(r"(^|[^:])//|/\*"),
    ".java": re.compile(r"(^|[^:])//|/\*"),
    ".mm": re.compile(r"(^|[^:])//|/\*"),
    ".gradle": re.compile(r"(^|[^:])//|/\*"),
    ".xml": re.compile(r"<!--"),
    ".pro": re.compile(r"^\s*#"),
    ".sh": re.compile(r"^\s*#(?!!)"),
    ".py": re.compile(r"^\s*#"),
    ".uss": re.compile(r"/\*|(^|[^:])//"),
    ".tss": re.compile(r"/\*|(^|[^:])//"),
    ".uxml": re.compile(r"<!--"),
}
BINARY = {".png", ".ttf", ".otf", ".jpg", ".asset"}


def guid_for(relative):
    return hashlib.md5((PACKAGE_NAME + "/" + relative).encode("utf-8")).hexdigest()


def inside_androidlib(relative):
    return ".androidlib/" in relative


def meta_body(relative, is_dir):
    name = os.path.basename(relative)
    extension = os.path.splitext(name)[1].lower()
    if is_dir and extension == ".androidlib":
        return "folderAsset: yes\n" + PLUGIN_HEAD + ANDROID_ON + ANY_OFF + EDITOR_OFF + TAIL
    if is_dir:
        return "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n" + TAIL
    if extension == ".cs":
        return (
            "MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n"
            "  executionOrder: 0\n  icon: {instanceID: 0}\n" + TAIL
        )
    if extension == ".asmdef":
        return "AssemblyDefinitionImporter:\n  externalObjects: {}\n" + TAIL
    if name == "package.json":
        return "PackageManifestImporter:\n  externalObjects: {}\n" + TAIL
    if extension == ".mm":
        return PLUGIN_HEAD + ANY_OFF + EDITOR_OFF + IOS_ON + TAIL
    if extension == ".java":
        return PLUGIN_HEAD + ANDROID_OFF + ANY_OFF + EDITOR_OFF + TAIL
    if extension in (".md", ".json", ".xml", ".txt"):
        return "TextScriptImporter:\n  externalObjects: {}\n" + TAIL
    return "DefaultImporter:\n  externalObjects: {}\n" + TAIL


def expected_meta(relative, is_dir):
    return "fileFormatVersion: 2\nguid: " + guid_for(relative) + "\n" + meta_body(relative, is_dir)


GENERATED_FOLDERS = {"node_modules", "Library", "Temp", "Logs", "UserSettings", "Build", "Builds"}


def hidden(name):
    return name.startswith(".") or name.endswith("~")


def assets():
    found = []
    for directory, folders, files in os.walk(ROOT):
        folders[:] = sorted(f for f in folders if not hidden(f))
        for folder in folders:
            found.append((os.path.relpath(os.path.join(directory, folder), ROOT), True))
        for name in sorted(files):
            if hidden(name) or name.endswith(".meta"):
                continue
            found.append((os.path.relpath(os.path.join(directory, name), ROOT), False))
    return found


def all_metas():
    metas = []
    for directory, folders, files in os.walk(ROOT):
        folders[:] = [f for f in folders if not hidden(f)]
        for name in files:
            if name.endswith(".meta"):
                metas.append(os.path.relpath(os.path.join(directory, name), ROOT))
    return metas


def write_metas():
    for relative, is_dir in assets():
        path = os.path.join(ROOT, relative + ".meta")
        if not os.path.exists(path):
            with open(path, "w", newline="\n") as handle:
                handle.write(expected_meta(relative, is_dir))


def tracked_sources():
    for directory, folders, files in os.walk(ROOT):
        folders[:] = [f for f in folders if not f.startswith(".") and f not in GENERATED_FOLDERS]
        for name in files:
            yield os.path.relpath(os.path.join(directory, name), ROOT)


def check():
    errors = []
    seen = {}
    expected = set()
    for relative, is_dir in assets():
        meta_path = relative + ".meta"
        expected.add(meta_path)
        full = os.path.join(ROOT, meta_path)
        if not os.path.exists(full):
            errors.append("missing meta: " + meta_path)
            continue
        content = open(full).read()
        match = re.search(r"^guid: ([0-9a-f]{32})$", content, re.MULTILINE)
        if not match:
            errors.append("bad guid: " + meta_path)
            continue
        guid = match.group(1)
        if guid in seen:
            errors.append("duplicate guid " + guid + ": " + meta_path + " and " + seen[guid])
        seen[guid] = meta_path
        if is_dir and "folderAsset: yes" not in content:
            errors.append("folder meta without folderAsset: " + meta_path)
    for meta in all_metas():
        if meta not in expected:
            errors.append("orphan meta: " + meta)

    manifest = json.load(open(os.path.join(ROOT, "package.json")))
    if manifest.get("name") != PACKAGE_NAME:
        errors.append("package.json name must be " + PACKAGE_NAME)
    if not re.match(r"^\d+\.\d+\.\d+$", manifest.get("version", "")):
        errors.append("package.json version must be semver")
    version = manifest.get("version", "")
    changelog = open(os.path.join(ROOT, "CHANGELOG.md"), encoding="utf-8").read()
    releases = re.findall(r"^## (\d+\.\d+\.\d+)", changelog, re.MULTILINE)
    if not releases or releases[0] != version:
        errors.append("CHANGELOG.md newest release must be " + version)
    for doc in ("README.md", os.path.join("Documentation~", "agent-integration.md")):
        text = open(os.path.join(ROOT, doc), encoding="utf-8").read()
        for pin in re.findall(r"unity-biometrics\.git#v([^\"'\s]+)", text):
            if pin != version:
                errors.append(doc + " pins v" + pin + " but package.json is " + version)
    for sample in manifest.get("samples", []):
        if not os.path.isdir(os.path.join(ROOT, sample["path"])):
            errors.append("sample path missing: " + sample["path"])

    for relative in tracked_sources():
        extension = os.path.splitext(relative)[1].lower()
        pattern = COMMENT_PATTERNS.get(extension)
        if pattern is None:
            continue
        for number, line in enumerate(open(os.path.join(ROOT, relative), encoding="utf-8"), 1):
            if extension in (".xml", ".uxml", ".pro", ".sh", ".py"):
                hit = pattern.search(line)
            else:
                hit = pattern.search(line.replace("http://", "").replace("https://", ""))
            if hit:
                errors.append("comment in " + relative + ":" + str(number))

    product = ["Runtime", "Editor", "Plugins", "Samples~"]
    for relative in tracked_sources():
        if relative.split(os.sep)[0] not in product or relative.endswith(".meta"):
            continue
        if os.path.splitext(relative)[1].lower() in BINARY:
            continue
        text = open(os.path.join(ROOT, relative), encoding="utf-8").read()
        if BANNED_WORDS.search(text):
            errors.append("product wording left in " + relative)
    description = manifest.get("description", "") + " " + manifest.get("displayName", "")
    if BANNED_WORDS.search(description):
        errors.append("product wording left in package.json")

    readme = open(os.path.join(ROOT, "README.md"), encoding="utf-8").read()
    for target in sorted(set(re.findall(r'(?:src|srcset)="([^"]+)"', readme))):
        if not target.startswith("http") and not os.path.isfile(os.path.join(ROOT, target)):
            errors.append("README references a missing file: " + target)
    section = re.search(r"^## [^\n]*AI agent[^\n]*\n(.*?)(?=^## )", readme, re.MULTILINE | re.DOTALL)
    if not section:
        errors.append("README has no AI agent section")
    else:
        guides = sorted(set(re.findall(r"Documentation~/[A-Za-z0-9._/-]+\.md", section.group(1))))
        if not guides:
            errors.append("README agent section does not point at a guide file")
        for guide in guides:
            if not os.path.isfile(os.path.join(ROOT, guide)):
                errors.append("README agent section points at a missing guide: " + guide)
        install = re.search(r"^## [^\n]*Install", readme, re.MULTILINE)
        if install and install.start() < section.start():
            errors.append("README agent section must come before Install")
    llms = os.path.join(ROOT, "llms.txt")
    if os.path.isfile(llms):
        for target in sorted(set(re.findall(r"\]\(([^)#]+)\)", open(llms, encoding="utf-8").read()))):
            if not target.startswith("http") and not os.path.exists(os.path.join(ROOT, target)):
                errors.append("llms.txt links to a missing file: " + target)
    media = os.path.join(ROOT, "Documentation~", "media")
    if os.path.isdir(media):
        for name in sorted(os.listdir(media)):
            if "Documentation~/media/" + name not in readme:
                errors.append("unused media file: " + name)
            if os.path.getsize(os.path.join(media, name)) > 5 * 1024 * 1024:
                errors.append("media file over 5 MB: " + name)

    for error in errors:
        print(error)
    print("package check: %d assets, %d problems" % (len(expected), len(errors)))
    return 1 if errors else 0


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "--write":
        write_metas()
    sys.exit(check())
