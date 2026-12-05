"""Random, roughly balanced middlegame and endgame positions for training.
Every position handed out is remembered, so none is ever given twice. Port of src/Training.cs."""
from __future__ import annotations

import random
from typing import List, Optional

from . import engine, rules, stockfish, storage
from .rules import GameResult, Position

FULL_GAME, MIDDLEGAME, ENDGAME = "full", "middle", "end"
FILE = "training-positions.txt"
REMEMBER_PER_TYPE = 1000
file_override: Optional[str] = None  # tests only


def _path() -> str:
    return file_override or storage.path(FILE)


def _read_lines() -> List[str]:
    try:
        with open(_path(), encoding="utf-8-sig") as f:
            return [l.rstrip("\r\n") for l in f]
    except OSError:
        return []


def _key_of(line: str) -> str:
    bar = line.find("|")
    return (line[bar + 1:] if bar >= 0 else line).strip()


def _load_used() -> set:
    return {_key_of(l) for l in _read_lines() if l.strip()}


def mark_used(p: Position, kind: str) -> None:
    prefix = "M|" if kind == MIDDLEGAME else "E|"
    lines = [l for l in _read_lines() if l.strip()]
    lines.append(prefix + rules.repetition_key(p))
    # forget the oldest of this type beyond the limit (old lines without a type count too)
    mine = lambda l: l.startswith(prefix) or "|" not in l
    count = sum(1 for l in lines if mine(l))
    i = 0
    while i < len(lines) and count > REMEMBER_PER_TYPE:
        if mine(lines[i]):
            del lines[i]
            count -= 1
        else:
            i += 1
    try:
        with open(_path(), "w", encoding="utf-8", newline="") as f:
            f.write("".join(l + "\r\n" for l in lines))
    except OSError:
        pass


def remembered_count(kind: str) -> int:
    prefix = "M|" if kind == MIDDLEGAME else "E|"
    return sum(1 for l in _read_lines() if l.startswith(prefix))


def is_remembered(p: Position) -> bool:
    return rules.repetition_key(p) in _load_used()


def _eval(p: Position) -> int:
    if stockfish.available():
        try:
            return stockfish.evaluate([p], 0, None, 12)
        except (IOError, ValueError):
            pass
    return engine.analyze(p, None, 2)


def _candidates(h: list) -> list:
    if stockfish.available():
        try:
            return stockfish.top_moves(h, len(h) - 1, 5, 9)
        except (IOError, ValueError):
            pass
    p = h[-1]
    lst = [(m, engine.analyze(p, m, 2)) for m in rules.legal_moves(p)]
    lst.sort(key=lambda x: -x[1])
    return lst[:6]


def _clean(p: Position) -> Position:
    c = p.clone()
    c.last_from, c.last_to, c.last_promo, c.half_moves = -1, -1, 0, 0
    return c


def middlegame(rnd: random.Random) -> Position:
    """An opening played by strong but randomly varied moves, 16-28 half-moves deep."""
    used = _load_used()
    fallback = None
    for _ in range(25):
        h = [Position.start()]
        plies = 16 + rnd.randrange(13)
        ok = True
        for i in range(plies):
            c = _candidates(h)
            if not c:
                ok = False
                break
            margin = 70 if i < 6 else 45  # more variety in the opening
            good = [m for m, s in c if s >= c[0][1] - margin]
            h.append(rules.apply(h[-1], good[rnd.randrange(len(good))]))
            if rules.result_in_history(h, len(h) - 1) != GameResult.ONGOING:
                ok = False
                break
        if not ok:
            continue
        p = h[-1]
        if rules.in_check(p):
            continue
        if rules.piece_material(p, True) < 13 or rules.piece_material(p, False) < 13:
            continue
        if rules.repetition_key(p) in used:
            continue
        if fallback is None:
            fallback = p
        if abs(_eval(p)) > 150:
            continue
        mark_used(p, MIDDLEGAME)
        return _clean(p)
    if fallback is not None:
        mark_used(fallback, MIDDLEGAME)
        return _clean(fallback)
    return Position.start()


# Endgame material sets (white | black), always balanced. Pawns are added separately.
ENDGAME_TYPES = [("R", "R"), ("R", "R"), ("RR", "RR"), ("N", "N"), ("B", "B"), ("B", "N"), ("N", "B"),
                 ("RN", "RB"), ("RB", "RN"), ("RN", "RN"), ("RB", "RB"), ("Q", "Q"), ("BN", "BN"),
                 ("BB", "BN"), ("BN", "BB"), ("", ""), ("NN", "BN"), ("R", "BN")]


def endgame(rnd: random.Random) -> Position:
    used = _load_used()
    fallback = None
    for _ in range(80):
        white, black = ENDGAME_TYPES[rnd.randrange(len(ENDGAME_TYPES))]
        wp = 2 + rnd.randrange(4)
        bp = max(1, min(6, wp + rnd.randrange(3) - 1))
        if white == "" and wp != bp:
            bp = wp  # pure pawn endings: equal pawns
        p = _place(rnd, white, black, wp, bp)
        if p is None:
            continue
        if rules.in_check(p) or rules.result(p) != GameResult.ONGOING:
            continue
        other = p.clone()
        other.white_to_move = not p.white_to_move
        if rules.in_check(other):
            continue
        if rules.repetition_key(p) in used:
            continue
        if fallback is None:
            fallback = p
        if abs(_eval(p)) > 150:
            continue
        mark_used(p, ENDGAME)
        return _clean(p)
    if fallback is not None:
        mark_used(fallback, ENDGAME)
        return _clean(fallback)
    return Position.from_fen("8/5pk1/6p1/8/8/6P1/5PK1/8 w - -")


def _place(rnd, white, black, wp, bp) -> Optional[Position]:
    p = Position()
    p.white_to_move = rnd.randrange(2) == 0
    p.ep = -1
    free = list(range(64))
    wk = _take(rnd, free, 0, 7)
    guard = 0
    while True:
        bk = free[rnd.randrange(len(free))]
        guard += 1
        if not (abs(bk // 8 - wk // 8) <= 1 and abs(bk % 8 - wk % 8) <= 1) or guard >= 100:
            break
    free.remove(bk)
    p.b[wk], p.b[bk] = rules.K, -rules.K
    if not _pawns(rnd, p, free, wp, True) or not _pawns(rnd, p, free, bp, False):
        return None
    if not _pieces(rnd, p, free, white, True) or not _pieces(rnd, p, free, black, False):
        return None
    p.infer_captured()
    return p


def _take(rnd, free, min_row, max_row) -> int:
    ok = [s for s in free if min_row <= s // 8 <= max_row]
    sq = ok[rnd.randrange(len(ok))]
    free.remove(sq)
    return sq


def _pawns(rnd, p, free, count, white) -> bool:
    files = list(range(8))
    for _ in range(count):
        if not files:
            return False
        f = files[rnd.randrange(len(files))]
        files.remove(f)
        squares = [s for s in free if s % 8 == f and ((2 <= s // 8 <= 6) if white else (1 <= s // 8 <= 5))]
        if not squares:
            return False
        sq = squares[rnd.randrange(len(squares))]
        sq2 = squares[rnd.randrange(len(squares))]
        if (sq2 // 8 > sq // 8) if white else (sq2 // 8 < sq // 8):
            sq = sq2  # keep the less advanced pawn
        free.remove(sq)
        p.b[sq] = rules.P if white else -rules.P
    return True


def _pieces(rnd, p, free, pieces, white) -> bool:
    last_bishop_color = -1
    for ch in pieces:
        t = {"N": rules.N, "B": rules.B, "R": rules.R}.get(ch, rules.Q)
        sq = -1
        for _ in range(40):
            s = free[rnd.randrange(len(free))]
            if t == rules.B and last_bishop_color >= 0 and (s // 8 + s % 8) % 2 == last_bishop_color:
                continue  # two bishops of one side stand on different colors
            sq = s
            break
        if sq < 0:
            return False
        if t == rules.B:
            last_bishop_color = (sq // 8 + sq % 8) % 2
        free.remove(sq)
        p.b[sq] = t if white else -t
    return True


def is_endgame(p: Position) -> bool:
    """Has a middlegame turned into an endgame? (e.g. only rooks, or a knight each, are left)"""
    return rules.piece_material(p, True) <= 10 and rules.piece_material(p, False) <= 10
