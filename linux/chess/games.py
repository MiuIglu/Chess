"""Saved games: small text files in <data>/Games, same format as the Windows version.
Port of src/Storage.cs."""
from __future__ import annotations

import datetime as dt
import glob
import os
from typing import List, Optional

from . import rules, storage
from .rules import Move, Position

HEADER = "Chess game v1"


class SavedGame:
    def __init__(self):
        self.file_path: Optional[str] = None
        self.name = ""
        self.opponent = ""
        self.date = dt.datetime.now()
        self.result = ""
        self.black_at_bottom = False
        self.start_fen: Optional[str] = None   # None = normal starting position
        self.moves: List[Move] = []
        self.brilliant: List[int] = []          # move numbers (1-based) marked !!


def folder() -> str:
    d = os.path.join(storage.data_dir(), "Games")
    os.makedirs(d, exist_ok=True)
    return d


def _one_line(s: str) -> str:
    return (s or "").replace("\r", " ").replace("\n", " ")


def save(g: SavedGame) -> None:
    if g.file_path is None:
        base = "Game_" + dt.datetime.now().strftime("%Y%m%d_%H%M%S")
        path = os.path.join(folder(), base + ".txt")
        n = 2
        while os.path.exists(path):
            path = os.path.join(folder(), f"{base}_{n}.txt")
            n += 1
        g.file_path = path
    mv = " ".join(f"{m.frm}-{m.to}" + (f"={m.promo}" if m.promo else "") for m in g.moves)
    lines = [HEADER, "Name: " + _one_line(g.name), "Opponent: " + _one_line(g.opponent),
             "Date: " + g.date.strftime("%Y-%m-%d %H:%M:%S"), "Result: " + _one_line(g.result),
             "View: " + ("black" if g.black_at_bottom else "white")]
    if g.start_fen:
        lines.append("Start: " + g.start_fen)
    lines += ["Moves: " + mv, "Brilliant: " + " ".join(str(b) for b in g.brilliant)]
    with open(g.file_path, "w", encoding="utf-8", newline="") as f:
        f.write("".join(l + "\r\n" for l in lines))


def load(path: str) -> SavedGame:
    g = SavedGame()
    g.file_path = path
    header = False
    with open(path, encoding="utf-8-sig") as f:
        for raw in f:
            line = raw.strip()
            after = lambda key: line[len(key):].strip()
            if line == HEADER:
                header = True
            elif line.startswith("Name:"):
                g.name = after("Name:")
            elif line.startswith("Opponent:"):
                g.opponent = after("Opponent:")
            elif line.startswith("Result:"):
                g.result = after("Result:")
            elif line.startswith("View:"):
                g.black_at_bottom = after("View:") == "black"
            elif line.startswith("Start:"):
                g.start_fen = after("Start:")
            elif line.startswith("Date:"):
                try:
                    g.date = dt.datetime.strptime(after("Date:"), "%Y-%m-%d %H:%M:%S")
                except ValueError:
                    pass
            elif line.startswith("Brilliant:"):
                g.brilliant = [int(x) for x in after("Brilliant:").split() if x.isdigit()]
            elif line.startswith("Moves:"):
                for tok in after("Moves:").split():
                    pr = tok.split("=")
                    a, b = pr[0].split("-")
                    g.moves.append(Move(int(a), int(b), int(pr[1]) if len(pr) > 1 else 0))
    if not header:
        raise ValueError("Not a saved chess game")
    return g


def all_games() -> List[SavedGame]:
    out = []
    for f in glob.glob(os.path.join(folder(), "*.txt")):
        try:
            out.append(load(f))
        except (OSError, ValueError):
            pass
    out.sort(key=lambda g: g.date, reverse=True)
    return out


def replay(g: SavedGame) -> List[Position]:
    """Replays the stored moves from the start position; stops at the first illegal move."""
    h = [Position.from_fen(g.start_fen) if g.start_fen else Position.start()]
    for m in g.moves:
        cur = h[-1]
        legal = next((l for l in rules.legal_moves(cur) if l.frm == m.frm and l.to == m.to and
                      (l.promo == m.promo or (m.promo == 0 and l.promo == rules.Q))), None)
        if legal is None:
            break
        h.append(rules.apply(cur, legal))
    for b in g.brilliant:
        if 1 <= b < len(h):
            h[b].brilliant = True
    return h
