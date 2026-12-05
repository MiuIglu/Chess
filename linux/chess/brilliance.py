"""Detects "brilliant" moves (!!): a real sacrifice that Stockfish confirms is (one of) the best
moves, played in a position that was not already won anyway. Port of src/Brilliance.cs."""
from __future__ import annotations

from . import rules, stockfish
from .rules import GameResult, Move, Position

VAL = (0, 100, 300, 300, 500, 900, 0)
MIN_SACRIFICE = 200   # at least about a minor piece for a pawn
MAX_LOSS = 15         # centipawns worse than the best alternative
MIN_SCORE_AFTER = 30  # you must stand better after the sacrifice
MAX_ALTERNATIVE = 500 # if another move already wins easily, it's not brilliant
DEPTH = 14


def see(p: Position, sq: int) -> int:
    """Static exchange evaluation: material the side to move wins by capturing on sq (>= 0)."""
    target = VAL[abs(p.b[sq])]
    if target == 0:
        return 0
    best, lowest = None, 10 ** 9
    for m in rules.legal_moves(p):
        if m.to != sq or (m.promo and m.promo != rules.Q):
            continue
        t = abs(p.b[m.frm])
        v = 10000 if t == rules.K else VAL[t]
        if v < lowest:
            lowest, best = v, m
    if best is None:
        return 0
    return max(0, target - see(rules.apply(p, best), sq))


def sacrifice_size(before: Position, after: Position) -> int:
    """Material the mover gives away with the move before -> after (positive = sacrifice)."""
    to = after.last_to
    captured = VAL[abs(before.b[to])]
    if captured == 0 and abs(before.b[after.last_from]) == rules.P and to == before.ep:
        captured = 100
    return see(after, to) - captured


def _cap(s: int) -> int:
    return max(-1000, min(1000, s))


def is_brilliant(history: list, i: int) -> bool:
    """Is the move from history[i - 1] to history[i] brilliant? Needs Stockfish."""
    if i < 1 or not stockfish.available():
        return False
    before, after = history[i - 1], history[i]
    if rules.result_in_history(history, i) != GameResult.ONGOING:
        return False  # a move that ends the game is no sacrifice
    if sacrifice_size(before, after) < MIN_SACRIFICE:
        return False
    played = Move(after.last_from, after.last_to, after.last_promo)
    others = [m for m in rules.legal_moves(before) if m != played]
    if not others:
        return False  # forced move
    mine_raw = stockfish.evaluate(history, i - 1, [played], DEPTH)
    alt_raw = stockfish.evaluate(history, i - 1, others, DEPTH)
    if mine_raw > 9000 and mine_raw > alt_raw:  # forces mate faster than any other move
        return True
    mine, alt = _cap(mine_raw), _cap(alt_raw)
    return mine >= MIN_SCORE_AFTER and alt - mine <= MAX_LOSS and alt <= MAX_ALTERNATIVE
