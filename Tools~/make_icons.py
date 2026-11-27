import os
import shutil
import subprocess
import sys
import tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OUT = os.path.join(ROOT, "Samples~", "BiometricsDemo", "Resources", "BiometricsDemo", "Icons")
CHROME = os.environ.get("CHROME", "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome")
SIZE = 192

PATHS = {
    "faceid": '<path d="M4 8V6a2 2 0 0 1 2-2h2M16 4h2a2 2 0 0 1 2 2v2M20 16v2a2 2 0 0 1-2 2h-2M8 20H6a2 2 0 0 1-2-2v-2"/><path d="M9 9.5v1M15 9.5v1M12 9.5v3.5h-1"/><path d="M9 15.5c1.6 1.3 4.4 1.3 6 0"/>',
    "fingerprint": '<path d="M6.5 18.5c1-2 1.5-4 1.5-6.5a4 4 0 0 1 8 0c0 1.2-.1 2.4-.3 3.5"/><path d="M12 12c0 3-.8 5.8-2.3 8"/><path d="M15 19.5c.3-.7.6-1.5.8-2.3"/><path d="M4.5 15c.3-1 .5-2 .5-3a7 7 0 0 1 12.2-4.7"/><path d="M19 10.5c.2 1.3.1 2.6 0 3.5"/>',
    "key": '<circle cx="8" cy="15" r="4"/><path d="M11 12l8-8M16 7l2 2M14 9l2 2"/>',
    "check": '<path d="M5 12.5l4.5 4.5L19 7.5"/>',
    "x": '<path d="M6.5 6.5l11 11M17.5 6.5l-11 11"/>',
    "alert": '<path d="M12 4.5l8.5 15h-17z"/><path d="M12 10v4M12 16.8v.2"/>',
    "trash": '<path d="M5 7h14M10 7V5h4v2M7 7l1 12h8l1-12"/>',
    "plus": '<path d="M12 5v14M5 12h14"/>',
    "search": '<circle cx="11" cy="11" r="6"/><path d="M15.5 15.5L20 20"/>',
    "info": '<circle cx="12" cy="12" r="8.5"/><path d="M12 11v5M12 8v.2"/>',
    "chev": '<path d="M10 6l6 6-6 6"/>',
    "clock": '<circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 2"/>',
    "dash": '<path d="M7 12h10"/>',
    "list": '<path d="M8 7h11M8 12h11M8 17h11M4.5 7h.01M4.5 12h.01M4.5 17h.01"/>',
    "moon": '<path d="M19.5 14.5A8 8 0 0 1 9.5 4.5a8 8 0 1 0 10 10z"/>',
    "sun": '<circle cx="12" cy="12" r="4"/><path d="M12 2.5v2M12 19.5v2M2.5 12h2M19.5 12h2M5.3 5.3l1.4 1.4M17.3 17.3l1.4 1.4M5.3 18.7l1.4-1.4M17.3 6.7l1.4-1.4"/>',
}

ICONS = [(name, name, 2.0) for name in PATHS] + [
    ("faceid-thin", "faceid", 1.4),
    ("fingerprint-thin", "fingerprint", 1.4),
    ("check-heavy", "check", 3.0),
]


def page(shape, stroke):
    return (
        "<!doctype html><html><head><style>html,body{margin:0;background:transparent}svg{display:block}</style></head><body>"
        '<svg width="%d" height="%d" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="%s" '
        'stroke-linecap="round" stroke-linejoin="round">%s</svg></body></html>' % (SIZE, SIZE, stroke, shape)
    )


def main():
    os.makedirs(OUT, exist_ok=True)
    work = tempfile.mkdtemp()
    try:
        for name, shape, stroke in ICONS:
            html = os.path.join(work, name + ".html")
            with open(html, "w") as handle:
                handle.write(page(PATHS[shape], stroke))
            target = os.path.join(OUT, name + ".png")
            subprocess.run(
                [
                    CHROME,
                    "--headless=new",
                    "--disable-gpu",
                    "--hide-scrollbars",
                    "--force-device-scale-factor=1",
                    "--default-background-color=00000000",
                    "--user-data-dir=" + os.path.join(work, "profile"),
                    "--window-size=%d,%d" % (SIZE, SIZE),
                    "--screenshot=" + target,
                    "file://" + html,
                ],
                check=True,
                stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL,
            )
            print("wrote " + os.path.relpath(target, ROOT))
    finally:
        shutil.rmtree(work, ignore_errors=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
