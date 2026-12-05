"""Drives Stockfish via the UCI protocol. Port of src/Stockfish.cs.

Where Stockfish is looked for, in this order:
  1. linux/engine/stockfish/stockfish*  (shipped next to the app)
  2. "stockfish" on the PATH            (e.g. installed with apt install stockfish)
  3. ../engine/stockfish.exe            (Windows, for testing during development)
"""
from __future__ import annotations

import glob
import os
import shutil
import subprocess
import sys
import threading
from typing import Optional

from . import rules
from .rules import Move, Position

_HERE = os.path.dirname(os.path.abspath(__file__))
_APP = os.path.dirname(_HERE)

_proc: Optional[subprocess.Popen] = None
_lock = threading.RLock()


def exe_path() -> Optional[str]:
    for f in sorted(glob.glob(os.path.join(_APP, "engine", "stockfish", "stockfish*"))):
        if os.path.isfile(f) and not f.endswith((".txt", ".md")):
            if sys.platform != "win32" and not os.access(f, os.X_OK):
                try:
                    os.chmod(f, 0o755)
                except OSError:
                    continue
            if sys.platform != "win32" or f.endswith(".exe"):
                return f
    found = shutil.which("stockfish")
    if found:
        return found
    if sys.platform == "win32":   # the Windows version's Stockfish (windows\engine\stockfish.exe)
        for win in (os.path.join(os.path.dirname(_APP), "windows", "engine", "stockfish.exe"),
                    os.path.join(os.path.dirname(_APP), "engine", "stockfish.exe")):
            if os.path.isfile(win):
                return win
    return None


def available() -> bool:
    return exe_path() is not None


def _send(cmd: str) -> None:
    _proc.stdin.write(cmd + "\n")
    _proc.stdin.flush()


def _read() -> str:
    line = _proc.stdout.readline()
    if not line:
        raise IOError("Stockfish has exited")
    return line.strip()


def _wait_for(prefix: str) -> str:
    while True:
        line = _read()
        if line.startswith(prefix):
            return line


def _ensure_started() -> None:
    global _proc
    if _proc is not None and _proc.poll() is None:
        return
    path = exe_path()
    if path is None:
        raise IOError("Stockfish not found")
    flags = subprocess.CREATE_NO_WINDOW if sys.platform == "win32" else 0
    _proc = subprocess.Popen([path], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                             stderr=subprocess.DEVNULL, text=True, bufsize=1,
                             creationflags=flags)
    _send("uci")
    _wait_for("uciok")
    _send("setoption name Threads value 2")
    _send("setoption name Hash value 64")


def square_name(sq: int) -> str:
    return chr(ord("a") + sq % 8) + str(8 - sq // 8)


def move_name(m: Move) -> str:
    s = square_name(m.frm) + square_name(m.to)
    if m.promo:
        s += "  nbrq"[m.promo]  # 2=n, 3=b, 4=r, 5=q
    return s


def _position_command(history: list, idx: int) -> str:
    cmd = "position fen " + history[0].to_fen()
    if idx > 0:
        cmd += " moves " + " ".join(
            move_name(Move(p.last_from, p.last_to, p.last_promo)) for p in history[1:idx + 1])
    return cmd


def _find(p: Position, name: str) -> Move:
    for m in rules.legal_moves(p):
        if move_name(m) == name:
            return m
    raise ValueError("Unknown move from Stockfish: " + name)


def _score(tokens: list, i: int) -> Optional[int]:
    """Score after tokens[i] == 'score'; mates as +/-(10000 - moves to mate)."""
    try:
        v = int(tokens[i + 2])
    except (IndexError, ValueError):
        return None
    if tokens[i + 1] == "mate":
        return 10000 - v if v > 0 else -10000 - v
    return v


def best_move(history: list, idx: int, elo: int, move_time_ms: int) -> Move:
    """elo >= 3200 -> full strength, otherwise UCI_Elo (1320..3190)."""
    with _lock:
        _ensure_started()
        limit = elo < 3200
        _send("setoption name UCI_LimitStrength value " + ("true" if limit else "false"))
        if limit:
            _send("setoption name UCI_Elo value " + str(max(1320, min(3190, elo))))
        _send(_position_command(history, idx))
        _send("isready")
        _wait_for("readyok")
        _send(f"go movetime {move_time_ms}")
        best = _wait_for("bestmove").split()[1]
        return _find(history[idx], best)


def evaluate(history: list, idx: int, search_moves: Optional[list], depth: int) -> int:
    """Full-strength evaluation in centipawns from the side to move at history[idx].
    With search_moves, only those moves are considered (searchmoves)."""
    with _lock:
        _ensure_started()
        _send("setoption name UCI_LimitStrength value false")
        _send(_position_command(history, idx))
        _send("isready")
        _wait_for("readyok")
        go = f"go depth {depth}"
        if search_moves:
            go += " searchmoves " + " ".join(move_name(m) for m in search_moves)
        _send(go)
        score = 0
        while True:
            line = _read()
            if line.startswith("bestmove"):
                return score
            t = line.split()
            if "score" in t:
                s = _score(t, t.index("score"))
                if s is not None:
                    score = s


def top_moves(history: list, idx: int, count: int, depth: int) -> list:
    """The best few moves with their scores (centipawns, side to move), using MultiPV."""
    with _lock:
        _ensure_started()
        _send("setoption name UCI_LimitStrength value false")
        _send(f"setoption name MultiPV value {count}")
        _send(_position_command(history, idx))
        _send("isready")
        _wait_for("readyok")
        _send(f"go depth {depth}")
        lines = {}
        while True:
            line = _read()
            if line.startswith("bestmove"):
                break
            if not line.startswith("info") or "bound" in line:
                continue
            t = line.split()
            if "score" not in t or "pv" not in t:
                continue
            s = _score(t, t.index("score"))
            at = t.index("pv")
            pv = int(t[t.index("multipv") + 1]) if "multipv" in t else 1
            if s is not None and at + 1 < len(t):
                lines[pv] = (t[at + 1], s)
        _send("setoption name MultiPV value 1")
        legal = {move_name(m): m for m in rules.legal_moves(history[idx])}
        result = [(legal[n], s) for n, s in lines.values() if n in legal]
        result.sort(key=lambda x: -x[1])
        return result


def shutdown() -> None:
    global _proc
    try:
        if _proc is not None and _proc.poll() is None:
            _send("quit")
            try:
                _proc.wait(0.5)
            except subprocess.TimeoutExpired:
                _proc.kill()
    except OSError:
        pass
    if _proc is not None:
        for pipe in (_proc.stdin, _proc.stdout):
            try:
                if pipe:
                    pipe.close()
            except OSError:
                pass
    _proc = None
