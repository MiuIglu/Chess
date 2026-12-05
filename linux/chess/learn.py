""""Learn Chess": how the pieces move, special rules and exercises. Port of src/Learn.cs."""
from __future__ import annotations

import random
from typing import Callable, List, Optional, Tuple

from PySide6.QtCore import QRect, QRectF, Qt, QTimer
from PySide6.QtGui import QFontMetrics, QGuiApplication, QPainter, QPen
from PySide6.QtWidgets import QLabel, QWidget

from . import gfx, rules, sounds, theme
from .lang import t
from .rules import GameResult, Move, Position
from .theme import C, Pal
from .widgets import Dialog, FlatButton, make_label, set_color, set_text

ORANGE = C(214, 128, 30)


# ---------------------------------------------------------------- exercise generators

KNIGHT_D = ((-2, -1), (-2, 1), (-1, -2), (-1, 2), (1, -2), (1, 2), (2, -1), (2, 1))
ALL_D = ((-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1))
DIAG_D = ((-1, -1), (-1, 1), (1, -1), (1, 1))
ORTH_D = ((-1, 0), (1, 0), (0, -1), (0, 1))


def piece_targets(b: list, sq: int) -> List[int]:
    """Squares the white piece on sq can go to (empty or black piece). No kings, no check – just movement."""
    res = []
    tp, r, c = abs(b[sq]), sq // 8, sq % 8
    if tp == rules.P:
        if r > 0 and b[sq - 8] == 0:
            res.append(sq - 8)
            if r == 6 and b[sq - 16] == 0:
                res.append(sq - 16)
        for dc in (-1, 1):
            cc = c + dc
            if r > 0 and 0 <= cc < 8 and b[(r - 1) * 8 + cc] < 0:
                res.append((r - 1) * 8 + cc)
        return res
    d = KNIGHT_D if tp == rules.N else DIAG_D if tp == rules.B else ORTH_D if tp == rules.R else ALL_D
    slide = tp in (rules.B, rules.R, rules.Q)
    for dr, dc in d:
        rr, cc = r + dr, c + dc
        while 0 <= rr < 8 and 0 <= cc < 8:
            s = rr * 8 + cc
            if b[s] > 0:
                break
            res.append(s)
            if b[s] < 0 or not slide:
                break
            rr, cc = rr + dr, cc + dc
    return res


def can_clear(b: list, sq: int) -> bool:
    """Can the piece on sq capture all black pieces, capturing with every move?"""
    if not any(v < 0 for v in b):
        return True
    for tg in piece_targets(b, sq):
        if b[tg] >= 0:
            continue
        n = list(b)
        n[tg], n[sq] = n[sq], 0
        if can_clear(n, tg):
            return True
    return False


def capture_puzzle(tp: int, rng: random.Random) -> Position:
    """A white piece and some black pieces; every black piece can be captured in a chain of captures."""
    kinds = (rules.P, rules.N, rules.B, rules.R, rules.Q)
    for _ in range(5000):
        n = rng.randrange(3, 6) if tp == rules.P else rng.randrange(5, 9) if tp == rules.K else rng.randrange(4, 8)
        start = 48 + rng.randrange(8) if tp == rules.P else rng.randrange(64)
        chain: List[int] = []
        cur = start
        for _ in range(n):
            if tp == rules.P:
                r, c = cur // 8, cur % 8
                cand = [(r - 1) * 8 + c + dc for dc in (-1, 1) if r - 1 >= 1 and 0 <= c + dc < 8]
            else:
                e = [0] * 64
                e[cur] = tp
                cand = piece_targets(e, cur)
            cand = [s for s in cand if s != start and s not in chain]
            if not cand:
                break
            cur = cand[rng.randrange(len(cand))]
            chain.append(cur)
        if len(chain) < n:
            continue
        b = [0] * 64
        b[start] = tp
        for s in chain:
            k = kinds[rng.randrange(len(kinds))]
            if k == rules.P and s // 8 in (0, 7):
                k = rules.N
            b[s] = -k
        if not can_clear(b, start):
            continue
        return Position(b=b)
    p = Position()
    p.b[36], p.b[28] = tp, -rules.P
    return p


def mirror_fen(fen: str) -> str:
    parts = fen.split(" ")
    parts[0] = "/".join(r[::-1] for r in parts[0].split("/"))
    if len(parts) > 3 and parts[3] != "-":
        parts[3] = chr(ord("h") - (ord(parts[3][0]) - ord("a"))) + parts[3][1]
    return " ".join(parts)


def _from_pool(pool, rng: random.Random) -> Position:
    fen = pool[rng.randrange(len(pool))]
    parts = fen.split(" ")
    if (len(parts) < 3 or parts[2] == "-") and rng.randrange(2) == 0:
        fen = mirror_fen(fen)
    return Position.from_fen(fen)


MATE_FENS = (  # White to move and mate in one
    "6k1/5ppp/8/8/8/8/8/R5K1 w - -",
    "7k/8/6K1/8/8/8/8/5Q2 w - -",
    "k7/8/1K6/8/8/8/8/7R w - -",
    "6rk/6pp/8/6N1/8/8/8/6K1 w - -",
    "6k1/8/6K1/8/8/8/8/Q7 w - -",
    "4k3/8/4K3/8/8/8/8/7R w - -",
    "r1bqkbnr/pppp1ppp/2n5/4p3/2B1P3/5Q2/PPPP1PPP/RNB1K1NR w KQkq -",
)

STALE_FENS = (  # White to move; one move puts Black in stalemate
    "7k/5Q2/8/8/8/8/8/6K1 w - -",
    "k7/8/2K5/8/8/8/8/1Q6 w - -",
    "7k/8/8/6Q1/8/8/8/K7 w - -",
    "8/8/8/8/8/5K2/7p/7k w - -",
)


def mate_puzzle(rng) -> Position:
    return _from_pool(MATE_FENS, rng)


def stalemate_puzzle(rng) -> Position:
    return _from_pool(STALE_FENS, rng)


def _sq(s: str) -> int:
    return (ord(s[0]) - ord("a")) + (8 - int(s[1])) * 8


def _mir(sq: int, m: bool) -> int:
    return sq // 8 * 8 + 7 - sq % 8 if m else sq


def _try_move(p: Position, frm: int, to: int) -> Optional[Position]:
    for m in rules.legal_moves(p):
        if m.frm == frm and m.to == to:
            return rules.apply(p, m)
    return None


def perpetual_puzzle(rng) -> Position:
    """Black has lots of extra material, but White can force a draw with checks (Qe8+ Kh7 Qh5+ Kg8 ...)."""
    extras = (-rules.Q, -rules.R, -rules.R, -rules.P, -rules.P)
    base = "6k1/6p1/8/8/8/8/4Q3/7K w - -"
    for _ in range(5000):
        mir = rng.randrange(2) == 0
        p = Position.from_fen(mirror_fen(base) if mir else base)
        ok = True
        for v in extras:
            s = rng.randrange(64)
            if p.b[s] != 0 or (v == -rules.P and s // 8 in (0, 7)):
                ok = False
                break
            p.b[s] = v
        if not ok:
            continue
        p.infer_captured()
        if rules.in_check(p) or rules.is_attacked(p, rules.king_square(p, False), True):
            continue
        if _verify_perpetual(p, mir):
            return p
    return Position.from_fen(base)


def _verify_perpetual(p: Position, mir: bool) -> bool:
    e2, e8, h5, h7, g8 = (_mir(_sq(s), mir) for s in ("e2", "e8", "h5", "h7", "g8"))
    for a, b, reply in ((e2, e8, h7), (e8, h5, g8), (h5, e8, h7)):
        p = _try_move(p, a, b)
        if p is None or not rules.in_check(p):
            return False
        replies = rules.legal_moves(p)
        if len(replies) != 1 or replies[0].to != reply:
            return False
        p = rules.apply(p, replies[0])
    return True


def en_passant_puzzle(rng) -> Tuple[Position, Position]:
    """(after, before): before = Black to move, then Black plays a pawn two squares next to the white pawn;
    after: White can take en passant."""
    for _ in range(5000):
        f = rng.randrange(8)
        bf = f + (-1 if rng.randrange(2) == 0 else 1)
        if not 0 <= bf <= 7:
            continue
        p = Position()
        p.b[24 + f] = rules.P
        p.b[8 + bf] = -rules.P
        wk, bk = 32 + rng.randrange(32), rng.randrange(24)
        if p.b[wk] != 0 or p.b[bk] != 0:
            continue
        p.b[wk], p.b[bk] = rules.K, -rules.K
        for _ in range(2):
            w, bl = 48 + rng.randrange(8), 8 + rng.randrange(8)
            if p.b[w] == 0:
                p.b[w] = rules.P
            if p.b[bl] == 0 and bl % 8 != f:
                p.b[bl] = -rules.P
        p.white_to_move = False
        p.infer_captured()
        if rules.in_check(p) or rules.is_attacked(p, wk, False):
            continue
        after = _try_move(p, 8 + bf, 24 + bf)
        if after is None or rules.in_check(after) or after.ep != 16 + bf:
            continue
        if not any(m.frm == 24 + f and m.to == 16 + bf for m in rules.legal_moves(after)):
            continue
        return after, p
    before = Position.from_fen("4k3/3p4/8/4P3/8/8/8/4K3 b - -")
    return _try_move(before, _sq("d7"), _sq("d5")), before


def castle_puzzle(rng) -> Position:
    """White can castle on exactly one side (the other side passes through an attacked square)."""
    attackers = (-rules.B, -rules.R, -rules.N, -rules.Q)
    for _ in range(5000):
        p = Position()
        p.b[60], p.b[56], p.b[63] = rules.K, rules.R, rules.R
        for c in range(8):
            if rng.randrange(10) < 6:
                p.b[48 + c] = rules.P
        bk = rng.randrange(16)
        p.b[bk] = -rules.K
        for _ in range(3):
            s = 8 + rng.randrange(8)
            if p.b[s] == 0:
                p.b[s] = -rules.P
        a = rng.randrange(40)
        if p.b[a] != 0:
            continue
        p.b[a] = attackers[rng.randrange(len(attackers))]
        p.wk = p.wq = True
        p.infer_captured()
        if rules.in_check(p) or rules.is_attacked(p, bk, True):
            continue
        castles = sum(1 for m in rules.legal_moves(p) if m.frm == 60 and m.to in (62, 58))
        if castles == 1:
            return p
    return Position.from_fen("4k3/8/8/8/8/8/PPPPPPPP/R3K2R w KQ -")


def knight_hits(a: int, b: int) -> bool:
    dr, dc = abs(a // 8 - b // 8), abs(a % 8 - b % 8)
    return (dr, dc) in ((1, 2), (2, 1))


def fork_puzzle(rng) -> Tuple[Position, int]:
    """White king + knight against black king + queen/rook; one knight jump forks king and piece."""
    for _ in range(20000):
        wk, wn, bk, tg = (rng.randrange(64) for _ in range(4))
        if len({wk, wn, bk, tg}) < 4:
            continue
        p = Position()
        p.b[wk], p.b[wn], p.b[bk] = rules.K, rules.N, -rules.K
        p.b[tg] = -rules.Q if rng.randrange(10) < 6 else -rules.R
        p.infer_captured()
        if rules.in_check(p) or rules.is_attacked(p, bk, True):
            continue
        if rules.is_attacked(p, wn, False) or rules.is_attacked(p, tg, True):
            continue
        for m in rules.legal_moves(p):
            if m.frm != wn or not knight_hits(m.to, tg):
                continue
            a = rules.apply(p, m)
            if rules.in_check(a) and not rules.is_attacked(a, m.to, False):
                return p, tg
    return Position.from_fen("4q3/8/8/2k5/8/8/3N4/K7 w - -"), _sq("e8")


# ---------------------------------------------------------------- widgets

class LearnBoard(QWidget):
    """Chess board used inside "Learn Chess"."""

    def __init__(self, parent=None):
        super().__init__(parent)
        self.pos = Position()
        self.selected = self.red = self.green = -1
        self.dots: List[int] = []
        self.square_clicked: Optional[Callable[[int], None]] = None
        self.setCursor(Qt.PointingHandCursor)

    @property
    def cell(self) -> float:
        return min(self.width(), self.height()) / 8

    def mousePressEvent(self, e) -> None:
        c, r = int(e.position().x() / self.cell), int(e.position().y() / self.cell)
        if 0 <= c <= 7 and 0 <= r <= 7 and self.square_clicked:
            self.square_clicked(r * 8 + c)

    def paintEvent(self, _e) -> None:
        g = QPainter(self)
        g.setRenderHint(QPainter.Antialiasing)
        g.fillRect(self.rect(), Pal.background)
        s = self.cell
        force = theme.piece_set().look == theme.INVISIBLE
        bt = theme.board()
        g.setFont(gfx.font(max(7.0, s * 0.13 * 0.75), True))
        for sq in range(64):
            r, c = sq // 8, sq % 8
            rc = QRectF(c * s, r * s, s, s)
            light = (r + c) % 2 == 0
            g.fillRect(rc, bt.light if light else bt.dark)
            over = None
            if sq in (self.pos.last_from, self.pos.last_to):
                over = C(255, 225, 60, 95)
            if sq == self.selected:
                over = C(255, 215, 40, 130)
            if sq == self.green:
                over = C(60, 200, 80, 140)
            if sq == self.red:
                over = C(230, 50, 40, 150)
            if over is not None:
                g.fillRect(rc, over)
            g.setPen(bt.dark if light else bt.light)
            if c == 0:
                g.drawText(QRectF(rc.x() + 2, rc.y() + 1, s, s), Qt.AlignLeft | Qt.AlignTop, str(8 - r))
            if r == 7:
                g.drawText(QRectF(rc.x(), rc.y(), s - 3, s - 2), Qt.AlignRight | Qt.AlignBottom, chr(ord("a") + c))
            if self.pos.b[sq] != 0:
                gfx.draw_piece(g, self.pos.b[sq], QRectF(rc.x() + s * 0.04, rc.y() + s * 0.04, s * 0.92, s * 0.92), force)
        for d in self.dots:
            rc = QRectF(d % 8 * s, d // 8 * s, s, s)
            if self.pos.b[d] == 0:
                g.setPen(Qt.NoPen)
                g.setBrush(C(0, 0, 0, 80))
                g.drawEllipse(QRectF(rc.x() + s * 0.34, rc.y() + s * 0.34, s * 0.32, s * 0.32))
            else:
                g.setPen(QPen(C(0, 0, 0, 110), s * 0.08))
                g.setBrush(Qt.NoBrush)
                g.drawEllipse(QRectF(rc.x() + s * 0.06, rc.y() + s * 0.06, s * 0.88, s * 0.88))
        g.end()


class LearnTile(QWidget):
    """Big tile on the overview: piece or rule, with a small (i) for a text explanation."""

    def __init__(self, parent=None):
        super().__init__(parent)
        self.title = ""
        self.icon_text: Optional[str] = None
        self.piece = 0
        self.open: Optional[Callable] = None
        self.info: Optional[Callable] = None
        self.hover = False
        self.setCursor(Qt.PointingHandCursor)

    def info_rect(self) -> QRect:
        return QRect(self.width() - 44, 8, 36, 36)

    def enterEvent(self, e) -> None:
        self.hover = True
        self.update()

    def leaveEvent(self, e) -> None:
        self.hover = False
        self.update()

    def mouseReleaseEvent(self, e) -> None:
        if e.button() != Qt.LeftButton:
            return
        if self.info_rect().adjusted(-4, -4, 4, 4).contains(e.position().toPoint()):
            if self.info:
                self.info()
        elif self.open:
            self.open()

    def paintEvent(self, _e) -> None:
        g = QPainter(self)
        g.setRenderHint(QPainter.Antialiasing)
        w, h = self.width(), self.height()
        back = Pal.blend(Pal.panel, Pal.text, 0.10) if self.hover else Pal.panel
        g.setPen(QPen(ORANGE if self.hover else Pal.frame, 2))
        g.setBrush(back)
        g.drawPath(gfx.rounded(QRectF(1, 1, w - 3, h - 3), 18))
        size = min(w - 40, h - 64)
        icon = QRectF((w - size) / 2, 14, size, size)
        if self.piece != 0:
            g.setPen(Qt.NoPen)
            g.setBrush(theme.board().light)
            g.drawPath(gfx.rounded(icon, 14))
            gfx.draw_piece(g, self.piece, QRectF(icon.x() + size * 0.06, icon.y() + size * 0.06, size * 0.88, size * 0.88),
                           theme.piece_set().look == theme.INVISIBLE)
        elif self.icon_text:
            g.setPen(Qt.NoPen)
            g.setBrush(ORANGE)
            g.drawPath(gfx.rounded(icon, 14))
            g.setPen(C(255, 255, 255))
            g.setFont(gfx.pixel_font(size * 0.36, True))
            g.drawText(icon, Qt.AlignCenter, self.icon_text)
        g.setPen(Pal.text)
        g.setFont(gfx.font(14, True))
        g.drawText(QRectF(4, icon.bottom() + 4, w - 8, h - icon.bottom() - 8), Qt.AlignCenter | Qt.TextWordWrap, t(self.title))
        ir = QRectF(self.info_rect())
        g.setBrush(C(40, 110, 205))
        g.setPen(QPen(C(255, 255, 255), 2))
        g.drawEllipse(ir)
        f = gfx.pixel_font(15, True, True, "Georgia")
        g.setFont(f)
        g.drawText(ir.adjusted(0, 1, 0, 1), Qt.AlignCenter, "i")
        g.end()


# ---------------------------------------------------------------- the window

EXPLORE, CAPTURE, RULE = "explore", "capture", "rule"
EN_PASSANT, CASTLE, MATE, STALEMATE, PERPETUAL, FORK = "ep", "castle", "mate", "stalemate", "perpetual", "fork"
PIECE_NAMES = ("", "Pawn", "Knight", "Bishop", "Rook", "Queen", "King")


def piece_info(tp: int) -> str:
    if tp == rules.K:
        return ("The king moves one square in any direction: forward, backward, sideways or diagonally.\n\n"
                "He is the most important piece: if your king is attacked (\"check\") you must get him out of danger at once. "
                "The king may never move to a square that is attacked. If he cannot escape, it is checkmate and the game is lost.\n\n"
                "Special move: castling, together with a rook.")
    if tp == rules.Q:
        return ("The queen moves any number of squares in a straight line: forward, backward, sideways or diagonally.\n\n"
                "She combines the rook and the bishop and is the strongest piece (worth about 9 pawns). "
                "She cannot jump over other pieces.")
    if tp == rules.R:
        return ("The rook moves any number of squares in a straight line: forward, backward or sideways – but never diagonally.\n\n"
                "It is worth about 5 pawns and is very strong on open lines. It cannot jump over other pieces. "
                "Together with the king it can castle.")
    if tp == rules.B:
        return ("The bishop moves any number of squares diagonally.\n\n"
                "Because of that it always stays on squares of the same colour – each side has a light-squared and a dark-squared bishop. "
                "It is worth about 3 pawns and cannot jump over other pieces.")
    if tp == rules.N:
        return ("The knight moves in an \"L\": two squares in one direction and then one square to the side.\n\n"
                "It is the only piece that can jump over other pieces. With every move it changes the colour of its square. "
                "It is worth about 3 pawns.\n\nKnights are masters of the fork: attacking two pieces at once.")
    return ("The pawn moves one square straight forward. From its starting square it may also move two squares.\n\n"
            "It captures differently: one square diagonally forward. Pawns never move backward.\n\n"
            "When a pawn reaches the last row it is promoted – usually to a queen. Special capture: en passant.")


RULE_TITLES = {EN_PASSANT: "En passant", CASTLE: "Castling", MATE: "Checkmate", STALEMATE: "Stalemate",
               PERPETUAL: "Perpetual check", FORK: "Fork"}

RULE_INFO = {
    EN_PASSANT: ("When a pawn moves two squares from its starting square and lands right next to an enemy pawn, "
                 "the enemy pawn may capture it as if it had moved only one square.\n\n"
                 "The capturing pawn moves diagonally to the square the other pawn jumped over. "
                 "This is only allowed immediately on the very next move – later it is too late."),
    CASTLE: ("Castling moves the king two squares towards a rook, and the rook jumps over to the other side of the king.\n\n"
             "Allowed only if:\n• neither the king nor that rook has moved yet\n• all squares between them are empty\n"
             "• the king is not in check, and does not pass through or land on an attacked square."),
    MATE: ("Checkmate: the king is attacked (check) and there is no way to save him – he cannot move away, "
           "the attacker cannot be captured, and nothing can be put in between.\n\nWhoever is checkmated loses the game."),
    STALEMATE: ("Stalemate: the side to move is NOT in check, but has no legal move at all.\n\n"
                "Then the game ends immediately in a draw (\"Remis\"). So be careful when you are winning: "
                "always leave the opponent's king a move – unless it is checkmate!"),
    PERPETUAL: ("If the same position appears three times (with the same player to move), the game is a draw by threefold repetition.\n\n"
                "Perpetual check uses this: the weaker side keeps giving check again and again, the other king cannot escape, "
                "and the positions repeat. A great rescue when you are behind!"),
    FORK: ("A fork is one move that attacks two (or more) pieces at the same time. The opponent can only save one of them.\n\n"
           "The knight is famous for forks, because it attacks in a way the other pieces cannot block."),
}

DRAW_INFO = ("A game of chess ends in a draw (\"Remis\") when:\n\n"
             "• Stalemate – the side to move is not in check but has no legal move.\n"
             "• Threefold repetition – the same position appears three times (for example by perpetual check).\n"
             "• 50-move rule – for 50 moves in a row by each side no pawn has moved and nothing has been captured. "
             "Then either player can claim a draw (in this app the game is drawn automatically).\n"
             "• Insufficient material – nobody can checkmate any more, e.g. king against king, or king and bishop against king.\n"
             "• Agreement – both players agree to a draw.")


class LearnForm(Dialog):
    """Overview of pieces and rules, lessons with exercises."""

    def __init__(self, parent=None):
        scr = QGuiApplication.primaryScreen()
        wa = scr.availableGeometry() if scr else QRect(0, 0, 1280, 920)
        w, h = min(1240, wa.width() - 40), min(880, wa.height() - 40)
        super().__init__(parent, "Learn Chess", w, h)
        self.rng = random.Random()
        self.timer = QTimer(self)
        self.timer.setSingleShot(True)
        self.timer.timeout.connect(self._tick)
        self.timer_action: Optional[Callable] = None
        self.mode = EXPLORE
        self.kind: Optional[str] = None
        self.piece = rules.P
        self.pos = Position()
        self.start = Position()
        self.hist: List[Position] = []
        self.selected = self.fork_target = -1
        self.fork_stage = 0
        self.locked = False
        self.mode_buttons: List[FlatButton] = []
        self.info_dialog: Optional[Dialog] = None   # tests
        self._build_home(w, h)
        self._build_lesson(w, h)
        self.lesson.setVisible(False)

    # timers
    def after(self, ms: int, a: Callable) -> None:
        self.timer.stop()
        self.timer_action = a
        self.timer.start(ms)

    def cancel_timer(self) -> None:
        self.timer.stop()
        self.timer_action = None

    def _tick(self) -> None:
        a, self.timer_action = self.timer_action, None
        if a:
            a()

    def run_timer_now(self) -> None:
        """Tests: fire a pending timer at once."""
        if self.timer.isActive():
            self.timer.stop()
            self._tick()

    # building
    def _build_home(self, w: int, h: int) -> None:
        self.home = QWidget(self)
        self.home.setGeometry(0, 0, w, h)
        center = Qt.AlignHCenter | Qt.AlignVCenter
        make_label(self.home, "Learn Chess", 0, 14, w, 60, 30, True, color=Pal.text, align=center)
        make_label(self.home, "Click a piece or a rule to start a lesson with exercises.  Click (i) for a short explanation.",
                   0, 74, w, 30, 12, color=Pal.text_dim, align=center)
        margin, gap = 36, 16
        tile_w = (w - 2 * margin - 5 * gap) // 6
        avail = h - 120 - 80 - 2 * 40
        piece_h = min(tile_w + 50, avail * 55 // 100)
        rule_h = min(tile_w + 30, avail - piece_h)
        y = 112
        make_label(self.home, "The pieces", margin, y, 400, 34, 15, True, color=Pal.text_soft)
        y += 40
        self.tiles: List[LearnTile] = []
        for i, tp in enumerate((rules.K, rules.Q, rules.R, rules.B, rules.N, rules.P)):
            tl = LearnTile(self.home)
            tl.title, tl.piece = PIECE_NAMES[tp], tp
            tl.setGeometry(margin + i * (tile_w + gap), y, tile_w, piece_h)
            tl.open = lambda tp=tp: self.open_piece(tp)
            tl.info = lambda tp=tp: self.show_info(PIECE_NAMES[tp], piece_info(tp))
            self.tiles.append(tl)
        y += piece_h + 20
        make_label(self.home, "Special rules", margin, y, 400, 34, 15, True, color=Pal.text_soft)
        y += 40
        kinds = (EN_PASSANT, CASTLE, MATE, STALEMATE, PERPETUAL)
        icons = (rules.P, rules.R, -rules.K, 0, 0)
        for i in range(6):
            tl = LearnTile(self.home)
            tl.setGeometry(margin + i * (tile_w + gap), y, tile_w, rule_h)
            if i < len(kinds):
                k = kinds[i]
                tl.title, tl.piece = RULE_TITLES[k], icons[i]
                if k == STALEMATE:
                    tl.icon_text = "½"
                if k == PERPETUAL:
                    tl.icon_text = "+ + +"
                tl.open = lambda k=k: self.open_rule(k)
                tl.info = lambda k=k: self.show_info(RULE_TITLES[k], RULE_INFO[k])
            else:
                tl.title, tl.icon_text = "Draws & 50 moves", "50"
                tl.open = tl.info = lambda: self.show_info("Draws & the 50-move rule", DRAW_INFO)
            self.tiles.append(tl)
        close = FlatButton("Close", Pal.btn, self.home)
        close.setGeometry(w - margin - 160, h - 62, 160, 44)
        close.clicked.connect(self.accept)

    def _build_lesson(self, w: int, h: int) -> None:
        self.lesson = QWidget(self)
        self.lesson.setGeometry(0, 0, w, h)
        bs = h - 40
        if w - bs - 70 < 360:
            bs = w - 430
        bs = bs // 8 * 8
        self.board = LearnBoard(self.lesson)
        self.board.setGeometry(20, (h - bs) // 2, bs, bs)
        self.board.square_clicked = self.on_square
        self.panel_x = bs + 50
        self.panel_w = w - self.panel_x - 24
        self.l_title = make_label(self.lesson, "", 0, 0, 10, 10, 26, True, color=Pal.text, translate=False)
        self.l_text = make_label(self.lesson, "", 0, 0, 10, 10, 11.5, color=Pal.text_soft, translate=False)
        self.l_task = make_label(self.lesson, "", 0, 0, 10, 10, 13, True, color=Pal.accent_blue, translate=False)
        self.l_feedback = make_label(self.lesson, "", 0, 0, 10, 10, 13, True, color=Pal.accent_green, translate=False)
        self.btn_back = FlatButton("← All lessons", Pal.btn, self.lesson)
        self.btn_back.setGeometry(self.panel_x, h - 66, self.panel_w, 46)
        self.btn_back.clicked.connect(self.back_home)
        self.btn_new = FlatButton("New exercise", ORANGE, self.lesson)
        self.btn_new.set_colors(ORANGE, C(255, 255, 255))
        self.btn_new.setGeometry(self.panel_x, h - 122, self.panel_w, 46)
        self.btn_new.clicked.connect(self.new_exercise)

    def back_home(self) -> None:
        self.cancel_timer()
        self.lesson.setVisible(False)
        self.home.setVisible(True)

    def _relayout(self) -> None:
        y = 24
        for l in (self.l_title, self.l_text, self.l_task, self.l_feedback):
            fm = QFontMetrics(l.font())
            r = fm.boundingRect(QRect(0, 0, self.panel_w, 2000), Qt.TextWordWrap, l.text() or " ")
            l.setGeometry(self.panel_x, y, self.panel_w, r.height() + 6)
            y += r.height() + (10 if l is self.l_title else 18)

    def set_texts(self, task: str, feedback: str, good: bool) -> None:
        self._task_key = task
        self.l_task.setText(t(task))
        self.l_feedback.setText(t(feedback))
        set_color(self.l_feedback, Pal.accent_green if good else Pal.accent_red)
        self._relayout()

    def _set_mode_buttons(self, buttons) -> None:
        for b in self.mode_buttons:
            b.deleteLater()
        self.mode_buttons = []
        y = self.btn_new.y() - 56
        for text, action in reversed(buttons):
            b = FlatButton(text, Pal.view, self.lesson)
            b.setGeometry(self.panel_x, y, self.panel_w, 46)
            b.clicked.connect(action)
            b.show()
            self.mode_buttons.append(b)
            y -= 56

    def _show_lesson(self, title: str, text: str) -> None:
        self.home.setVisible(False)
        self.lesson.setVisible(True)
        self.l_title.setText(t(title))
        self.l_text.setText(t(text))

    def open_piece(self, tp: int) -> None:
        self.piece = tp
        self._show_lesson(PIECE_NAMES[tp], piece_info(tp))
        b = [("Try it out", self.start_explore), ("Exercise: capture them all", self.start_capture)]
        if tp == rules.N:
            b.append(("Exercise: fork", lambda: self.start_rule(FORK)))
        self._set_mode_buttons(b)
        self.start_explore()

    def open_rule(self, k: str) -> None:
        self._show_lesson(RULE_TITLES[k], RULE_INFO[k])
        self._set_mode_buttons([])
        self.start_rule(k)

    def new_exercise(self) -> None:
        if self.mode in (EXPLORE, CAPTURE):
            self.start_capture()
        else:
            self.start_rule(self.kind)

    def show_pos(self, p: Position) -> None:
        self.pos = p
        self.board.pos = p
        self.board.selected = self.selected
        self.board.dots = self._dots()
        self.board.update()

    def _reset_marks(self) -> None:
        self.selected = self.board.red = self.board.green = -1
        self.locked = False

    def start_explore(self) -> None:
        self.cancel_timer()
        self.mode, self.kind = EXPLORE, None
        self._reset_marks()
        p = Position()
        if self.piece == rules.P:
            p.b[52], p.b[43] = rules.P, -rules.P   # e2, d3 – something to capture
        else:
            p.b[35] = self.piece                   # d4
        set_text(self.btn_new, "Start the exercise")
        self.set_texts(t("Click the piece and then one of the marked squares. Move it around and see where it can go.") +
                       (" " + t("Try capturing the black pawn!") if self.piece == rules.P else ""), "", True)
        self.show_pos(p)

    @staticmethod
    def remaining(p: Position) -> int:
        return sum(1 for v in p.b if v < 0)

    def start_capture(self) -> None:
        self.cancel_timer()
        self.mode, self.kind = CAPTURE, None
        self._reset_marks()
        self.start = capture_puzzle(self.piece, self.rng)
        set_text(self.btn_new, "New exercise")
        self.set_texts("Capture ALL the black pieces!\nEvery move must capture a piece – you may not move to an empty square!",
                       t(f"{self.remaining(self.start)} pieces left"), True)
        self.show_pos(self.start.clone())

    def start_rule(self, k: str) -> None:
        self.cancel_timer()
        self.mode, self.kind = RULE, k
        self._reset_marks()
        self.hist = []
        self.fork_stage = 0
        set_text(self.btn_new, "New exercise")
        if k == EN_PASSANT:
            after, before = en_passant_puzzle(self.rng)
            self.start = after
            self.locked = True
            self.set_texts("Watch Black's next move …", "", True)
            self.show_pos(before)

            def go():
                self.locked = False
                self.set_texts("Black's pawn just jumped two squares and landed next to your pawn. Capture it en passant!", "", True)
                self.show_pos(self.start.clone())
            self.after(1100, go)
            return
        if k == CASTLE:
            self.start = castle_puzzle(self.rng)
            self.set_texts("Castle! But careful: on one side the king would pass through an attacked square. "
                           "Click the king, then the square two steps to the left or right.", "", True)
        elif k == MATE:
            self.start = mate_puzzle(self.rng)
            self.set_texts("Checkmate the black king in one move!", "", True)
        elif k == STALEMATE:
            self.start = stalemate_puzzle(self.rng)
            self.set_texts("Put Black in stalemate with one move: Black must NOT be in check, but must have no legal move left.", "", True)
        elif k == PERPETUAL:
            self.start = perpetual_puzzle(self.rng)
            self.hist.append(self.start)
            self.set_texts("Black has much more material and would win. Save the game: give check with EVERY move "
                           "until the same position has appeared three times!", "", True)
        elif k == FORK:
            self.start, self.fork_target = fork_puzzle(self.rng)
            self.set_texts(self._q("Find a knight fork: jump to a square where the knight gives check AND attacks the black queen at the same time.",
                                   "Find a knight fork: jump to a square where the knight gives check AND attacks the black rook at the same time."), "", True)
        self.show_pos(self.start.clone())

    def _q(self, queen: str, rook: str) -> str:
        """Sentence for a queen or a rook as fork target."""
        v = abs(self.start.b[self.fork_target]) if self.fork_target >= 0 else rules.Q
        return queen if v == rules.Q else rook

    def retry(self) -> None:
        self._reset_marks()
        self.hist = [self.start] if self.kind == PERPETUAL else []
        self.fork_stage = 0
        self.show_pos(self.start.clone())

    @property
    def show_dots(self) -> bool:
        return not (self.mode == RULE and self.kind == CASTLE)

    def _dots(self) -> List[int]:
        if self.selected < 0 or not self.show_dots:
            return []
        if self.mode == RULE:
            out = []
            for m in rules.legal_moves(self.pos):
                if m.frm == self.selected and m.to not in out:
                    out.append(m.to)
            return out
        return piece_targets(self.pos.b, self.selected)

    def on_square(self, sq: int) -> None:
        if self.locked:
            return
        if self.mode == RULE and not self.pos.white_to_move:
            return
        if self.selected < 0 or self.pos.b[sq] > 0:
            self.selected = -1 if sq == self.selected or self.pos.b[sq] <= 0 else sq
            self.show_pos(self.pos)
            return
        frm = self.selected
        self.selected = -1
        if self.mode == RULE:
            for m in rules.legal_moves(self.pos):
                if m.frm == frm and m.to == sq:
                    self.rule_move(Move(frm, sq, 0 if m.promo == 0 else rules.Q))
                    return
            if self.kind == CASTLE and self.pos.b[frm] == rules.K and sq in (58, 62):
                self.set_texts(self._task_key, "Not allowed! On this side the king would pass through (or land on) a square attacked by Black.", False)
            elif not self.show_dots:
                self.set_texts(self._task_key, "That move is not possible.", False)
            self.show_pos(self.pos)
            return
        if sq not in piece_targets(self.pos.b, frm):
            self.show_pos(self.pos)
            return
        n = self.pos.clone()
        capture = n.b[sq] < 0
        n.b[sq], n.b[frm] = n.b[frm], 0
        n.last_from, n.last_to = frm, sq
        if self.mode == EXPLORE:
            if n.b[sq] == rules.P and sq // 8 == 0:
                n.b[sq] = rules.Q
                self.set_texts(self._task_key, "Promotion! The pawn reached the last row and became a queen.", True)
            elif capture:
                self.set_texts(self._task_key, "Captured!", True)
            self.show_pos(n)
            return
        if not capture:   # capture exercise
            self.show_pos(n)
            self.board.red = sq
            self.fail("Oops – that square was empty. Every move must capture a piece!")
            return
        sounds.capture()
        self.show_pos(n)
        left = self.remaining(n)
        if left == 0:
            self.success("Excellent! You captured all the pieces.")
            return
        if not any(n.b[x] < 0 for x in piece_targets(n.b, sq)):
            self.board.red = sq
            self.fail("No piece can be captured from here any more – try a different order!")
            return
        self.set_texts(self._task_key, f"{left} " + ("piece left" if left == 1 else "pieces left"), True)

    def rule_move(self, m: Move) -> None:
        before = self.pos
        after = rules.apply(self.pos, m)
        pawn = abs(before.b[m.frm]) == rules.P
        self.show_pos(after)
        k = self.kind
        if k == EN_PASSANT:
            if pawn and m.to == before.ep:
                self.success("Perfect – that's en passant! Your pawn captured the black pawn as if it had moved only one square.")
            else:
                self.board.red = m.to
                self.fail("That was not the en passant capture. Move your pawn diagonally behind the black pawn.")
        elif k == CASTLE:
            if before.b[m.frm] == rules.K and abs(m.to - m.frm) == 2:
                self.success("Well done! You castled: the king moved two squares and the rook jumped over him.")
            else:
                self.board.red = m.to
                self.fail("That's not castling. Click the king and then the square two steps to the side.")
        elif k == MATE:
            r = rules.result(after)
            if r == GameResult.CHECKMATE:
                self.board.green = m.to
                self.success("Checkmate! The black king cannot escape.")
            else:
                self.board.red = m.to
                self.fail("Check – but not mate. The king can still escape or capture." if rules.in_check(after) else
                          "Oh no – that's stalemate, which is only a draw!" if r == GameResult.STALEMATE else
                          "That's not checkmate. Try again!")
        elif k == STALEMATE:
            r = rules.result(after)
            if r == GameResult.STALEMATE:
                self.board.green = m.to
                self.success("Stalemate! Black is not in check but cannot move – the game is a draw.")
            else:
                self.board.red = m.to
                self.fail("That's checkmate, not stalemate! In stalemate the king must NOT be in check." if r == GameResult.CHECKMATE else
                          "That's check. In stalemate the king must NOT be in check." if rules.in_check(after) else
                          "Black can still move. Take away every move without giving check.")
        elif k == PERPETUAL:
            if not rules.in_check(after):
                self.board.red = m.to
                self.fail("No check! Now Black would use the extra material and win. Every move must be check.")
                return
            self.hist.append(after)
            if self._check_repetition():
                return
            self.locked = True
            self.set_texts(self._task_key, t("Check!") + " " + t(self._repeat_text()), True)

            def reply():
                replies = rules.legal_moves(self.pos)
                if not replies:
                    self.success("Checkmate – even better than a draw!")
                    return
                n = rules.apply(self.pos, replies[self.rng.randrange(len(replies))])
                self.hist.append(n)
                self.show_pos(n)
                if self._check_repetition():
                    return
                self.locked = False
                self.set_texts(self._task_key, t("The king escaped.") + " " + t(self._repeat_text()) + " " + t("Give check again!"), True)
            self.after(650, reply)
        elif k == FORK:
            if self.fork_stage == 0:
                fork = before.b[m.frm] == rules.N and rules.in_check(after) and knight_hits(m.to, self.fork_target)
                if not fork:
                    self.board.red = m.to
                    self.fail(self._q("That's not a fork. Look for a knight jump that checks the king AND attacks the queen.",
                                      "That's not a fork. Look for a knight jump that checks the king AND attacks the rook."))
                    return
                self.board.green = m.to
                self.locked = True
                self.set_texts(self._task_key, self._q("Fork! The knight attacks the king and the queen. Black has to save the king …",
                                                       "Fork! The knight attacks the king and the rook. Black has to save the king …"), True)

                def reply():
                    replies = rules.legal_moves(self.pos)
                    if not replies:
                        self.success("That's even checkmate!")
                        return
                    self.board.green = -1
                    self.show_pos(rules.apply(self.pos, replies[self.rng.randrange(len(replies))]))
                    self.fork_stage = 1
                    self.locked = False
                    self.set_texts(self._q("Now take the queen!", "Now take the rook!"), "", True)
                self.after(1000, reply)
            elif m.to == self.fork_target:
                self.board.green = m.to
                self.success(self._q("You won the queen with a fork. Great job!", "You won the rook with a fork. Great job!"))
            else:
                self.board.red = m.to
                self.fail(self._q("You missed the queen! Try again.", "You missed the rook! Try again."))

    def _repeat_count(self) -> int:
        key = rules.repetition_key(self.hist[-1])
        return sum(1 for p in self.hist if rules.repetition_key(p) == key)

    def _repeat_text(self) -> str:
        n = self._repeat_count()
        return "" if n <= 1 else f"This position has now appeared {n} times."

    def _check_repetition(self) -> bool:
        if rules.result_in_history(self.hist, len(self.hist) - 1) != GameResult.REPETITION:
            return False
        self.success("Draw by threefold repetition! The same position appeared three times – you saved the game with perpetual check.")
        return True

    def success(self, text: str) -> None:
        self.cancel_timer()
        self.locked = True
        set_text(self.btn_new, "Next exercise")
        sounds.check()
        self.set_texts(self._task_key, text, True)
        self.last_result = "success"
        self.board.update()

    def fail(self, text: str) -> None:
        self.locked = True
        self.set_texts(self._task_key, t(text) + "\n" + t("The exercise starts again …"), False)
        self.last_result = "fail"
        self.board.update()
        self.after(1900, self.retry)

    def show_info(self, title: str, text: str) -> None:
        w = 620
        body_font = gfx.font(12)
        r = QFontMetrics(body_font).boundingRect(QRect(0, 0, w - 48, 3000), Qt.TextWordWrap, t(text))
        hgt = 70 + r.height() + 10 + 16 + 44 + 20
        d = Dialog(self, title, w, hgt)
        d.label(title, 24, 18, w - 48, 44, 20, True, color=Pal.text)
        d.label(text, 24, 70, w - 48, r.height() + 10, 12, color=Pal.text_soft)
        d.button("OK", Pal.green, w - 24 - 140, 70 + r.height() + 26, 140, 44, True)
        self.info_dialog = d
        d.exec()
        self.info_dialog = None
