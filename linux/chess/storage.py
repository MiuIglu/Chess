"""Where player data lives: never in the program folder or the repository.

Linux:   $XDG_CONFIG_HOME/Chess  (usually ~/.config/Chess)
Windows: %APPDATA%\\Chess        (shared with the Windows version, same file formats)
macOS:   ~/Library/Application Support/Chess
The folder can be overridden with the CHESS_DATA_DIR environment variable (used by the tests).
"""
from __future__ import annotations

import os
import sys


def data_dir() -> str:
    d = os.environ.get("CHESS_DATA_DIR")
    if not d:
        if sys.platform == "win32":
            d = os.path.join(os.environ.get("APPDATA", os.path.expanduser("~")), "Chess")
        elif sys.platform == "darwin":
            d = os.path.expanduser("~/Library/Application Support/Chess")
        else:
            base = os.environ.get("XDG_CONFIG_HOME") or os.path.expanduser("~/.config")
            d = os.path.join(base, "Chess")
    os.makedirs(d, exist_ok=True)
    return d


def path(name: str) -> str:
    return os.path.join(data_dir(), name)


def exists(name: str) -> bool:
    return os.path.isfile(path(name))


def read_text(name: str, default: str = "") -> str:
    try:
        with open(path(name), encoding="utf-8-sig") as f:
            return f.read()
    except OSError:
        return default


def write_text(name: str, text: str) -> None:
    try:
        with open(path(name), "w", encoding="utf-8") as f:
            f.write(text)
    except OSError:
        pass


def read_settings(name: str) -> dict:
    """Simple 'Key: value' files, as written by the Windows version."""
    out = {}
    for line in read_text(name).splitlines():
        if ":" in line:
            k, v = line.split(":", 1)
            out[k.strip()] = v.strip()
    return out


def write_settings(name: str, values: dict) -> None:
    write_text(name, "".join(f"{k}: {v}\n" for k, v in values.items()))
