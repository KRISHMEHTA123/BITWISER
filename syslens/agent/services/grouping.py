"""Process grouping and plain-language app name normalization."""

from __future__ import annotations

import os
import re

_APP_NAME_MAP: dict[str, str] = {
    "chrome": "Google Chrome",
    "google chrome": "Google Chrome",
    "google chrome helper": "Google Chrome",
    "chrome_crashpad_handler": "Google Chrome",
    "firefox": "Mozilla Firefox",
    "plugin-container": "Mozilla Firefox",
    "safari": "Safari",
    "com.apple.webkit.webcontent": "Safari",
    "com.apple.webkit.networking": "Safari",
    "msedge": "Microsoft Edge",
    "microsoft edge": "Microsoft Edge",
    "microsoft edge helper": "Microsoft Edge",
    "brave": "Brave Browser",
    "brave browser": "Brave Browser",
    "brave browser helper": "Brave Browser",
    "arc": "Arc Browser",
    "arc helper": "Arc Browser",
    "code": "VS Code",
    "code helper": "VS Code",
    "visual studio code": "VS Code",
    "electron": "Electron App",
    "slack": "Slack",
    "slack helper": "Slack",
    "discord": "Discord",
    "discord helper": "Discord",
    "spotify": "Spotify",
    "spotify helper": "Spotify",
    "zoom.us": "Zoom",
    "zoom": "Zoom",
    "teams": "Microsoft Teams",
    "node": "Node.js",
    "python": "Python",
    "python3": "Python",
    "python3.11": "Python",
    "python3.12": "Python",
    "python3.13": "Python",
    "python3.14": "Python",
    "docker": "Docker",
    "com.docker.backend": "Docker",
    "finder": "Finder",
    "terminal": "Terminal",
    "iterm2": "iTerm2",
    "windowserver": "macOS WindowServer",
    "kernel_task": "macOS Kernel",
    "launchd": "macOS System Launcher",
}

_HELPER_SUFFIX_RE = re.compile(
    r"\s*(?:\((?:renderer|gpu|plugin|utility|helper)\)|helper|renderer|worker|service|daemon|agent)$",
    re.IGNORECASE,
)


def normalize_app_group(name: str, exe: str | None = None) -> str:
    """Map a raw process name/executable path to a friendly app group name."""
    raw = name.strip()
    lowered = raw.lower()
    for ext in (".exe", ".app", ".bin"):
        if lowered.endswith(ext):
            lowered = lowered[: -len(ext)]

    if lowered in _APP_NAME_MAP:
        return _APP_NAME_MAP[lowered]

    # Check macOS .app bundle name in executable path (e.g. /Applications/Slack.app/...)
    if exe:
        parts = exe.replace("\\", "/").split("/")
        for part in parts:
            if part.lower().endswith(".app") and len(part) > 4:
                bundle = part[:-4]
                return _APP_NAME_MAP.get(bundle.lower(), bundle)

    cleaned = _HELPER_SUFFIX_RE.sub("", raw).strip()
    if cleaned and cleaned.lower() in _APP_NAME_MAP:
        return _APP_NAME_MAP[cleaned.lower()]

    if cleaned:
        return cleaned

    if exe:
        base = os.path.basename(exe)
        if base:
            return base

    return raw or "Unknown"
