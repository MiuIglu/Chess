"""Chess rules: board, FEN, move generation, game results.

Port of src/Rules.cs. Board index = row*8 + column, row 0 = 8th rank (top),
column 0 = a-file. Values: positive = White, negative = Black.
1 pawn, 2 knight, 3 bishop, 4 rook, 5 queen, 6 king.
"""
from __future__ import annotations

from dataclasses import dataclass, field
from enum import Enum

P, N, B, R, Q, K = 1, 2, 3, 4, 5, 6

KNIGHT_D = ((-2, -1), (-2, 1), (-1, -2), (-1, 2), (1, -2), (1, 2), (2, -1), (2, 1))
KING_D = ((-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1))
DIAG_D = ((-1, -1), (-1, 1), (1, -1), (1, 1))
ORTH_D = ((-1, 0), (1, 0), (0, -1), (0, 1))

START_FEN = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq -"


@dataclass(frozen=True)
class Move:
    frm: int
    to: int
    promo: int = 0


class GameResult(Enum):
    ONGOING = 0
    CHECKMATE = 1
    STALEMATE = 2
    INSUFFICIENT_MATERIAL = 3
    FIFTY_MOVES = 4
    REPETITION = 5


def _on(r: int, c: int) -> bool:
    return 0 <= r < 8 and 0 <= c < 8


@dataclass
class Position:
    b: list = field(default_factory=lambda: [0] * 64)
    white_to_move: bool = True
    wk: bool = False
    wq: bool = False
    bk: bool = False
    bq: bool = False
    ep: int = -1
    last_from: int = -1
    last_to: int = -1
    last_promo: int = 0
    half_moves: int = 0  # moves since the last capture or pawn move (50-move rule)
    # Captured pieces, counted by piece type (index 1..5)
    captured_by_white: list = field(default_factory=lambda: [0] * 7)
    captured_by_black: list = field(default_factory=lambda: [0] * 7)
    brilliant: bool = False  # the move that led here was rated brilliant (!!)

    def clone(self) -> "Position":
        p = Position(self.b[:], self.white_to_move, self.wk, self.wq, self.bk, self.bq,
                     self.ep, self.last_from, self.last_to, self.last_promo, self.half_moves,
                     self.captured_by_white[:], self.captured_by_black[:], False)
        return p

    def infer_captured(self) -> None:
        """For positions set up from FEN: count missing pieces as captured."""
        start = (0, 8, 2, 2, 2, 1, 1)
        w, bl = [0] * 7, [0] * 7
        for v in self.b:
            if v > 0:
                w[v] += 1
            elif v < 0:
                bl[-v] += 1
        for t in range(1, 6):
            self.captured_by_white[t] = max(0, start[t] - bl[t])
            self.captured_by_black[t] = max(0, start[t] - w[t])

    @staticmethod
    def start() -> "Position":
        return Position.from_fen(START_FEN)

    def to_fen(self) -> str:
        rows = []
        for r in range(8):
            s, empty = "", 0
            for c in range(8):
                v = self.b[r * 8 + c]
                if v == 0:
                    empty += 1
                    continue
                if empty:
                    s += str(empty)
                    empty = 0
                ch = " pnbrqk"[abs(v)]
                s += ch.upper() if v > 0 else ch
            if empty:
                s += str(empty)
            rows.append(s)
        castle = ("K" if self.wk else "") + ("Q" if self.wq else "") + \
                 ("k" if self.bk else "") + ("q" if self.bq else "")
        ep = chr(ord("a") + self.ep % 8) + str(8 - self.ep // 8) if self.ep >= 0 else "-"
        return f"{'/'.join(rows)} {'w' if self.white_to_move else 'b'} {castle or '-'} {ep} {self.half_moves} 1"

    @staticmethod
    def from_fen(fen: str) -> "Position":
        p = Position()
        parts = fen.split()
        sq = 0
        for ch in parts[0]:
            if ch == "/":
                continue
            if ch.isdigit():
                sq += int(ch)
                continue
            v = "pnbrqk".index(ch.lower()) + 1
            p.b[sq] = v if ch.isupper() else -v
            sq += 1
        p.white_to_move = len(parts) < 2 or parts[1] == "w"
        c = parts[2] if len(parts) > 2 else "-"
        p.wk, p.wq, p.bk, p.bq = "K" in c, "Q" in c, "k" in c, "q" in c
        if len(parts) > 3 and parts[3] != "-":
            p.ep = (ord(parts[3][0]) - ord("a")) + (8 - int(parts[3][1])) * 8
        if len(parts) > 4 and parts[4].isdigit():
            p.half_moves = int(parts[4])
        p.infer_captured()
        return p


# ----- Attacks -----

def _ray_hits(p: Position, r: int, c: int, dirs, a: int, b: int) -> bool:
    for dr, dc in dirs:
        rr, cc = r + dr, c + dc
        while _on(rr, cc):
            v = p.b[rr * 8 + cc]
            if v:
                if v == a or v == b:
                    return True
                break
            rr += dr
            cc += dc
    return False


def is_attacked(p: Position, sq: int, by_white: bool) -> bool:
    r, c = divmod(sq, 8)
    s = 1 if by_white else -1
    pr = r + 1 if by_white else r - 1
    for dc in (-1, 1):
        if _on(pr, c + dc) and p.b[pr * 8 + c + dc] == s * P:
            return True
    for dr, dc in KNIGHT_D:
        if _on(r + dr, c + dc) and p.b[(r + dr) * 8 + c + dc] == s * N:
            return True
    for dr, dc in KING_D:
        if _on(r + dr, c + dc) and p.b[(r + dr) * 8 + c + dc] == s * K:
            return True
    return _ray_hits(p, r, c, DIAG_D, s * B, s * Q) or _ray_hits(p, r, c, ORTH_D, s * R, s * Q)


def king_square(p: Position, white: bool) -> int:
    k = K if white else -K
    try:
        return p.b.index(k)
    except ValueError:
        return -1


def in_check(p: Position) -> bool:
    k = king_square(p, p.white_to_move)
    return k >= 0 and is_attacked(p, k, not p.white_to_move)


# ----- Move generation -----

def _add_pawn(ms: list, frm: int, to: int, promo: bool) -> None:
    if promo:
        ms.extend((Move(frm, to, Q), Move(frm, to, R), Move(frm, to, B), Move(frm, to, N)))
    else:
        ms.append(Move(frm, to))


def _steps(p: Position, ms: list, sq: int, s: int, dirs) -> None:
    r, c = divmod(sq, 8)
    for dr, dc in dirs:
        rr, cc = r + dr, c + dc
        if _on(rr, cc) and p.b[rr * 8 + cc] * s <= 0:
            ms.append(Move(sq, rr * 8 + cc))


def _slides(p: Position, ms: list, sq: int, s: int, dirs) -> None:
    r, c = divmod(sq, 8)
    for dr, dc in dirs:
        rr, cc = r + dr, c + dc
        while _on(rr, cc):
            t = rr * 8 + cc
            v = p.b[t] * s
            if v > 0:
                break
            ms.append(Move(sq, t))
            if v < 0:
                break
            rr += dr
            cc += dc


def _pseudo(p: Position) -> list:
    ms: list = []
    s = 1 if p.white_to_move else -1
    b = p.b
    for sq in range(64):
        v = b[sq] * s
        if v <= 0:
            continue
        r, c = divmod(sq, 8)
        if v == P:
            d = -s
            start_row, last_row = (6, 0) if s == 1 else (1, 7)
            r1 = r + d
            if _on(r1, c) and b[r1 * 8 + c] == 0:
                _add_pawn(ms, sq, r1 * 8 + c, r1 == last_row)
                if r == start_row and b[(r1 + d) * 8 + c] == 0:
                    ms.append(Move(sq, (r1 + d) * 8 + c))
            for dc in (-1, 1):
                cc = c + dc
                if not _on(r1, cc):
                    continue
                t = r1 * 8 + cc
                if b[t] * s < 0 or t == p.ep:
                    _add_pawn(ms, sq, t, r1 == last_row)
        elif v == N:
            _steps(p, ms, sq, s, KNIGHT_D)
        elif v == B:
            _slides(p, ms, sq, s, DIAG_D)
        elif v == R:
            _slides(p, ms, sq, s, ORTH_D)
        elif v == Q:
            _slides(p, ms, sq, s, DIAG_D)
            _slides(p, ms, sq, s, ORTH_D)
        elif v == K:
            _steps(p, ms, sq, s, KING_D)
            if s == 1 and sq == 60:
                if p.wk and b[61] == 0 and b[62] == 0 and b[63] == R and not any(
                        is_attacked(p, x, False) for x in (60, 61, 62)):
                    ms.append(Move(60, 62))
                if p.wq and b[59] == 0 and b[58] == 0 and b[57] == 0 and b[56] == R and not any(
                        is_attacked(p, x, False) for x in (60, 59, 58)):
                    ms.append(Move(60, 58))
            if s == -1 and sq == 4:
                if p.bk and b[5] == 0 and b[6] == 0 and b[7] == -R and not any(
                        is_attacked(p, x, True) for x in (4, 5, 6)):
                    ms.append(Move(4, 6))
                if p.bq and b[3] == 0 and b[2] == 0 and b[1] == 0 and b[0] == -R and not any(
                        is_attacked(p, x, True) for x in (4, 3, 2)):
                    ms.append(Move(4, 2))
    return ms


def apply(p: Position, m: Move) -> Position:
    n = p.clone()
    pc = n.b[m.frm]
    s = 1 if pc > 0 else -1
    t = abs(pc)

    captured = n.b[m.to]
    # En passant: the captured pawn stands next to the target square
    if t == P and m.to == p.ep and captured == 0:
        ep_sq = m.to + (8 if s == 1 else -8)
        captured = n.b[ep_sq]
        n.b[ep_sq] = 0
    if captured:
        (n.captured_by_white if s == 1 else n.captured_by_black)[abs(captured)] += 1

    n.b[m.to] = pc
    n.b[m.frm] = 0

    n.last_promo = 0
    if t == P and m.to // 8 in (0, 7):
        n.last_promo = m.promo or Q
        n.b[m.to] = s * n.last_promo

    # Castling: move the rook too
    if t == K and abs(m.to - m.frm) == 2:
        if m.to > m.frm:
            n.b[m.frm + 1], n.b[m.frm + 3] = n.b[m.frm + 3], 0
        else:
            n.b[m.frm - 1], n.b[m.frm - 4] = n.b[m.frm - 4], 0

    if t == K:
        if s == 1:
            n.wk = n.wq = False
        else:
            n.bk = n.bq = False
    if 63 in (m.frm, m.to):
        n.wk = False
    if 56 in (m.frm, m.to):
        n.wq = False
    if 7 in (m.frm, m.to):
        n.bk = False
    if 0 in (m.frm, m.to):
        n.bq = False

    n.ep = (m.frm + m.to) // 2 if t == P and abs(m.to - m.frm) == 16 else -1
    n.half_moves = 0 if t == P or captured else p.half_moves + 1
    n.white_to_move = not p.white_to_move
    n.last_from, n.last_to = m.frm, m.to
    return n


def legal_moves(p: Position) -> list:
    legal = []
    for m in _pseudo(p):
        n = apply(p, m)
        if not is_attacked(n, king_square(n, p.white_to_move), n.white_to_move):
            legal.append(m)
    return legal


# ----- Results and material -----

def insufficient_material(p: Position) -> bool:
    minors = 0
    for v in p.b:
        t = abs(v)
        if t in (P, R, Q):
            return False
        if t in (N, B):
            minors += 1
    return minors <= 1


VALUE = (0, 1, 3, 3, 5, 9, 0)


def material_balance(p: Position) -> int:
    """Material lead of White (positive) or Black (negative)."""
    return sum(VALUE[v] if v > 0 else -VALUE[-v] for v in p.b)


def piece_material(p: Position, white: bool) -> int:
    """Non-pawn material of one side in pawn units (N/B 3, R 5, Q 9)."""
    total = 0
    for v in p.b:
        v = v if white else -v
        if N <= v <= Q:
            total += VALUE[v]
    return total


def result(p: Position) -> GameResult:
    if not legal_moves(p):
        return GameResult.CHECKMATE if in_check(p) else GameResult.STALEMATE
    if insufficient_material(p):
        return GameResult.INSUFFICIENT_MATERIAL
    if p.half_moves >= 100:
        return GameResult.FIFTY_MOVES
    return GameResult.ONGOING


def repetition_key(p: Position) -> str:
    """Board, side to move, castling rights and en passant square."""
    return " ".join(p.to_fen().split()[:4])


def result_in_history(history: list, i: int) -> GameResult:
    """Result including threefold repetition, which needs the game history."""
    r = result(history[i])
    if r != GameResult.ONGOING:
        return r
    key = repetition_key(history[i])
    count = 1
    j = i - 2
    while j >= 0 and j >= i - history[i].half_moves:
        if repetition_key(history[j]) == key:
            count += 1
            if count >= 3:
                return GameResult.REPETITION
        j -= 2
    return GameResult.ONGOING


def perft(p: Position, depth: int) -> int:
    if depth == 0:
        return 1
    ms = legal_moves(p)
    if depth == 1:
        return len(ms)
    return sum(perft(apply(p, m), depth - 1) for m in ms)
