"""Simple built-in chess engine: alpha-beta search with quiescence search and
piece-square tables. Port of src/Engine.cs, used when Stockfish is missing."""
from __future__ import annotations

import random
import time
from typing import Callable, Optional

from . import rules
from .rules import Move, Position

MATE = 100000
INF = 1000000

VAL = (0, 100, 320, 330, 500, 900, 0)

# Tables from White's point of view, first row = 8th rank
PAWN_T = (
    0, 0, 0, 0, 0, 0, 0, 0,
    50, 50, 50, 50, 50, 50, 50, 50,
    10, 10, 20, 30, 30, 20, 10, 10,
    5, 5, 10, 25, 25, 10, 5, 5,
    0, 0, 0, 20, 20, 0, 0, 0,
    5, -5, -10, 0, 0, -10, -5, 5,
    5, 10, 10, -20, -20, 10, 10, 5,
    0, 0, 0, 0, 0, 0, 0, 0)
KNIGHT_T = (
    -50, -40, -30, -30, -30, -30, -40, -50,
    -40, -20, 0, 0, 0, 0, -20, -40,
    -30, 0, 10, 15, 15, 10, 0, -30,
    -30, 5, 15, 20, 20, 15, 5, -30,
    -30, 0, 15, 20, 20, 15, 0, -30,
    -30, 5, 10, 15, 15, 10, 5, -30,
    -40, -20, 0, 5, 5, 0, -20, -40,
    -50, -40, -30, -30, -30, -30, -40, -50)
BISHOP_T = (
    -20, -10, -10, -10, -10, -10, -10, -20,
    -10, 0, 0, 0, 0, 0, 0, -10,
    -10, 0, 5, 10, 10, 5, 0, -10,
    -10, 5, 5, 10, 10, 5, 5, -10,
    -10, 0, 10, 10, 10, 10, 0, -10,
    -10, 10, 10, 10, 10, 10, 10, -10,
    -10, 5, 0, 0, 0, 0, 5, -10,
    -20, -10, -10, -10, -10, -10, -10, -20)
ROOK_T = (
    0, 0, 0, 0, 0, 0, 0, 0,
    5, 10, 10, 10, 10, 10, 10, 5,
    -5, 0, 0, 0, 0, 0, 0, -5,
    -5, 0, 0, 0, 0, 0, 0, -5,
    -5, 0, 0, 0, 0, 0, 0, -5,
    -5, 0, 0, 0, 0, 0, 0, -5,
    -5, 0, 0, 0, 0, 0, 0, -5,
    0, 0, 0, 5, 5, 0, 0, 0)
QUEEN_T = (
    -20, -10, -10, -5, -5, -10, -10, -20,
    -10, 0, 0, 0, 0, 0, 0, -10,
    -10, 0, 5, 5, 5, 5, 0, -10,
    -5, 0, 5, 5, 5, 5, 0, -5,
    0, 0, 5, 5, 5, 5, 0, -5,
    -10, 5, 5, 5, 5, 5, 0, -10,
    -10, 0, 5, 0, 0, 0, 0, -10,
    -20, -10, -10, -5, -5, -10, -10, -20)
KING_MID_T = (
    -30, -40, -40, -50, -50, -40, -40, -30,
    -30, -40, -40, -50, -50, -40, -40, -30,
    -30, -40, -40, -50, -50, -40, -40, -30,
    -30, -40, -40, -50, -50, -40, -40, -30,
    -20, -30, -30, -40, -40, -30, -30, -20,
    -10, -20, -20, -20, -20, -20, -20, -10,
    20, 20, 0, 0, 0, 0, 20, 20,
    20, 30, 10, 0, 0, 10, 30, 20)
KING_END_T = (
    -50, -40, -30, -20, -20, -30, -40, -50,
    -30, -20, -10, 0, 0, -10, -20, -30,
    -30, -10, 20, 30, 30, 20, -10, -30,
    -30, -10, 30, 40, 40, 30, -10, -30,
    -30, -10, 30, 40, 40, 30, -10, -30,
    -30, -10, 20, 30, 30, 20, -10, -30,
    -30, -30, 0, 0, 0, 0, -30, -30,
    -50, -30, -30, -30, -30, -30, -30, -50)

TABLES = (None, PAWN_T, KNIGHT_T, BISHOP_T, ROOK_T, QUEEN_T, None)


def evaluate(p: Position) -> int:
    """Evaluation from the point of view of the side to move."""
    phase = sum(VAL[abs(v)] for v in p.b if 2 <= abs(v) <= 5)
    king_t = KING_END_T if phase <= 2600 else KING_MID_T
    score = 0
    for sq, v in enumerate(p.b):
        if v == 0:
            continue
        t = abs(v)
        idx = sq if v > 0 else (7 - sq // 8) * 8 + sq % 8
        s = VAL[t] + (king_t if t == 6 else TABLES[t])[idx]
        score += s if v > 0 else -s
    return score if p.white_to_move else -score


class _Ctx:
    def __init__(self, limit_ms: int, stop: Callable[[], bool], quiescence: bool):
        self.start = time.monotonic()
        self.limit = limit_ms / 1000.0
        self.stop = stop
        self.quiescence = quiescence
        self.aborted = False
        self.nodes = 0

    def check(self) -> bool:
        self.nodes += 1
        if (self.nodes & 511) == 0 and (time.monotonic() - self.start > self.limit or self.stop()):
            self.aborted = True
        return self.aborted


def _is_capture(p: Position, m: Move) -> bool:
    return p.b[m.to] != 0 or m.promo != 0 or (abs(p.b[m.frm]) == rules.P and m.to == p.ep)


def _order(p: Position, ms: list) -> None:
    def key(m: Move) -> int:
        k = 0
        victim = abs(p.b[m.to])
        if victim:
            k += 1000 + victim * 10 - abs(p.b[m.frm])
        if m.promo == rules.Q:
            k += 900
        return k
    ms.sort(key=key, reverse=True)


def _search(p: Position, depth: int, alpha: int, beta: int, ply: int, c: _Ctx) -> int:
    if c.check():
        return 0
    if depth <= 0:
        return _quiesce(p, alpha, beta, ply, 0, c) if c.quiescence else evaluate(p)
    ms = rules.legal_moves(p)
    if not ms:
        return -MATE + ply if rules.in_check(p) else 0
    if rules.insufficient_material(p):
        return 0
    _order(p, ms)
    for m in ms:
        s = -_search(rules.apply(p, m), depth - 1, -beta, -alpha, ply + 1, c)
        if c.aborted:
            return 0
        if s >= beta:
            return s
        if s > alpha:
            alpha = s
    return alpha


def _quiesce(p: Position, alpha: int, beta: int, ply: int, qd: int, c: _Ctx) -> int:
    if c.check():
        return 0
    ms = rules.legal_moves(p)
    if not ms:
        return -MATE + ply if rules.in_check(p) else 0
    stand = evaluate(p)
    if stand >= beta:
        return stand
    if stand > alpha:
        alpha = stand
    if qd >= 6:
        return alpha
    caps = [m for m in ms if _is_capture(p, m)]
    _order(p, caps)
    for m in caps:
        s = -_quiesce(rules.apply(p, m), -beta, -alpha, ply + 1, qd + 1, c)
        if c.aborted:
            return 0
        if s >= beta:
            return s
        if s > alpha:
            alpha = s
    return alpha


# Random evaluation noise (in centipawns) by Elo; linear between these points
NOISE_ELO = (400, 600, 800, 1000, 1200, 1400)
NOISE_CP = (400, 200, 80, 45, 20, 0)


def noise_for(elo: int) -> int:
    if elo <= NOISE_ELO[0]:
        return NOISE_CP[0]
    for i in range(1, len(NOISE_ELO)):
        if elo <= NOISE_ELO[i]:
            t = (elo - NOISE_ELO[i - 1]) / (NOISE_ELO[i] - NOISE_ELO[i - 1])
            return round(NOISE_CP[i - 1] + t * (NOISE_CP[i] - NOISE_CP[i - 1]))
    return 0


def best_move(p: Position, elo: int, stop: Callable[[], bool] = lambda: False,
              rnd: Optional[random.Random] = None, limit_ms: int = 2500) -> Optional[Move]:
    """Best move at the given strength. Below ~1400 Elo the engine is weakened
    smoothly; above that it plays at its full (modest) strength."""
    rnd = rnd or random.Random()
    ms = rules.legal_moves(p)
    if not ms:
        return None
    noise = noise_for(elo)
    if elo < 850:
        max_depth, quiescence = 1, False
    elif elo < 1100:
        max_depth, quiescence = 2, True
    elif elo < 1320:
        max_depth, quiescence = 3, True
    else:
        max_depth, quiescence = 6, True

    c = _Ctx(limit_ms, stop, quiescence)
    _order(p, ms)
    best = ms[0]
    for depth in range(1, max_depth + 1):
        alpha, cur, first = -INF, best, True
        # search the best move of the previous iteration first
        ms.remove(best)
        ms.insert(0, best)
        for m in ms:
            a = -INF if noise > 0 else alpha
            s = -_search(rules.apply(p, m), depth - 1, -INF, -a, 1, c)
            if c.aborted:
                break
            if noise > 0:
                s += rnd.randint(-noise, noise)
            if first or s > alpha:
                alpha, cur, first = s, m, False
        if c.aborted:
            if depth == 1 and not first:
                best = cur
            break
        best = cur
        if alpha > MATE - 1000:  # mate found
            break
    return best


def analyze(p: Position, only: Optional[Move], depth: int) -> int:
    """Score (centipawns, side to move) of the best move, or of only the given move.
    Used to judge move quality when Stockfish is not available."""
    c = _Ctx(3000, lambda: False, True)
    ms = rules.legal_moves(p)
    if not ms:
        return -MATE if rules.in_check(p) else 0
    best = -INF
    for m in ms:
        if only is not None and m != only:
            continue
        s = -_search(rules.apply(p, m), depth - 1, -INF, -best, 1, c)
        best = max(best, s)
    return 0 if best == -INF else best
