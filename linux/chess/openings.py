"""Openings the computer plays from a small book of well-known lines.
After the book runs out (or you leave it) the computer plays on by itself. Port of src/Openings.cs."""
from __future__ import annotations

import random
from typing import Dict, List, Optional, Tuple

from . import rules
from .rules import Move, Position


def variation_name(line: str) -> str:
    c = line.find(":")
    return "" if c < 0 else line[:c].strip()


def line_moves(line: str) -> str:
    c = line.find(":")
    return (line if c < 0 else line[c + 1:]).strip()


def _sq(file: str, rank: str) -> int:
    return (8 - int(rank)) * 8 + (ord(file) - ord("a"))


def parse_san(p: Position, san: str) -> Optional[Move]:
    """Reads a move in standard notation ("Nf3", "exd5", "O-O", "e8=Q+") for the position."""
    s = san.rstrip("+#!?")
    legal = rules.legal_moves(p)
    if s in ("O-O", "O-O-O"):
        for m in legal:
            if abs(p.b[m.frm]) == rules.K and m.to - m.frm == (2 if s == "O-O" else -2):
                return m
        return None
    promo = 0
    eq = s.find("=")
    if eq >= 0:
        promo = "  NBRQ".find(s[eq + 1])
        s = s[:eq]
    piece = rules.P
    if s and s[0] in "NBRQK":
        piece = "  NBRQK".find(s[0])
        s = s[1:]
    s = s.replace("x", "")
    if len(s) < 2:
        return None
    to = _sq(s[-2], s[-1])
    dis = s[:-2]
    found, result = 0, None
    for m in legal:
        if m.to != to or abs(p.b[m.frm]) != piece:
            continue
        if promo and m.promo != promo:
            continue
        ok = True
        for c in dis:
            if "a" <= c <= "h" and m.frm % 8 != ord(c) - ord("a"):
                ok = False
            if "1" <= c <= "8" and m.frm // 8 != 8 - int(c):
                ok = False
        if ok:
            result, found = m, found + 1
    return result if found == 1 else None


class Opening:
    def __init__(self, name: str, computer_white: bool, lines: List[str]):
        self.name = name
        self.computer_white = computer_white   # True: the computer plays White, you play Black
        self.lines = lines
        self._book: Optional[Dict[str, List[Tuple[Move, str]]]] = None
        self._plan: Optional[List[Tuple[Move, int]]] = None

    @property
    def side(self) -> str:
        return "Computer plays White" if self.computer_white else "Computer plays Black"

    def _walk(self):
        """(position, move) for every move of every line."""
        for line in self.lines:
            p = Position.start()
            for san in line_moves(line).split():
                m = parse_san(p, san)
                if m is None:
                    break
                yield line, p, m
                p = rules.apply(p, m)

    @property
    def book(self) -> Dict[str, List[Tuple[Move, str]]]:
        if self._book is None:
            self._book = {}
            for line, p, m in self._walk():
                if p.white_to_move == self.computer_white:
                    lst = self._book.setdefault(rules.repetition_key(p), [])
                    if not any(e.frm == m.frm and e.to == m.to for e, _ in lst):
                        lst.append((m, variation_name(line)))
        return self._book

    def book_move(self, p: Position, rnd: random.Random) -> Optional[Tuple[Move, str]]:
        """A book move for this position with the variation's name, or None."""
        if p.white_to_move != self.computer_white:
            return None
        lst = self.book.get(rules.repetition_key(p))
        if not lst:
            return None
        return lst[rnd.randrange(len(lst))]

    def plan_moves(self, p: Position) -> List[Move]:
        """Typical moves of this opening that are legal here, in the order of the lines."""
        if self._plan is None:
            self._plan = []
            for _, q, m in self._walk():
                if q.white_to_move == self.computer_white:
                    v = q.b[m.frm]
                    if not any(e.frm == m.frm and e.to == m.to and pv == v for e, pv in self._plan):
                        self._plan.append((m, v))
        legal = rules.legal_moves(p)
        out = []
        for e, v in self._plan:
            for m in legal:
                if m.frm == e.frm and m.to == e.to and p.b[m.frm] == v:
                    out.append(m)
                    break
        return out

    @property
    def your_first_move(self) -> Optional[str]:
        """Your first move(s) to get into the opening, e.g. "e4" when the computer plays Black."""
        if self.computer_white:
            return None
        order = []
        for line in self.lines:
            mv = line_moves(line).split()
            if mv and mv[0] not in order:
                order.append(mv[0])
        return " or ".join(order)


# ----- BLACK: the computer plays Black (you play White); WHITE: the computer plays White -----

BLACK = [
    Opening('Caro-Kann Defense', False, [
        'Advance Variation: e4 c6 d4 d5 e5 Bf5 Nf3 e6 Be2 c5 Be3 Nd7 O-O Ne7',
        'Classical Variation: e4 c6 d4 d5 Nc3 dxe4 Nxe4 Bf5 Ng3 Bg6 h4 h6 Nf3 Nd7 h5 Bh7',
        'Exchange Variation: e4 c6 d4 d5 exd5 cxd5 Bd3 Nc6 c3 Nf6 Bf4 Bg4 Qb3 Qd7',
        'Panov Attack: e4 c6 d4 d5 exd5 cxd5 c4 Nf6 Nc3 e6 Nf3 Be7 cxd5 Nxd5',
        'Two Knights: e4 c6 Nc3 d5 Nf3 Bg4 h3 Bxf3 Qxf3 e6 d4 Nf6 Bd3 dxe4',
        'Fantasy Variation: e4 c6 d4 d5 f3 e6 Nc3 Bb4 Bf4 Nf6 Qd3 c5',
    ]),
    Opening('Sicilian Najdorf', False, [
        'English Attack: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 a6 Be3 e5 Nb3 Be6 f3 Be7 Qd2 O-O',
        'Main Line Bg5: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 a6 Bg5 e6 f4 Be7 Qf3 Qc7 O-O-O Nbd7',
        'Opocensky Be2: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 a6 Be2 e5 Nb3 Be7 O-O O-O',
        'Moscow Bb5+: e4 c5 Nf3 d6 Bb5+ Bd7 Bxd7+ Qxd7 O-O Nc6 c3 Nf6',
        'Alapin c3: e4 c5 c3 d5 exd5 Qxd5 d4 Nf6 Nf3 e6 Be2 Nc6',
        'Closed Sicilian: e4 c5 Nc3 Nc6 g3 g6 Bg2 Bg7 d3 d6 f4 e6',
    ]),
    Opening('Sicilian Dragon', False, [
        'Yugoslav Attack: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 g6 Be3 Bg7 f3 O-O Qd2 Nc6 Bc4 Bd7 O-O-O Rc8',
        'Classical: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 g6 Be2 Bg7 O-O O-O Be3 Nc6 Nb3 Be6',
        'Levenfish: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 g6 f4 Nbd7 Nf3 Bg7',
    ]),
    Opening('Sicilian Accelerated Dragon', False, [
        'Main Line: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 g6 Nc3 Bg7 Be3 Nf6 Bc4 O-O Bb3 d6 f3 Bd7',
        'Maroczy Bind: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 g6 c4 Nf6 Nc3 d6 Be2 Nxd4 Qxd4 Bg7',
        'Exchange: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 g6 Nxc6 bxc6 Qd4 Nf6 e5 Nd5',
    ]),
    Opening('Sicilian Sveshnikov', False, [
        'Main Line: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 Nf6 Nc3 e5 Ndb5 d6 Bg5 a6 Na3 b5 Bxf6 gxf6 Nd5 f5',
        'Nd5 Line: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 Nf6 Nc3 e5 Ndb5 d6 Nd5 Nxd5 exd5 Nb8',
        'Rossolimo: e4 c5 Nf3 Nc6 Bb5 g6 O-O Bg7 Re1 Nf6 c3 O-O',
    ]),
    Opening('Sicilian Taimanov', False, [
        'Main Line: e4 c5 Nf3 e6 d4 cxd4 Nxd4 Nc6 Nc3 Qc7 Be3 a6 Be2 Nf6 O-O Bb4',
        'English Attack: e4 c5 Nf3 e6 d4 cxd4 Nxd4 Nc6 Nc3 Qc7 Be3 a6 Qd2 Nf6 O-O-O Bb4 f3 Ne5',
        'Nb5 Line: e4 c5 Nf3 e6 d4 cxd4 Nxd4 Nc6 Nb5 d6 c4 Nf6 N1c3 a6 Na3 Be7',
    ]),
    Opening('Sicilian Kan', False, [
        'Main Line: e4 c5 Nf3 e6 d4 cxd4 Nxd4 a6 Bd3 Bc5 Nb3 Ba7 Qe2 Nc6 Be3 Bxe3 Qxe3 d6',
        'Maroczy Setup: e4 c5 Nf3 e6 d4 cxd4 Nxd4 a6 c4 Nf6 Nc3 Bb4 Bd3 Nc6',
        'Nc3 Line: e4 c5 Nf3 e6 d4 cxd4 Nxd4 a6 Nc3 Qc7 Bd3 Nf6 O-O Bc5',
    ]),
    Opening('French Defense', False, [
        'Winawer: e4 e6 d4 d5 Nc3 Bb4 e5 c5 a3 Bxc3+ bxc3 Ne7 Qg4 Qc7 Qxg7 Rg8 Qxh7 cxd4',
        'Classical: e4 e6 d4 d5 Nc3 Nf6 Bg5 Be7 e5 Nfd7 Bxe7 Qxe7 f4 O-O Nf3 c5',
        'Advance: e4 e6 d4 d5 e5 c5 c3 Nc6 Nf3 Qb6 a3 c4 Nbd2 Na5',
        'Tarrasch: e4 e6 d4 d5 Nd2 c5 exd5 exd5 Ngf3 Nc6 Bb5 Bd6 O-O Ne7',
        'Exchange: e4 e6 d4 d5 exd5 exd5 Nf3 Nf6 Bd3 Bd6 O-O O-O Bg5 Bg4',
    ]),
    Opening('Scandinavian Defense', False, [
        'Main Line Qa5: e4 d5 exd5 Qxd5 Nc3 Qa5 d4 Nf6 Nf3 c6 Bc4 Bf5 Bd2 e6 Qe2 Bb4',
        'Modern Qd6: e4 d5 exd5 Qxd5 Nc3 Qd6 d4 Nf6 Nf3 a6 Be2 Nc6',
        'Qd8 Retreat: e4 d5 exd5 Qxd5 Nc3 Qd8 d4 Nf6 Nf3 Bg4 h3 Bxf3 Qxf3 c6',
        'Marshall Nf6: e4 d5 exd5 Nf6 d4 Nxd5 Nf3 g6 c4 Nb6 Nc3 Bg7',
    ]),
    Opening('Pirc Defense', False, [
        '150 Attack: e4 d6 d4 Nf6 Nc3 g6 Be3 c6 Qd2 b5 f3 Nbd7 Bd3 Bg7',
        'Classical: e4 d6 d4 Nf6 Nc3 g6 Nf3 Bg7 Be2 O-O O-O c6 a4 Nbd7',
        'Austrian Attack: e4 d6 d4 Nf6 Nc3 g6 f4 Bg7 Nf3 O-O Bd3 Na6 O-O c5',
    ]),
    Opening('Modern Defense', False, [
        'Main Line: e4 g6 d4 Bg7 Nc3 d6 Be3 a6 Qd2 Nd7 f4 b5 Nf3 Bb7',
        'Classical: e4 g6 d4 Bg7 Nf3 d6 Be2 Nf6 O-O O-O c4 Bg4',
        'c3 Line: e4 g6 d4 Bg7 c3 d6 f4 Nf6 Bd3 O-O Nf3 c5',
    ]),
    Opening("Alekhine's Defense", False, [
        'Modern Variation: e4 Nf6 e5 Nd5 d4 d6 Nf3 Bg4 Be2 e6 O-O Be7 c4 Nb6 h3 Bh5',
        'Exchange Variation: e4 Nf6 e5 Nd5 d4 d6 c4 Nb6 exd6 cxd6 Nc3 g6 Be3 Bg7 Rc1 O-O',
        'Four Pawns Attack: e4 Nf6 e5 Nd5 d4 d6 c4 Nb6 f4 dxe5 fxe5 Nc6 Be3 Bf5 Nc3 e6',
        'Two Knights: e4 Nf6 Nc3 d5 e5 Nfd7 d4 e6 Nf3 c5',
    ]),
    Opening('Petrov Defense', False, [
        'Classical: e4 e5 Nf3 Nf6 Nxe5 d6 Nf3 Nxe4 d4 d5 Bd3 Nc6 O-O Be7 c4 Nb4',
        'Three Knights: e4 e5 Nf3 Nf6 Nc3 Bb4 Nxe5 O-O Be2 Re8',
        'Steinitz d4: e4 e5 Nf3 Nf6 d4 Nxe4 Bd3 d5 Nxe5 Nd7 Nxd7 Bxd7 O-O Bd6',
    ]),
    Opening('Philidor Defense', False, [
        'Hanham: e4 e5 Nf3 d6 d4 Nf6 Nc3 Nbd7 Bc4 Be7 O-O O-O Re1 c6 a4 b6',
        'Exchange: e4 e5 Nf3 d6 d4 exd4 Nxd4 Nf6 Nc3 Be7 Bf4 O-O Qd2 a6',
        'Bc4 Line: e4 e5 Nf3 d6 Bc4 Be7 d4 exd4 Nxd4 Nf6 Nc3 O-O O-O',
    ]),
    Opening('Two Knights Defense', False, [
        'Knight Attack Ng5: e4 e5 Nf3 Nc6 Bc4 Nf6 Ng5 d5 exd5 Na5 Bb5+ c6 dxc6 bxc6 Be2 h6 Nf3 e4 Ne5 Bd6',
        'Quiet d3: e4 e5 Nf3 Nc6 Bc4 Nf6 d3 Be7 O-O O-O Re1 d6 c3 Na5 Bb5 a6',
        'Modern Attack d4: e4 e5 Nf3 Nc6 Bc4 Nf6 d4 exd4 O-O Nxe4 Re1 d5 Bxd5 Qxd5 Nc3 Qa5 Nxe4 Be6',
        'Scotch Line: e4 e5 Nf3 Nc6 d4 exd4 Nxd4 Nf6 Nxc6 bxc6 e5 Qe7 Qe2 Nd5',
    ]),
    Opening('Berlin Defense', False, [
        'Berlin Endgame: e4 e5 Nf3 Nc6 Bb5 Nf6 O-O Nxe4 d4 Nd6 Bxc6 dxc6 dxe5 Nf5 Qxd8+ Kxd8 Nc3 Ke8',
        'Anti-Berlin d3: e4 e5 Nf3 Nc6 Bb5 Nf6 d3 Bc5 c3 O-O O-O d6 h3 Ne7',
        'Rio Gambit: e4 e5 Nf3 Nc6 Bb5 Nf6 O-O Nxe4 Re1 Nd6 Nxe5 Be7 Bf1 Nxe5 Rxe5 O-O',
        'Italian Line: e4 e5 Nf3 Nc6 Bc4 Nf6 d3 Bc5 c3 d6 O-O O-O',
    ]),
    Opening("King's Indian Defense", False, [
        'Classical: d4 Nf6 c4 g6 Nc3 Bg7 e4 d6 Nf3 O-O Be2 e5 O-O Nc6 d5 Ne7 Ne1 Nd7',
        'Saemisch: d4 Nf6 c4 g6 Nc3 Bg7 e4 d6 f3 O-O Be3 e5 d5 Nh5 Qd2 f5',
        'Four Pawns: d4 Nf6 c4 g6 Nc3 Bg7 e4 d6 f4 O-O Nf3 c5 d5 e6 Be2 exd5',
        'Fianchetto: d4 Nf6 c4 g6 Nf3 Bg7 g3 O-O Bg2 d6 O-O Nc6 Nc3 a6',
        'London Setup: d4 Nf6 Bf4 g6 e3 Bg7 Nf3 O-O Be2 d6 h3 c5',
    ]),
    Opening('Grünfeld Defense', False, [
        'Exchange: d4 Nf6 c4 g6 Nc3 d5 cxd5 Nxd5 e4 Nxc3 bxc3 Bg7 Nf3 c5 Be3 Qa5 Qd2 O-O',
        'Exchange Bc4: d4 Nf6 c4 g6 Nc3 d5 cxd5 Nxd5 e4 Nxc3 bxc3 Bg7 Bc4 c5 Ne2 Nc6 Be3 O-O',
        'Russian System: d4 Nf6 c4 g6 Nc3 d5 Nf3 Bg7 Qb3 dxc4 Qxc4 O-O e4 a6',
        'Bf4 Line: d4 Nf6 c4 g6 Nc3 d5 Bf4 Bg7 e3 c5 dxc5 Qa5',
    ]),
    Opening('Nimzo-Indian Defense', False, [
        'Rubinstein e3: d4 Nf6 c4 e6 Nc3 Bb4 e3 O-O Bd3 d5 Nf3 c5 O-O Nc6 a3 Bxc3 bxc3 dxc4',
        'Classical Qc2: d4 Nf6 c4 e6 Nc3 Bb4 Qc2 O-O a3 Bxc3+ Qxc3 b6 Bg5 Bb7',
        'Saemisch: d4 Nf6 c4 e6 Nc3 Bb4 a3 Bxc3+ bxc3 c5 f3 d5 cxd5 Nxd5',
        'Kasparov Nf3: d4 Nf6 c4 e6 Nc3 Bb4 Nf3 c5 g3 cxd4 Nxd4 O-O Bg2 d5',
    ]),
    Opening("Queen's Indian Defense", False, [
        'Main Line: d4 Nf6 c4 e6 Nf3 b6 g3 Ba6 b3 Bb4+ Bd2 Be7 Bg2 c6 Bc3 d5',
        'Petrosian a3: d4 Nf6 c4 e6 Nf3 b6 a3 Bb7 Nc3 d5 cxd5 Nxd5 Qc2 Nxc3',
        'e3 Line: d4 Nf6 c4 e6 Nf3 b6 e3 Bb7 Bd3 Be7 O-O O-O Nc3 d5',
    ]),
    Opening('Bogo-Indian Defense', False, [
        'Bd2 Qe7: d4 Nf6 c4 e6 Nf3 Bb4+ Bd2 Qe7 g3 Nc6 Bg2 Bxd2+ Nbxd2 d6 O-O O-O',
        'Nbd2: d4 Nf6 c4 e6 Nf3 Bb4+ Nbd2 b6 a3 Bxd2+ Qxd2 Bb7 e3 O-O',
        'Bd2 a5: d4 Nf6 c4 e6 Nf3 Bb4+ Bd2 a5 g3 d5 Qc2 Nc6',
    ]),
    Opening("Queen's Gambit Declined", False, [
        'Orthodox: d4 d5 c4 e6 Nc3 Nf6 Bg5 Be7 e3 O-O Nf3 h6 Bh4 b6 Be2 Bb7',
        'Exchange: d4 d5 c4 e6 Nc3 Nf6 cxd5 exd5 Bg5 c6 e3 Be7 Bd3 Nbd7 Qc2 O-O',
        'Bf4 Line: d4 d5 c4 e6 Nc3 Nf6 Nf3 Be7 Bf4 O-O e3 c5 dxc5 Bxc5',
        'Catalan Setup: d4 d5 c4 e6 Nf3 Nf6 g3 Be7 Bg2 O-O O-O dxc4',
    ]),
    Opening("Queen's Gambit Accepted", False, [
        'Classical: d4 d5 c4 dxc4 Nf3 Nf6 e3 e6 Bxc4 c5 O-O a6 dxc5 Qxd1 Rxd1 Bxc5',
        'Central e4: d4 d5 c4 dxc4 e4 e5 Nf3 exd4 Bxc4 Bb4+ Nbd2 Nc6 O-O Nf6',
        'e3 Line: d4 d5 c4 dxc4 e3 e5 Bxc4 exd4 exd4 Nf6 Nf3 Be7',
    ]),
    Opening('Slav Defense', False, [
        'Main Line: d4 d5 c4 c6 Nf3 Nf6 Nc3 dxc4 a4 Bf5 e3 e6 Bxc4 Bb4 O-O O-O Qe2 Nbd7',
        'Exchange: d4 d5 c4 c6 cxd5 cxd5 Nc3 Nf6 Bf4 Nc6 e3 Bf5 Nf3 e6',
        'e3 Line: d4 d5 c4 c6 Nf3 Nf6 e3 Bf5 Nc3 e6 Nh4 Bg6 Nxg6 hxg6',
        'Quiet Nc3: d4 d5 c4 c6 Nc3 Nf6 e3 a6 Nf3 b5 b3 Bg4',
    ]),
    Opening('Semi-Slav Defense', False, [
        'Meran: d4 d5 c4 c6 Nf3 Nf6 Nc3 e6 e3 Nbd7 Bd3 dxc4 Bxc4 b5 Bd3 Bb7 O-O a6',
        'Moscow: d4 d5 c4 c6 Nf3 Nf6 Nc3 e6 Bg5 h6 Bxf6 Qxf6 e3 Nd7 Bd3 dxc4 Bxc4 g6',
        'Anti-Meran Qc2: d4 d5 c4 c6 Nf3 Nf6 Nc3 e6 Qc2 Bd6 Bg5 h6 Bh4 dxc4',
    ]),
    Opening('Tarrasch Defense', False, [
        'Main Line: d4 d5 c4 e6 Nc3 c5 cxd5 exd5 Nf3 Nc6 g3 Nf6 Bg2 Be7 O-O O-O Bg5 cxd4',
        'e3 Line: d4 d5 c4 e6 Nc3 c5 e3 Nf6 Nf3 Nc6 a3 cxd4 exd4 Be7',
        'dxc5 Line: d4 d5 c4 e6 Nc3 c5 cxd5 exd5 dxc5 d4 Na4 b5',
    ]),
    Opening('Dutch Defense', False, [
        'Classical: d4 f5 g3 Nf6 Bg2 e6 Nf3 Be7 O-O O-O c4 d6 Nc3 Qe8 b3 a5',
        'Leningrad: d4 f5 g3 Nf6 Bg2 g6 Nf3 Bg7 O-O O-O c4 d6 Nc3 Qe8 d5 a5',
        'Stonewall: d4 f5 c4 Nf6 Nc3 e6 Nf3 d5 e3 c6 Bd3 Bd6 O-O O-O',
        'Anti-Dutch Bg5: d4 f5 Bg5 h6 Bh4 g5 Bg3 Nf6 e3 d6',
    ]),
    Opening('Benoni Defense', False, [
        'Modern Main Line: d4 Nf6 c4 c5 d5 e6 Nc3 exd5 cxd5 d6 e4 g6 Nf3 Bg7 Be2 O-O O-O Re8',
        'Taimanov Attack: d4 Nf6 c4 c5 d5 e6 Nc3 exd5 cxd5 d6 e4 g6 f4 Bg7 Bb5+ Nfd7',
        'Fianchetto: d4 Nf6 c4 c5 d5 e6 Nc3 exd5 cxd5 d6 Nf3 g6 g3 Bg7 Bg2 O-O O-O a6',
    ]),
    Opening('Benko Gambit', False, [
        'Accepted: d4 Nf6 c4 c5 d5 b5 cxb5 a6 bxa6 Bxa6 Nc3 d6 e4 Bxf1 Kxf1 g6 g3 Bg7 Kg2 O-O',
        'Fianchetto: d4 Nf6 c4 c5 d5 b5 cxb5 a6 bxa6 Bxa6 Nc3 d6 Nf3 g6 g3 Bg7 Bg2 O-O',
        'Declined: d4 Nf6 c4 c5 d5 b5 Nf3 g6 cxb5 a6 b6 d6',
    ]),
    Opening('Budapest Gambit', False, [
        'Main Line Bf4: d4 Nf6 c4 e5 dxe5 Ng4 Bf4 Nc6 Nf3 Bb4+ Nbd2 Qe7 e3 Ngxe5 Nxe5 Nxe5',
        'Nf3 Line: d4 Nf6 c4 e5 dxe5 Ng4 Nf3 Bc5 e3 Nc6 Be2 Ngxe5 Nxe5 Nxe5',
        'e4 Line: d4 Nf6 c4 e5 dxe5 Ng4 e4 Nxe5 f4 Ng6 Be3 Bb4+',
    ]),
    Opening('Albin Countergambit', False, [
        'Main Line: d4 d5 c4 e5 dxe5 d4 Nf3 Nc6 g3 Be6 Nbd2 Qd7 Bg2 O-O-O O-O Nge7',
        'a3 Line: d4 d5 c4 e5 dxe5 d4 Nf3 Nc6 a3 Be6 Nbd2 Qd7',
        'e3 Trap: d4 d5 c4 e5 dxe5 d4 e3 Bb4+ Bd2 dxe3',
    ]),
    Opening('Chigorin Defense', False, [
        'Main Line: d4 d5 c4 Nc6 Nc3 dxc4 Nf3 Nf6 e4 Bg4 Be3 e6 Bxc4 Bb4',
        'Exchange: d4 d5 c4 Nc6 cxd5 Qxd5 e3 e5 Nc3 Bb4 Bd2 Bxc3 bxc3',
        'Nf3 Line: d4 d5 c4 Nc6 Nf3 Bg4 cxd5 Bxf3 gxf3 Qxd5 e3 e5',
    ]),
]

WHITE = [
    Opening('Italian Game', True, [
        'Giuoco Pianissimo: e4 e5 Nf3 Nc6 Bc4 Bc5 c3 Nf6 d3 d6 O-O O-O Re1 a6 Bb3 Ba7 h3 h6',
        'Two Knights d3: e4 e5 Nf3 Nc6 Bc4 Nf6 d3 Be7 O-O O-O Re1 d6 c3 Na5 Bb5 a6 Ba4 c5',
        'Hungarian: e4 e5 Nf3 Nc6 Bc4 Be7 d4 d6 d5 Nb8',
        'vs Philidor: e4 e5 Nf3 d6 d4 exd4 Nxd4 Nf6 Nc3 Be7 Be2 O-O O-O',
        'vs Petrov: e4 e5 Nf3 Nf6 Nxe5 d6 Nf3 Nxe4 d4 d5 Bd3 Nc6 O-O',
    ]),
    Opening('Ruy Lopez', True, [
        'Closed: e4 e5 Nf3 Nc6 Bb5 a6 Ba4 Nf6 O-O Be7 Re1 b5 Bb3 d6 c3 O-O h3 Na5 Bc2 c5',
        'Marshall Attack: e4 e5 Nf3 Nc6 Bb5 a6 Ba4 Nf6 O-O Be7 Re1 b5 Bb3 O-O c3 d5 exd5 Nxd5 Nxe5 Nxe5 Rxe5 c6',
        'Exchange: e4 e5 Nf3 Nc6 Bb5 a6 Bxc6 dxc6 O-O f6 d4 exd4 Nxd4 c5 Nb3 Qxd1 Rxd1',
        'Berlin: e4 e5 Nf3 Nc6 Bb5 Nf6 O-O Nxe4 d4 Nd6 Bxc6 dxc6 dxe5 Nf5 Qxd8+ Kxd8',
        'Open: e4 e5 Nf3 Nc6 Bb5 a6 Ba4 Nf6 O-O Nxe4 d4 b5 Bb3 d5 dxe5 Be6',
        'Classical Bc5: e4 e5 Nf3 Nc6 Bb5 Bc5 c3 Nf6 O-O O-O d4 Bb6',
        'Steinitz d6: e4 e5 Nf3 Nc6 Bb5 d6 d4 Bd7 Nc3 Nf6 O-O Be7',
    ]),
    Opening('Scotch Game', True, [
        'Mieses: e4 e5 Nf3 Nc6 d4 exd4 Nxd4 Nf6 Nxc6 bxc6 e5 Qe7 Qe2 Nd5 c4 Ba6 b3 g6',
        'Classical Bc5: e4 e5 Nf3 Nc6 d4 exd4 Nxd4 Bc5 Be3 Qf6 c3 Nge7 Bc4 O-O O-O',
        'Bc5 Nxc6: e4 e5 Nf3 Nc6 d4 exd4 Nxd4 Bc5 Nxc6 Qf6 Qd2 dxc6 Nc3',
        'Steinitz Qh4: e4 e5 Nf3 Nc6 d4 exd4 Nxd4 Qh4 Nc3 Bb4 Be2 Qxe4',
    ]),
    Opening("King's Gambit", True, [
        'Kieseritzky: e4 e5 f4 exf4 Nf3 g5 h4 g4 Ne5 Nf6 Bc4 d5 exd5 Bd6 d4 Nh5',
        'Modern Defense: e4 e5 f4 exf4 Nf3 d5 exd5 Nf6 Bb5+ c6 dxc6 Nxc6 d4 Bd6',
        'Fischer Defense: e4 e5 f4 exf4 Nf3 d6 d4 g5 h4 g4 Ng1',
        'Declined Bc5: e4 e5 f4 Bc5 Nf3 d6 c3 Nf6 d4 exd4 cxd4 Bb4+',
        'Falkbeer: e4 e5 f4 d5 exd5 exf4 Nf3 Nf6 c4 c6 d4',
    ]),
    Opening('Vienna Game', True, [
        'Vienna Gambit: e4 e5 Nc3 Nf6 f4 d5 fxe5 Nxe4 Nf3 Be7 d4 O-O Bd3 f5',
        'Frankenstein-Dracula: e4 e5 Nc3 Nf6 Bc4 Nxe4 Qh5 Nd6 Bb3 Nc6 Nb5 g6 Qf3 f5 Qd5 Qe7 Nxc7+ Kd8 Nxa8 b6',
        'Vienna Bc4: e4 e5 Nc3 Nc6 Bc4 Bc5 Qg4 Qf6 Nd5 Qxf2+ Kd1',
        'Max Lange: e4 e5 Nc3 Nc6 Bc4 Nf6 d3 Bb4 Bg5 h6 Bxf6 Bxc3+ bxc3 Qxf6',
    ]),
    Opening('Evans Gambit', True, [
        'Accepted Ba5: e4 e5 Nf3 Nc6 Bc4 Bc5 b4 Bxb4 c3 Ba5 d4 exd4 O-O Nge7 cxd4 d5',
        'Accepted Be7: e4 e5 Nf3 Nc6 Bc4 Bc5 b4 Bxb4 c3 Be7 d4 Na5 Be2 exd4 Qxd4',
        'Declined: e4 e5 Nf3 Nc6 Bc4 Bc5 b4 Bb6 a4 a6 Nc3 Nf6 Nd5 Nxd5 exd5',
    ]),
    Opening('Fried Liver Attack', True, [
        'Fried Liver: e4 e5 Nf3 Nc6 Bc4 Nf6 Ng5 d5 exd5 Nxd5 Nxf7 Kxf7 Qf3+ Ke6 Nc3 Ncb4 a3 Nxc2+ Kd1 Nxa1',
        'Main Line Na5: e4 e5 Nf3 Nc6 Bc4 Nf6 Ng5 d5 exd5 Na5 Bb5+ c6 dxc6 bxc6 Be2 h6 Nf3 e4 Ne5 Bd6',
        'Traxler: e4 e5 Nf3 Nc6 Bc4 Nf6 Ng5 Bc5 Nxf7 Bxf2+ Kxf2 Nxe4+ Kg1',
    ]),
    Opening('London System', True, [
        'vs d5: d4 d5 Bf4 Nf6 e3 c5 c3 Nc6 Nd2 e6 Ngf3 Bd6 Bg3 O-O Bd3 b6',
        "vs King's Indian: d4 Nf6 Bf4 g6 e3 Bg7 Nf3 O-O Be2 d6 h3 c5 c3 b6",
        'vs e6: d4 Nf6 Bf4 e6 e3 c5 c3 Nc6 Nd2 d5 Ngf3 Bd6 Bg3 O-O',
        'vs Qb6: d4 d5 Bf4 c5 e3 Nc6 Nf3 Qb6 Nc3 c4 Rb1',
        'vs Modern: d4 g6 Bf4 Bg7 e3 d6 Nf3 Nf6 h3 O-O Be2',
    ]),
    Opening('Colle System', True, [
        'Colle-Koltanowski: d4 d5 Nf3 Nf6 e3 e6 Bd3 c5 c3 Nc6 Nbd2 Bd6 O-O O-O dxc5 Bxc5 e4',
        "vs King's Indian: d4 Nf6 Nf3 g6 e3 Bg7 Bd3 O-O O-O d6 c3 Nbd7",
        'Colle-Zukertort: d4 d5 Nf3 Nf6 e3 e6 Bd3 Bd6 b3 O-O Bb2 b6 O-O Bb7',
    ]),
    Opening("Queen's Gambit", True, [
        'QGD Orthodox: d4 d5 c4 e6 Nc3 Nf6 Bg5 Be7 e3 O-O Nf3 h6 Bh4 b6 Be2 Bb7',
        'QGA Central: d4 d5 c4 dxc4 e4 e5 Nf3 exd4 Bxc4 Nc6 O-O Be6',
        'Slav: d4 d5 c4 c6 Nf3 Nf6 Nc3 dxc4 a4 Bf5 e3 e6 Bxc4 Bb4',
        'vs Albin: d4 d5 c4 e5 dxe5 d4 Nf3 Nc6 g3 Be6 Nbd2',
        'vs Nimzo: d4 Nf6 c4 e6 Nc3 Bb4 Qc2 O-O a3 Bxc3+ Qxc3 b6',
        "vs King's Indian: d4 Nf6 c4 g6 Nc3 Bg7 e4 d6 Nf3 O-O Be2 e5 O-O",
    ]),
    Opening('Catalan Opening', True, [
        'Open Catalan: d4 Nf6 c4 e6 g3 d5 Bg2 Be7 Nf3 O-O O-O dxc4 Qc2 a6 Qxc4 b5 Qc2 Bb7',
        'Qa4 Line: d4 Nf6 c4 e6 g3 d5 Bg2 dxc4 Nf3 Nc6 Qa4 Bb4+ Bd2 Nd5',
        'Bogo Line: d4 Nf6 c4 e6 g3 Bb4+ Bd2 Be7 Bg2 d5 Nf3 O-O O-O c6',
        'Closed: d4 Nf6 c4 e6 g3 d5 Bg2 Be7 Nf3 O-O O-O c6 Qc2 Nbd7 Nbd2 b6',
    ]),
    Opening('English Opening', True, [
        'Reversed Sicilian: c4 e5 Nc3 Nf6 Nf3 Nc6 g3 d5 cxd5 Nxd5 Bg2 Nb6 O-O Be7 d3 O-O',
        'Closed: c4 e5 Nc3 Nc6 g3 g6 Bg2 Bg7 d3 d6 e4 Nge7 Nge2 O-O',
        'Symmetrical: c4 c5 Nc3 Nc6 g3 g6 Bg2 Bg7 Nf3 e6 O-O Nge7 d3 O-O',
        'Mikenas: c4 Nf6 Nc3 e6 e4 d5 e5 d4',
        "vs King's Indian: c4 Nf6 Nc3 g6 e4 d6 d4 Bg7 Be2 O-O Nf3 e5 O-O",
        'vs QGD: c4 e6 Nc3 d5 d4 Nf6 cxd5 exd5 Bg5 Be7',
    ]),
    Opening('Réti Opening', True, [
        'Advance d4: Nf3 d5 c4 d4 e3 Nc6 exd4 Nxd4 Nxd4 Qxd4 Nc3',
        'Catalan-style: Nf3 d5 c4 e6 g3 Nf6 Bg2 Be7 O-O O-O b3 c5 Bb2 Nc6',
        'vs Slav: Nf3 d5 c4 c6 b3 Nf6 g3 Bf5 Bg2 e6 Bb2 Nbd7 O-O h6',
        "vs King's Indian: Nf3 Nf6 c4 g6 g3 Bg7 Bg2 O-O O-O d6 Nc3 e5 d3",
    ]),
    Opening("King's Indian Attack", True, [
        'vs d5: Nf3 d5 g3 Nf6 Bg2 c5 O-O Nc6 d3 e6 Nbd2 Be7 e4 O-O Re1 b5',
        'vs French: e4 e6 d3 d5 Nd2 Nf6 Ngf3 c5 g3 Nc6 Bg2 Be7 O-O O-O Re1 b5',
        'vs Sicilian: e4 c5 Nf3 e6 d3 Nc6 g3 d5 Nbd2 Nf6 Bg2 Be7 O-O O-O',
        'vs Caro-Kann: e4 c6 d3 d5 Nd2 e5 Ngf3 Bd6 g3 Nf6 Bg2 O-O O-O',
    ]),
    Opening('Bird Opening', True, [
        'Main Line: f4 d5 Nf3 Nf6 e3 g6 b3 Bg7 Bb2 O-O Be2 c5 O-O Nc6',
        "From's Gambit: f4 e5 fxe5 d6 exd6 Bxd6 Nf3 g5 d4 g4 Ne5 Bxe5 dxe5 Qxd1+ Kxd1",
        "vs King's Indian: f4 Nf6 Nf3 g6 e3 Bg7 Be2 O-O O-O d6 d3 c5",
        'Dutch Reversed: f4 d5 Nf3 g6 g3 Bg7 Bg2 Nf6 O-O O-O d3 c5',
    ]),
    Opening("Larsen's Opening", True, [
        'vs e5: b3 e5 Bb2 Nc6 e3 d5 Bb5 Bd6 Nf3 Qe7 c4 Nf6',
        'vs d5: b3 d5 Bb2 Nf6 e3 e6 Nf3 c5 Be2 Nc6 O-O Be7',
        "vs King's Indian: b3 Nf6 Bb2 g6 e4 d6 d4 Bg7 Nc3 O-O",
    ]),
    Opening('Danish Gambit', True, [
        'Accepted: e4 e5 d4 exd4 c3 dxc3 Bc4 cxb2 Bxb2 d5 Bxd5 Nf6 Bxf7+ Kxf7 Qxd8 Bb4+ Qd2 Bxd2+ Nxd2',
        'Declined d5: e4 e5 d4 exd4 c3 d5 exd5 Qxd5 cxd4 Nc6 Nf3 Bg4 Be2 Bb4+',
        'Declined Nf6: e4 e5 d4 exd4 c3 Nf6 e5 Ne4 Qe2 Ng5',
        'Center Game: e4 e5 d4 exd4 Qxd4 Nc6 Qe3 Nf6 Nc3 Bb4 Bd2 O-O O-O-O Re8',
    ]),
    Opening('Smith-Morra Gambit', True, [
        'Main Line: e4 c5 d4 cxd4 c3 dxc3 Nxc3 Nc6 Nf3 d6 Bc4 e6 O-O Nf6 Qe2 Be7 Rd1 e5',
        'Siberian Trap Line: e4 c5 d4 cxd4 c3 dxc3 Nxc3 Nc6 Nf3 e6 Bc4 Qc7 O-O Nf6 Qe2 Ng4',
        'Declined Nf6: e4 c5 d4 cxd4 c3 Nf6 e5 Nd5 cxd4 d6 Nf3 Nc6',
        'Declined d5: e4 c5 d4 cxd4 c3 d5 exd5 Qxd5 cxd4 Nc6 Nf3 Bg4 Nc3',
    ]),
    Opening('Alapin Sicilian', True, [
        'Qxd5 Line: e4 c5 c3 d5 exd5 Qxd5 d4 Nf6 Nf3 Bg4 Be2 e6 O-O Nc6 Be3 cxd4',
        'Nf6 Line: e4 c5 c3 Nf6 e5 Nd5 d4 cxd4 Nf3 Nc6 cxd4 d6 Bc4 Nb6 Bb5',
        'e6 Line: e4 c5 c3 e6 d4 d5 e5 Nc6 Nf3 Qb6 a3 c4',
        'd6 Line: e4 c5 c3 d6 d4 Nf6 Bd3 cxd4 cxd4 g6 Nc3 Bg7',
    ]),
    Opening('Open Sicilian', True, [
        'vs Najdorf: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 a6 Be3 e5 Nb3 Be6 f3 Be7 Qd2',
        'vs Dragon: e4 c5 Nf3 d6 d4 cxd4 Nxd4 Nf6 Nc3 g6 Be3 Bg7 f3 O-O Qd2 Nc6 Bc4',
        'vs Sveshnikov: e4 c5 Nf3 Nc6 d4 cxd4 Nxd4 Nf6 Nc3 e5 Ndb5 d6 Bg5 a6 Na3 b5 Bxf6',
        'vs Taimanov: e4 c5 Nf3 e6 d4 cxd4 Nxd4 Nc6 Nc3 Qc7 Be3 a6 Qd2 Nf6 O-O-O',
        'vs Accelerated Dragon: e4 c5 Nf3 g6 d4 cxd4 Nxd4 Nc6 c4 Bg7 Be3 Nf6 Nc3',
    ]),
    Opening('Four Knights Game', True, [
        'Spanish: e4 e5 Nf3 Nc6 Nc3 Nf6 Bb5 Bb4 O-O O-O d3 d6 Bg5 Bxc3 bxc3 Qe7',
        'Scotch Four Knights: e4 e5 Nf3 Nc6 Nc3 Nf6 d4 exd4 Nxd4 Bb4 Nxc6 bxc6 Bd3 d5 exd5 cxd5 O-O O-O Bg5 c6',
        'Rubinstein: e4 e5 Nf3 Nc6 Nc3 Nf6 Bb5 Nd4 Ba4 Bc5 Nxe5 O-O Nd3 Bb6',
        'Halloween Gambit: e4 e5 Nf3 Nc6 Nc3 Nf6 Nxe5 Nxe5 d4 Ng6 e5 Ng8',
    ]),
    Opening('Stonewall Attack', True, [
        'Main Line: d4 d5 e3 Nf6 Bd3 c5 c3 Nc6 f4 Bg4 Nf3 e6 Nbd2 Bd6 O-O O-O',
        'Ne5 Line: d4 d5 e3 Nf6 Bd3 e6 f4 c5 c3 Nc6 Nf3 Bd6 O-O O-O Ne5 Qc7',
        "vs King's Indian: d4 Nf6 e3 g6 f4 Bg7 Nf3 O-O Bd3 d6 O-O c5",
    ]),
    Opening('Trompowsky Attack', True, [
        'Ne4 Line: d4 Nf6 Bg5 Ne4 Bf4 c5 f3 Qa5+ c3 Nf6 d5 Qb6 b3',
        'e6 Line: d4 Nf6 Bg5 e6 e4 h6 Bxf6 Qxf6 Nc3 d6 Qd2 g5',
        'd5 Line: d4 Nf6 Bg5 d5 Bxf6 exf6 e3 c6 c4 dxc4 Bxc4 Bd6 Nc3',
        'c5 Line: d4 Nf6 Bg5 c5 d5 Qb6 Nc3 Qxb2 Bd2 Qb6 e4 d6',
    ]),
    Opening('Blackmar-Diemer Gambit', True, [
        'Teichmann: d4 d5 e4 dxe4 Nc3 Nf6 f3 exf3 Nxf3 Bg4 h3 Bxf3 Qxf3 c6 Be3 e6 Bd3 Nbd7 O-O',
        'Euwe: d4 d5 e4 dxe4 Nc3 Nf6 f3 exf3 Nxf3 e6 Bg5 Be7 Bd3 c5 O-O',
        'Bogoljubov: d4 d5 e4 dxe4 Nc3 Nf6 f3 exf3 Nxf3 g6 Bc4 Bg7 O-O O-O',
        'vs Caro-Kann: e4 c6 d4 d5 Nc3 dxe4 f3 exf3 Nxf3 Nf6 Bd3',
    ]),
    Opening("Bishop's Opening", True, [
        'vs Nf6: e4 e5 Bc4 Nf6 d3 c6 Nf3 d5 Bb3 Bd6 Nc3 dxe4 Ng5 O-O Ngxe4',
        'vs Bc5: e4 e5 Bc4 Bc5 Nf3 d6 c3 Nf6 d4 exd4 cxd4 Bb4+ Bd2 Bxd2+ Nbxd2',
        'Urusov Gambit: e4 e5 Bc4 Nf6 d4 exd4 Nf3 Nxe4 Qxd4 Nf6 Nc3 Nc6 Qh4 Be7',
    ]),
]

ALL = BLACK + WHITE
