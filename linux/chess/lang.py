"""Translations, read from the same lang/*.txt files as the Windows version.

One line per text, columns separated by ¦:
  English¦Deutsch¦Français¦Español¦Italiano¦Türkçe¦Русский      ("\\n" = new line)
Numbers in a text are matched as placeholders, so "Level 3" finds "Level 12".
Port of src/Lang.cs.
"""
from __future__ import annotations

import glob
import os
import re
from typing import Callable, List

from . import storage

CODES = ("en", "de", "fr", "es", "it", "tr", "ru")
NAMES = ("English", "Deutsch", "Français", "Español", "Italiano", "Türkçe", "Русский")

_DIGITS = re.compile(r"\d+")
_SLOT = "\u0001"

code = "en"
_exact: dict = {}
_pattern: dict = {}
_listeners: List[Callable[[], None]] = []


def lang_dir() -> str:
    """linux/lang when packaged, otherwise the shared lang folder of the repository."""
    app = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    for d in (os.path.join(app, "lang"), os.path.join(os.path.dirname(app), "lang")):
        if os.path.isdir(d):
            return d
    return os.path.join(app, "lang")


def table_lines():
    for path in sorted(glob.glob(os.path.join(lang_dir(), "*.txt"))):
        with open(path, encoding="utf-8-sig") as f:
            for line in f:
                yield line.rstrip("\r\n")


def _unescape(s: str) -> str:
    return s.replace("\\n", "\n")


def _normalize(s: str):
    nums: list = []

    def repl(m: re.Match) -> str:
        # keep {0} placeholders of format strings
        a, b = m.start(), m.end()
        if a > 0 and s[a - 1] == "{" and b < len(s) and s[b] == "}":
            return m.group()
        nums.append(m.group())
        return _SLOT

    return _DIGITS.sub(repl, s), nums


def use(c: str) -> None:
    """Switch the language without saving the choice (used by the tests)."""
    global code, _exact, _pattern
    col = CODES.index(c) if c in CODES else 0
    code = CODES[col]
    _exact, _pattern = {}, {}
    if col == 0:
        return
    for line in table_lines():
        if not line or line[0] == "#":
            continue
        p = line.split("¦")
        if len(p) <= col or not p[col]:
            continue
        en, tr = _unescape(p[0]), _unescape(p[col])
        _exact[en] = tr
        ne, a = _normalize(en)
        nt, b = _normalize(tr)
        if a and len(a) == len(b):
            _pattern[ne] = nt


def load() -> None:
    use(storage.read_text("language.txt", "en").strip() or "en")


def is_chosen() -> bool:
    return storage.exists("language.txt")


def set_language(c: str) -> None:
    use(c)
    storage.write_text("language.txt", code)
    for fn in list(_listeners):
        fn()


def on_change(fn: Callable[[], None]) -> None:
    _listeners.append(fn)


def t(s: str) -> str:
    """Translate a text (unknown texts stay English)."""
    if not s or code == "en":
        return s
    if s in _exact:
        return _exact[s]
    k, nums = _normalize(s)
    if nums and k in _pattern:
        it = iter(nums)
        return "".join(next(it, "") if ch == _SLOT else ch for ch in _pattern[k])
    return s


def f(fmt: str, *args) -> str:
    """Translate a format string ({0}, {1} …), then fill in the values."""
    return t(fmt).format(*args)
