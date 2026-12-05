"""Sound effects, synthesized as WAV (no sound files in the app). Port of src/Sounds.cs.
Played with QtMultimedia when available; otherwise the app simply stays silent."""
from __future__ import annotations

import math
import os
import random
import struct
import tempfile
from typing import List, Optional

from . import theme

RATE = 22050
_players: dict = {}
played: List[str] = []   # names of the sounds played (for the tests)


def _add_tone(s: list, start: float, length: float, freq: float, vol: float) -> None:
    a, n = int(start * RATE), int(length * RATE)
    for i in range(n):
        if a + i >= len(s):
            break
        t = i / RATE
        env = min(1.0, i / (RATE * 0.005)) * math.exp(-t * 9)
        v = math.sin(2 * math.pi * freq * t) + 0.3 * math.sin(2 * math.pi * freq * 2 * t)
        s[a + i] += v * env * vol


def check_samples() -> list:
    """A bright two-note chime (B5, E6)."""
    s = [0.0] * int(RATE * 0.42)
    _add_tone(s, 0, 0.2, 988, 0.5)
    _add_tone(s, 0.11, 0.3, 1319, 0.45)
    return s


def capture_samples() -> list:
    """A short wooden "clack": noise burst + low knock."""
    n = int(RATE * 0.16)
    r = random.Random(5)
    s, lp = [], 0.0
    for i in range(n):
        t = i / RATE
        lp += (r.random() * 2 - 1 - lp) * 0.35
        click = lp * math.exp(-t * 60) * 0.9
        knock = (math.sin(2 * math.pi * 190 * t) * math.exp(-t * 28) * 0.7 +
                 math.sin(2 * math.pi * 420 * t) * math.exp(-t * 45) * 0.3)
        s.append(click + knock)
    return s


def wav_bytes(samples: list) -> bytes:
    data = b"".join(struct.pack("<h", int(max(-1.0, min(1.0, f * 0.8)) * 32767)) for f in samples)
    return (b"RIFF" + struct.pack("<I", 36 + len(data)) + b"WAVE" +
            b"fmt " + struct.pack("<IHHIIHH", 16, 1, 1, RATE, RATE * 2, 2, 16) +
            b"data" + struct.pack("<I", len(data)) + data)


def _player(name: str):
    if name in _players:
        return _players[name]
    p = None
    try:
        from PySide6.QtCore import QUrl
        from PySide6.QtMultimedia import QSoundEffect
        path = os.path.join(tempfile.gettempdir(), f"chess-{name}.wav")
        with open(path, "wb") as f:
            f.write(wav_bytes(check_samples() if name == "check" else capture_samples()))
        p = QSoundEffect()
        p.setSource(QUrl.fromLocalFile(path))
        p.setVolume(0.9)
    except Exception:  # no multimedia backend: silent
        p = None
    _players[name] = p
    return p


def _play(name: str) -> None:
    played.append(name)
    if os.environ.get("CHESS_MUTE"):
        return
    p = _player(name)
    if p is not None:
        try:
            p.play()
        except Exception:
            pass


def check() -> None:
    if theme.sound_check:
        _play("check")


def capture() -> None:
    if theme.sound_capture:
        _play("capture")


def preview_check() -> None:
    """For the "Test" buttons in the settings: plays even when switched off."""
    _play("check")


def preview_capture() -> None:
    _play("capture")
