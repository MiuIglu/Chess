"""All dialogs of the game. Port of src/Dialogs.cs and L.Choose (src/Lang.cs).
Positions and sizes are the same as in the Windows version."""
from __future__ import annotations

import random
from typing import List, Optional, Tuple

from PySide6.QtCore import QRect, QRectF, QSize, Qt
from PySide6.QtGui import QColor, QIcon, QPainter, QPen, QPixmap
from PySide6.QtWidgets import (QComboBox, QFileDialog, QLineEdit, QListWidget, QSlider, QWidget)

from . import custom_art, gfx, lang, msg, openings, rules, sounds, stats, stockfish, theme, trainer
from .lang import t
from .theme import BRILLIANT, C, ColorTheme, COLOR_THEMES, Pal
from .widgets import (Dialog, FlatButton, PaintBox, RoundBadge, ToggleButton, checked_index, css,
                      make_check, retranslate_all, set_color, set_text, set_tip)


# ---------------------------------------------------------------- promotion and name

def ask_promotion(parent: Optional[QWidget], white: bool) -> int:
    d = Dialog(parent, "Promotion – choose a piece", 4 * 100 + 10, 110)
    result = {"v": rules.Q}
    b = theme.board()
    for i, o in enumerate((rules.Q, rules.R, rules.B, rules.N)):
        def paint(g, r, o=o, i=i):
            g.fillRect(r, b.light if i % 2 == 0 else b.dark)
            gfx.draw_piece(g, o if white else -o, r, True)
        box = PaintBox(d, paint, QRect(5 + i * 100, 5, 95, 100))
        box.setCursor(Qt.PointingHandCursor)
        box.clicked.connect(lambda _p, o=o: (result.__setitem__("v", o), d.accept()))
    d.exec()
    return result["v"]


def ask_name(parent: Optional[QWidget], default_name: str) -> Optional[str]:
    """The entered name, or None if cancelled."""
    d = Dialog(parent, "Save game", 440, 160)
    d.label("Name of the game:", 16, 14, 400, 26, 11, True)
    tb = QLineEdit(d)
    tb.setGeometry(16, 46, 408, 30)
    tb.setFont(gfx.font(12))
    tb.setText(default_name)
    tb.setMaxLength(80)
    tb.selectAll()
    tb.setStyleSheet(f"background:{css(Pal.panel)};color:{css(Pal.text)};border:1px solid {css(Pal.frame)};")
    d.button("Save", Pal.green, 16, 104, 200, 42, True)
    d.button("Cancel", Pal.btn, 224, 104, 200, 42, False)
    tb.setFocus()
    if d.exec() != Dialog.Accepted:
        return None
    name = tb.text().strip()
    return name or default_name


# ---------------------------------------------------------------- trainer

TRAINER_COLORS = ("White", "Black", "Random", "Alternate")


def _add_color_choice(d: Dialog, y: int, current: int) -> List[ToggleButton]:
    """ "Your color" row with four toggle buttons (0 White, 1 Black, 2 Random, 3 Alternate)."""
    d.label("Your color", 24, y, 472, 26, 12, True)
    out = []
    for i, name in enumerate(TRAINER_COLORS):
        rb = ToggleButton(name, d)
        rb.setGeometry(24 + i * 120, y + 28, 112, 38)
        rb.setChecked(i == current)
        out.append(rb)
    return out


def ask_trainer_color(parent, color: int) -> Optional[int]:
    """Short color picker before a trainer game when the intro is switched off."""
    d = Dialog(parent, "Personal Trainer", 520, 160)
    rbs = _add_color_choice(d, 14, color)
    d.button("Start training", Pal.menu_purple, 24, 96, 230, 46, True)
    d.button("Cancel", Pal.btn, 266, 96, 230, 46, False)
    if d.exec() != Dialog.Accepted:
        return None
    return checked_index(rbs, color)


TRAINER_INTRO = ("The trainer is an opponent that adapts to the way you play.\n\n"
                 "•  It starts at 800 Elo.\n"
                 "•  After each of your moves, Stockfish checks how good it was:\n"
                 "     Excellent +6   ·   Good +3   ·   Inaccuracy −1\n"
                 "     Mistake −5   ·   Blunder −10\n"
                 "•  Win a game: +40   ·   Lose: −40   ·   Draw: +5\n"
                 "•  Its rating is saved, so it keeps adapting game after game.\n"
                 "•  Choose your color below. No take-backs!\n\n"
                 "Play your best moves and the trainer grows with you.")

MIDDLE_INTRO = ("Skip the opening and jump straight into the middlegame.\n\n"
                "•  You start in a random middlegame position – the opening is over, "
                "and maybe some pieces have already been traded.\n"
                "•  Every position is new: none is ever given to you twice.\n"
                "•  Your opponent is your Personal Trainer at its current Elo. This training doesn't change your rating.\n"
                "•  When only a few pieces are left (for example just rooks, or a knight each), "
                "you can choose to finish the training or play on until the end.")

END_INTRO = ("Practise the most important phase for winning games: the endgame.\n\n"
             "•  You start in a random endgame with little material – for example "
             "rook vs rook, knight vs bishop or two rooks each, plus some pawns.\n"
             "•  Positions are roughly balanced, and none is ever given to you twice.\n"
             "•  Your opponent is your Personal Trainer at its current Elo. This training doesn't change your rating.\n"
             "•  Play until checkmate or a draw (stalemate, repetition, 50-move rule).")


def show_trainer_intro(parent, kind: str, current_elo: int, color: int) -> Optional[Tuple[int, bool]]:
    """Explains the trainer / the training before it starts.
    Returns (color, don't show again), or None if the player cancels."""
    from . import training
    title = {training.MIDDLEGAME: "Middlegame Training", training.ENDGAME: "Endgame Training"}.get(kind, "Personal Trainer")
    body = {training.MIDDLEGAME: MIDDLE_INTRO, training.ENDGAME: END_INTRO}.get(kind, TRAINER_INTRO)
    d = Dialog(parent, title, 520, 540)
    d.label(title, 24, 18, 472, 40, 18, True, color=Pal.accent_purple)
    d.label(body, 24, 66, 472, 250, 11, color=Pal.text_soft)
    rating = d.label("", 24, 322, 472, 30, 13, True, color=Pal.accent_yellow, translate=False)
    rating.setText(t(f"Current trainer rating:  {current_elo} Elo"))
    buttons = _add_color_choice(d, 360, color)
    dont = make_check(d, "Don't show this again", 24, 430, 300, 28, 10, color=Pal.text_dim)
    d.button("Start training", Pal.menu_purple, 24, 474, 230, 48, True)
    d.button("Cancel", Pal.btn, 266, 474, 230, 48, False)
    if d.exec() != Dialog.Accepted:
        return None
    return checked_index(buttons, color), dont.isChecked()


# ---------------------------------------------------------------- design

class Tile(PaintBox):
    """A clickable tile in the design dialog."""

    def __init__(self, parent, draw, rect):
        super().__init__(parent, self._paint, rect)
        self.draw = draw
        self.selected = False
        self.deletable = False   # own uploaded design: a red × deletes it
        self.setCursor(Qt.PointingHandCursor)

    def delete_box(self) -> QRect:
        dd = max(18, self.width() // 4)
        return QRect(self.width() - dd - 4, self.height() - dd - 4, dd, dd)

    def _paint(self, g: QPainter, r: QRectF) -> None:
        g.fillRect(r, Pal.background)
        self.draw(g, QRectF(4, 4, self.width() - 8, self.height() - 8))
        if self.deletable:
            x = QRectF(self.delete_box())
            g.setPen(Qt.NoPen)
            g.setBrush(C(210, 60, 50))
            g.drawEllipse(x)
            g.setPen(QPen(C(255, 255, 255), max(2.0, x.width() / 8)))
            m = x.width() / 3
            g.drawLine(x.left() + m, x.top() + m, x.right() - m, x.bottom() - m)
            g.drawLine(x.right() - m, x.top() + m, x.left() + m, x.bottom() - m)
        if self.selected:
            green = C(129, 182, 76)
            g.setPen(QPen(green, 4))
            g.setBrush(Qt.NoBrush)
            g.drawRect(QRectF(2, 2, self.width() - 5, self.height() - 5))
            dd = self.width() * 0.3
            x, y = self.width() - dd - 7, 7
            g.setPen(Qt.NoPen)
            g.setBrush(green)
            g.drawEllipse(QRectF(x, y, dd, dd))
            g.setPen(QPen(Pal.text, max(2.0, dd / 7)))
            from PySide6.QtCore import QPointF
            g.drawPolyline([QPointF(x + dd * 0.25, y + dd * 0.52), QPointF(x + dd * 0.43, y + dd * 0.7),
                            QPointF(x + dd * 0.76, y + dd * 0.32)])


def _draw_upload_tile(g: QPainter, r: QRectF) -> None:
    """The "Upload" tile: dashed frame with a plus sign."""
    pen = QPen(Pal.text_dim, 2)
    pen.setStyle(Qt.DashLine)
    g.setPen(pen)
    g.setBrush(Qt.NoBrush)
    g.drawRect(QRectF(r.x() + 2, r.y() + 2, r.width() - 5, r.height() - 5))
    g.setPen(Pal.text_dim)
    g.setFont(gfx.font(20, True))
    g.drawText(QRectF(r.x(), r.y() + 4, r.width(), r.height() / 2 + 6), Qt.AlignHCenter | Qt.AlignTop, "+")
    g.setFont(gfx.font(9, True))
    g.drawText(QRectF(r.x(), r.y() + r.height() * 0.58, r.width(), 20), Qt.AlignHCenter | Qt.AlignTop, t("Upload"))


INVISIBLE_INFO = ("Invisible pieces\n\n"
                  "With this set the pieces are NOT shown on the board – the squares stay empty. "
                  "You have to remember where every piece is, like playing blindfold.\n\n"
                  "You still play normally: click the square of one of your pieces, and its legal moves are shown. "
                  "Captured pieces and the promotion choice stay visible.\n\n"
                  "Choose another piece set at any time to see the pieces again.")

# Tests can replace these to pick files without a file dialog
pick_board_file = None
pick_piece_files = None


def show_design(parent) -> bool:
    """Lets the player pick a board and a piece set; True if something was changed and saved.
    Uploading or deleting an own design rebuilds the window (it is opened again)."""
    old_board, old_pieces = theme.board().name, theme.piece_set().name
    files_changed = False
    while True:
        r = _design_window(parent)
        if r == "retry":
            files_changed = True
            continue
        if r == "ok":
            theme.save()
            return True
        theme.board_index = next((i for i, b in enumerate(theme.boards) if b.name == old_board), 0)
        theme.piece_index = next((i for i, s in enumerate(theme.pieces) if s.name == old_pieces), 0)
        if files_changed:
            theme.save()
        return files_changed


def _upload_board(parent) -> Optional[theme.BoardTheme]:
    if pick_board_file:
        path = pick_board_file()
    else:
        path, _ = QFileDialog.getOpenFileName(
            parent, t("Upload your board – one square picture of the whole board (PNG, JPG, BMP)"),
            "", custom_art.BOARD_FORMATS)
    if not path:
        return None
    err, added = custom_art.import_board(path)
    if err:
        msg.show(parent, err, "Upload board", "ok", "warning")
        return None
    return added


def _upload_pieces(parent) -> Optional[theme.PieceSet]:
    if pick_piece_files:
        paths = pick_piece_files()
    else:
        paths, _ = QFileDialog.getOpenFileNames(
            parent, t("Upload your pieces – select all 12 PNG files (wK, wQ, … bP)"), "", custom_art.PIECE_FORMATS)
    if not paths:
        return None
    err, added = custom_art.import_pieces(paths)
    if err:
        msg.show(parent, err, "Upload pieces", "ok", "warning")
        return None
    return added


last_design_dialog: Optional[Dialog] = None   # tests


def _design_window(parent) -> str:
    global last_design_dialog
    T, G, COLS = 84, 8, 6
    board_rows = (len(theme.boards) + 1 + COLS - 1) // COLS
    piece_rows = (len(theme.pieces) + 1 + COLS - 1) // COLS
    W = 24 + COLS * (T + G) + 24 + 300
    H = max(560, 24 + board_rows * (T + G) + 76 + piece_rows * (T + G) + 16)
    d = Dialog(parent, "Design", W, H)
    last_design_dialog = d
    outcome = {"v": "cancel"}
    d.label("Board", 24, 14, 300, 30, 14, True)
    d.label("Pieces", 24, 24 + board_rows * (T + G) + 40, 300, 30, 14, True)

    demo = ((-4, -2, -6, -5), (-1, -1, 0, -3), (0, 3, 1, 0), (4, 5, 6, 2))
    px = 24 + COLS * (T + G) + 20

    def paint_preview(g, r):
        sq = r.width() / 4
        for rr in range(4):
            for cc in range(4):
                rc = QRectF(cc * sq, rr * sq, sq, sq)
                theme.fill_square(g, rc, (rr + cc) % 2 == 0)
                gfx.draw_piece(g, demo[rr][cc], rc)

    preview = PaintBox(d, paint_preview, QRect(px, 50, 280, 280))
    names = d.label("", px, 340, 280, 50, 10.5, color=Pal.text_soft, translate=False)
    board_tiles: List[Tile] = []
    piece_tiles: List[Tile] = []

    def refresh():
        for i, tl in enumerate(board_tiles):
            tl.selected = i == theme.board_index
            tl.update()
        for i, tl in enumerate(piece_tiles):
            tl.selected = i == theme.piece_index
            tl.update()
        names.setText(t("Board:") + "  " + t(theme.board().name) + "\n" + t("Pieces:") + "  " + t(theme.piece_set().name))
        preview.update()

    def reopen():
        outcome["v"] = "retry"
        d.accept()

    def upload_board():
        added = _upload_board(d)
        if added is not None:
            theme.board_index = theme.boards.index(added)
            reopen()

    def upload_pieces():
        added = _upload_pieces(d)
        if added is not None:
            theme.piece_index = theme.pieces.index(added)
            reopen()

    for i in range(len(theme.boards) + 1):
        rect = QRect(24 + (i % COLS) * (T + G), 50 + (i // COLS) * (T + G), T, T)
        if i == len(theme.boards):
            tl = Tile(d, _draw_upload_tile, rect)
            tl.clicked.connect(lambda _p: upload_board())
            set_tip(tl, "Upload your own board (one square picture: PNG, JPG or BMP)")
            continue
        bt = theme.boards[i]

        def draw_board(g, r, bt=bt):
            h = r.width() / 2
            for q in range(4):
                theme.fill_square(g, QRectF(r.x() + (q % 2) * h, r.y() + (q // 2) * h, h, h), q in (0, 3), bt)

        tl = Tile(d, draw_board, rect)
        tl.deletable = custom_art.is_custom_board(bt)

        def click_board(p, tl=tl, bt=bt, k=i):
            if tl.deletable and tl.delete_box().contains(p.toPoint()):
                if msg.show(d, lang.f("Delete your board \"{0}\"?\n\nThe picture is removed from the app. This can't be undone.", t(bt.name)),
                            "Delete board", "yesno", "question") != "yes":
                    return
                custom_art.delete_board(bt)
                reopen()
                return
            theme.board_index = k
            refresh()

        tl.clicked.connect(click_board)
        tl.setToolTip(t(bt.name) + ("  " + t("(click × to delete)") if tl.deletable else ""))
        board_tiles.append(tl)

    py = 24 + board_rows * (T + G) + 76
    for i in range(len(theme.pieces) + 1):
        rect = QRect(24 + (i % COLS) * (T + G), py + (i // COLS) * (T + G), T, T)
        if i == len(theme.pieces):
            tl = Tile(d, _draw_upload_tile, rect)
            tl.clicked.connect(lambda _p: upload_pieces())
            set_tip(tl, "Upload your own pieces (12 PNG files: wK wQ wR wB wN wP bK bQ bR bB bN bP)")
            continue
        ps = theme.pieces[i]

        def draw_set(g, r, ps=ps):
            theme.fill_square(g, r, True)
            h = r.width() / 2
            if ps.look == theme.INVISIBLE:
                pen = QPen(C(90, 90, 90, 150), 1.5)
                pen.setStyle(Qt.DashLine)
                g.setPen(pen)
                g.setBrush(Qt.NoBrush)
                g.drawPath(gfx.glyph_path(gfx.OUTLINE[4], QRectF(r.x() + 4, r.y() + 2, r.width() - 8, r.height() - 8)))
                return
            gfx.draw_styled_piece(g, rules.N, QRectF(r.x() - 8, r.y() + h * 0.2, h + 18, h + 18), ps)
            gfx.draw_styled_piece(g, -rules.N, QRectF(r.x() + h - 10, r.y() + h * 0.2, h + 18, h + 18), ps)

        tl = Tile(d, draw_set, rect)
        tl.deletable = custom_art.is_custom_set(ps)

        def click_set(p, tl=tl, ps=ps, k=i):
            if tl.deletable and tl.delete_box().contains(p.toPoint()):
                if msg.show(d, lang.f("Delete your pieces \"{0}\"?\n\nThe pictures are removed from the app. This can't be undone.", t(ps.name)),
                            "Delete pieces", "yesno", "question") != "yes":
                    return
                custom_art.delete_pieces(ps)
                reopen()
                return
            was_invisible = theme.piece_set().look == theme.INVISIBLE
            theme.piece_index = k
            if theme.piece_set().look == theme.REAL3D:
                from . import render3d
                render3d.warmup(theme.piece_set().white1, theme.piece_set().black1)
            refresh()
            if theme.piece_set().look == theme.INVISIBLE and not was_invisible and theme.show_invisible_info:
                _, dont = msg.show_with_check(d, INVISIBLE_INFO, "Invisible pieces", check_text="Don't show this again")
                if dont:
                    theme.show_invisible_info = False
                    theme.save()

        tl.clicked.connect(click_set)
        tl.setToolTip(t(ps.name) + ("  " + t("(click × to delete)") if tl.deletable else ""))
        piece_tiles.append(tl)

    ok = d.button("Save", Pal.green, px, H - 66, 135, 46)
    ok.clicked.connect(lambda: (outcome.__setitem__("v", "ok"), d.accept()))
    d.button("Cancel", Pal.btn, px + 145, H - 66, 135, 46, False)

    upload_x = 24 + COLS * (T + G) - G - 150
    ub = d.button("Upload board…", Pal.btn, upload_x, 14, 150, 30)
    ub.setFont(gfx.font(9.5, True))
    ub.clicked.connect(upload_board)
    set_tip(ub, "One square picture of the whole 8x8 board (PNG, JPG or BMP), light square top-left")
    up = d.button("Upload pieces…", Pal.btn, upload_x, 24 + board_rows * (T + G) + 40, 150, 30)
    up.setFont(gfx.font(9.5, True))
    up.clicked.connect(upload_pieces)
    set_tip(up, "12 PNG pictures with transparent background, named wK wQ wR wB wN wP bK bQ bR bB bN bP")
    d.label("Own designs:\nBoard = 1 square picture of the whole board (PNG, JPG or BMP).\n"
            "Pieces = 12 PNG files named wK, wQ, wR, wB, wN, wP, bK, bQ, bR, bB, bN, bP.\n"
            "Click the red × on your own design to delete it.", px, 394, 280, 110, 9, color=Pal.text_dim)
    refresh()
    d.exec()
    last_design_dialog = None
    return outcome["v"]


# ---------------------------------------------------------------- colors

def pick_theme(parent, current: Optional[ColorTheme]) -> Optional[ColorTheme]:
    """All color themes as small previews; the chosen one or None."""
    W, H, G, COLS = 220, 120, 14, 3
    rows = (len(COLOR_THEMES) + COLS - 1) // COLS
    d = Dialog(parent, "Color theme", 48 + COLS * (W + G) - G, 70 + rows * (H + G) + 70)
    d.label("Color theme", 24, 14, 400, 36, 16, True)
    result = {"v": None}
    for i, th in enumerate(COLOR_THEMES):
        def paint(g, r, th=th):
            back = th.background_or_default()
            g.fillRect(r, back)
            cs = th.buttons_or_default()
            bw = (W - 24 - 4 * 6) / 5
            for k in range(5):
                g.fillRect(QRectF(12 + k * (bw + 6), 52, bw, 34), cs[k])
            g.setPen(Pal.text_on(back))
            g.setFont(gfx.font(12, True))
            g.drawText(QRectF(10, 12, W - 20, 30), Qt.AlignLeft | Qt.AlignTop, t(th.name))
            sel = current is not None and current.name == th.name
            g.setBrush(Qt.NoBrush)
            g.setPen(QPen(C(129, 182, 76) if sel else C(128, 128, 128, 90), 5 if sel else 1))
            o = 2 if sel else 0
            g.drawRect(QRectF(o, o, W - (5 if sel else 1), H - (5 if sel else 1)))
        p = PaintBox(d, paint, QRect(24 + (i % COLS) * (W + G), 60 + (i // COLS) * (H + G), W, H))
        p.setCursor(Qt.PointingHandCursor)
        p.setToolTip(t(th.name))
        p.clicked.connect(lambda _p, th=th: (result.__setitem__("v", th), d.accept()))
    d.button("Cancel", Pal.btn, d.width() - 24 - 150, d.height() - 62, 150, 44, False)
    d.exec()
    return result["v"]


def hsl(h: float, s: float, l: float) -> QColor:
    c = (1 - abs(2 * l - 1)) * s
    x = c * (1 - abs(h / 60 % 2 - 1))
    m = l - c / 2
    r = g = b = 0.0
    if h < 60:
        r, g = c, x
    elif h < 120:
        r, g = x, c
    elif h < 180:
        g, b = c, x
    elif h < 240:
        g, b = x, c
    elif h < 300:
        r, b = x, c
    else:
        r, b = c, x
    return C(int((r + m) * 255), int((g + m) * 255), int((b + m) * 255))


def palette_color(r: int, c: int) -> QColor:
    """18 hues x 8 shades, last row 18 grays."""
    COLS, ROWS = 18, 9
    if r == ROWS - 1:
        v = int(c * 255.0 / (COLS - 1))
        return C(v, v, v)
    l = (0.12, 0.2, 0.3, 0.4, 0.52, 0.64, 0.76, 0.88)[r]
    sat = 0.55 if r in (0, 7) else 0.7
    return hsl(c * 360.0 / COLS, sat, l)


def pick_color(parent, title: str, current: Optional[QColor], default: QColor):
    """Large color palette. Returns (accepted, color or None for "Default")."""
    COLS, ROWS, S, G = 18, 9, 28, 4
    d = Dialog(parent, title, 48 + COLS * (S + G) - G, 24 + ROWS * (S + G) + 150)
    state = {"c": current}
    pv = PaintBox(d, lambda g, r: g.fillRect(r, state["c"] or default), QRect(24, 24 + ROWS * (S + G) + 10, 70, 44))
    name = d.label("", 104, pv.y() + 10, 300, 26, 11, translate=False)
    swatches = []

    def show():
        pv.update()
        set_text(name, Pal.to_text(state["c"]) if state["c"] else "Default")
        for s in swatches:
            s.update()

    for r in range(ROWS):
        for c in range(COLS):
            col = palette_color(r, c)

            def paint(g, rr, col=col):
                g.fillRect(rr, col)
                if state["c"] is not None and state["c"].rgb() == col.rgb():
                    g.setPen(QPen(Pal.text_on(col), 3))
                    g.setBrush(Qt.NoBrush)
                    g.drawRect(QRectF(1, 1, S - 3, S - 3))
            p = PaintBox(d, paint, QRect(24 + c * (S + G), 20 + r * (S + G), S, S))
            p.setCursor(Qt.PointingHandCursor)
            p.clicked.connect(lambda _p, col=col: (state.__setitem__("c", col), show()))
            swatches.append(p)
    by = d.height() - 66
    dft = d.button("Default", Pal.btn, 24, by, 150, 46)
    dft.clicked.connect(lambda: (state.__setitem__("c", None), show()))
    d.button("OK", Pal.green, d.width() - 24 - 310, by, 150, 46, True)
    d.button("Cancel", Pal.btn, d.width() - 24 - 150, by, 150, 46, False)
    show()
    if d.exec() != Dialog.Accepted:
        return False, current
    return True, state["c"]


BUTTON_GROUPS = ("Play a Friend, Save, Open", "Play the Computer, Review", "Personal Trainer, Middlegame, Endgame",
                 "Saved Games", "All other buttons")


def _default_button_colors() -> list:
    saved = Pal.button_colors()
    Pal.set_button_colors([None] * 5)
    out = [Pal.green, Pal.menu_blue, Pal.menu_purple, Pal.menu_brown, Pal.btn]
    Pal.set_button_colors(saved)
    return out


def show_button_colors(parent, colors: list) -> None:
    """One color per group of buttons; colors = green, blue, purple, brown, gray (None = default)."""
    defaults = _default_button_colors()
    work = list(colors)
    d = Dialog(parent, "Button colors", 520, 110 + len(BUTTON_GROUPS) * 62 + 70)
    d.label("Button colors", 24, 16, 472, 36, 16, True)
    d.label("Click a button to choose its color.", 24, 54, 472, 24, 10, color=Pal.text_dim)
    btns = []
    for i, n in enumerate(BUTTON_GROUPS):
        b = d.button(n, work[i] or defaults[i], 24, 90 + i * 62, 472, 52)
        b.setFont(gfx.font(12, True))

        def click(_=False, k=i, b=b):
            ok, picked = pick_color(d, BUTTON_GROUPS[k], work[k], defaults[k])
            if ok:
                work[k] = picked
                b.set_colors(picked or defaults[k])
        b.clicked.connect(click)
        btns.append(b)
    by = d.height() - 66
    reset = d.button("Reset all", Pal.btn, 24, by, 150, 46)

    def do_reset():
        for i in range(5):
            work[i] = None
            btns[i].set_colors(defaults[i])
    reset.clicked.connect(do_reset)
    d.button("OK", Pal.green, 186, by, 150, 46, True)
    d.button("Cancel", Pal.btn, 346, by, 150, 46, False)
    if d.exec() == Dialog.Accepted:
        colors[:] = work


def show_settings(parent) -> bool:
    """General settings (gear button). True if something was saved."""
    d = Dialog(parent, "Settings", 520, 560)
    d.label("Settings", 24, 16, 250, 40, 18, True)
    st = {"dark": Pal.dark, "bg": Pal.custom_background}
    btn_colors = Pal.button_colors()
    mode = d.button("", Pal.btn, 296, 18, 200, 38)
    set_tip(mode, "Click to switch between dark and light mode")

    def show_mode():
        set_text(mode, "☾  Dark mode" if st["dark"] else "☀  Light mode")
        mode.set_colors(C(28, 28, 34) if st["dark"] else C(250, 236, 180),
                        C(255, 255, 255) if st["dark"] else C(60, 45, 0))

    def option(title, hint, on, y):
        cb = make_check(d, title, 24, y, 380, 30, 12, True, Pal.text, on)
        d.label(hint, 46, y + 30, 450, 22, 9.5, color=Pal.text_dim)
        return cb

    check = option("Sound when a king is in check", "Plays a short chime after every move that gives check.", theme.sound_check, 70)
    capture = option("Sound when a piece is captured", "Plays a short \"clack\" when a piece is taken.", theme.sound_capture, 130)
    last = option("Highlight the last move", "Marks the square the opponent's piece just moved to.", theme.highlight_last_move, 190)
    tc = d.button("▶ Test", Pal.btn, 410, 70, 86, 30)
    tc.setFont(gfx.font(9.5, True))
    tc.clicked.connect(sounds.preview_check)
    tp = d.button("▶ Test", Pal.btn, 410, 130, 86, 30)
    tp.setFont(gfx.font(9.5, True))
    tp.clicked.connect(sounds.preview_capture)

    d.label("Colors", 24, 252, 300, 30, 13, True)
    bg_button = d.button("Background color", Pal.btn, 24, 288, 472, 44)
    swatch = PaintBox(bg_button, lambda g, r: (g.fillRect(QRectF(0, 0, 22, 22), st["bg"] or (C(8, 8, 8) if st["dark"] else C(250, 250, 248))),
                                               g.setPen(Pal.text_on(bg_button.back)), g.setBrush(Qt.NoBrush),
                                               g.drawRect(QRectF(0, 0, 21, 21))), QRect(10, 11, 23, 23))
    swatch.setAttribute(Qt.WA_TransparentForMouseEvents)
    colors_button = d.button("Button colors…", Pal.btn, 24, 340, 472, 44)
    theme_button = d.button("", Pal.btn, 24, 392, 472, 44)
    set_tip(theme_button, "Choose a ready-made color palette")

    def show_theme():
        cur = ColorTheme.find(st["dark"], st["bg"], btn_colors)
        theme_button.setProperty("tr_key", None)
        theme_button.setText(t("Color theme:") + "  " + t(cur.name if cur else "Custom"))
        swatch.update()

    def click_mode():
        st["dark"] = not st["dark"]
        show_mode()
        show_theme()

    def click_bg():
        ok, picked = pick_color(d, "Background color", st["bg"], C(8, 8, 8) if st["dark"] else C(250, 250, 248))
        if ok:
            st["bg"] = picked
        show_theme()

    def click_colors():
        show_button_colors(d, btn_colors)
        show_theme()

    def click_theme():
        picked = pick_theme(d, ColorTheme.find(st["dark"], st["bg"], btn_colors))
        if picked is None:
            return
        st["dark"], st["bg"] = picked.dark, picked.background
        btn_colors[:] = list(picked.buttons)
        show_mode()
        show_theme()

    mode.clicked.connect(click_mode)
    bg_button.clicked.connect(click_bg)
    colors_button.clicked.connect(click_colors)
    theme_button.clicked.connect(click_theme)
    show_mode()
    show_theme()
    d.label("\"Default\" in the color window brings back the normal dark / light colors.", 24, 442, 472, 22, 9.5, color=Pal.text_dim)
    d.button("Save", Pal.green, 24, 490, 230, 48, True)
    d.button("Cancel", Pal.btn, 266, 490, 230, 48, False)
    if d.exec() != Dialog.Accepted:
        return False
    theme.sound_check, theme.sound_capture = check.isChecked(), capture.isChecked()
    theme.highlight_last_move = last.isChecked()
    Pal.dark, Pal.custom_background = st["dark"], st["bg"]
    Pal.set_button_colors(btn_colors)
    theme.save()
    return True


# ---------------------------------------------------------------- info, stats, Elo

def show_brilliant_info(parent) -> None:
    d = Dialog(parent, "Brilliant moves", 520, 440)
    b = RoundBadge(gfx.paint_brilliant, d, 44)
    b.move(24, 18)
    b.setCursor(Qt.ArrowCursor)
    d.label("Brilliant moves", 78, 22, 400, 40, 18, True, color=BRILLIANT)
    d.label("When you play a move that Stockfish rates as brilliant, it gets this badge "
            "on the board and \"Brilliant move!!\" appears at the top.\n\n"
            "A move is brilliant when:\n"
            "•  you sacrifice material (at least about a knight or bishop),\n"
            "•  Stockfish confirms it is the best move and you are not worse afterwards,\n"
            "•  and you weren't already winning easily anyway – unless the sacrifice "
            "forces mate faster than any other move.\n\n"
            "It works in every mode: Play a Friend, Play the Computer and Personal Trainer. "
            "Only moves played by people are rated, and the badge stays in saved games.",
            24, 74, 472, 290, 11, color=Pal.text_soft)
    if not stockfish.available():
        d.label("Stockfish was not found, so moves can't be rated right now.", 24, 340, 472, 26, 10, italic=True,
                color=Pal.accent_orange)
    d.button("Got it", BRILLIANT, 145, 378, 230, 46, True)
    d.exec()


def show_stats(parent, s: stats.PlayerStats, rating: int) -> None:
    """Your statistics. Games against a friend are not counted."""
    d = Dialog(parent, "Stats", 460, 590)
    d.label("Your stats", 24, 16, 400, 40, 18, True)
    names = ("Your rating", "Brilliant", "Wins vs Computer", "Losses vs Computer", "Wins vs Personal Trainer",
             "Losses vs Personal Trainer", "Middlegame finished as win", "Endgame finished as win", "Favorite color")
    values = (f"{rating} Elo", s.brilliant, s.total_cpu_wins, s.total_cpu_losses, s.trainer_wins,
              s.trainer_losses, s.middle_wins, s.end_wins, s.favorite_color)
    colors = (Pal.accent_yellow, BRILLIANT, Pal.accent_green, Pal.accent_red, Pal.accent_green, Pal.accent_red,
              Pal.text, Pal.text, Pal.accent_blue)
    for i, n in enumerate(names):
        y = 68 + i * 42
        lbl = d.label("", 24, y, 290, 34, 12, color=Pal.text_soft, translate=False)
        lbl.setText(t(n) + ":")
        d.label(str(values[i]), 300, y, 136, 34, 13, True, color=colors[i], align=Qt.AlignRight | Qt.AlignTop)
    g = d.label("", 24, 68 + len(names) * 42 - 8, 412, 22, 9.5, color=Pal.text_faint,
                align=Qt.AlignRight | Qt.AlignTop, translate=False)
    g.setText(t(f"{s.white_games} games as White  ·  {s.black_games} games as Black"))
    d.label("Your rating is the Elo of your Personal Trainer – it adapts to how you play. "
            "Games against a friend are not counted.", 24, 470, 412, 44, 9.5, italic=True, color=Pal.text_faint)
    d.button("Close", Pal.btn, 115, 524, 230, 46, True)
    d.exec()


def show_elo_change(parent, before: int, after: int, reason: str) -> None:
    """Pop-up after a game that changed your rating: "Elo increase +40" in big yellow letters."""
    dlt = after - before
    d = Dialog(parent, "Your Elo", 420, 290)
    center = Qt.AlignHCenter | Qt.AlignVCenter
    d.label("Elo increase" if dlt > 0 else "Elo decrease" if dlt < 0 else "Elo unchanged", 20, 18, 380, 36, 16, True,
            align=center)
    d.label(f"+{dlt}" if dlt > 0 else f"−{-dlt}" if dlt < 0 else "±0", 20, 56, 380, 76, 40, True,
            color=Pal.accent_yellow if dlt > 0 else Pal.accent_red if dlt < 0 else Pal.text_soft, align=center,
            translate=False)
    d.label(f"{before} → {after} Elo", 20, 136, 380, 30, 14, True, align=center, translate=False)
    d.label(reason, 20, 170, 380, 44, 10, color=Pal.text_soft, align=Qt.AlignHCenter | Qt.AlignTop)
    d.button("OK", Pal.green if dlt >= 0 else Pal.btn, 110, 224, 200, 46, True)
    d.exec()


def show_mode_settings(parent, mode_key: str, mode_title: str) -> bool:
    """Small gear in the game screen: settings that apply only to the current mode."""
    d = Dialog(parent, "", 460, 250)
    d.setProperty("tr_title", None)
    d.setWindowTitle(t(mode_title) + " – " + t("settings"))
    d.label(mode_title, 24, 16, 412, 36, 16, True)
    bar = make_check(d, "Show the evaluation bar", 24, 66, 412, 30, 12, True, Pal.text, theme.eval_bar(mode_key))
    d.label("A bar next to the board shows who is better according to Stockfish, "
            "e.g. +1.5 (White is better) or M3 (mate in 3). Only for this mode.", 46, 98, 390, 60, 9.5,
            color=Pal.text_dim)
    if not stockfish.available():
        d.label("Stockfish was not found – the built-in engine estimates instead.", 24, 158, 412, 22, 9.5,
                italic=True, color=Pal.accent_orange)
    d.button("OK", Pal.green, 24, 188, 200, 44, True)
    d.button("Cancel", Pal.btn, 236, 188, 200, 44, False)
    if d.exec() != Dialog.Accepted:
        return False
    theme.set_eval_bar(mode_key, bar.isChecked())
    theme.save()
    return True


# ---------------------------------------------------------------- openings and computer setup

def ask_opening(parent, last: Optional[openings.Opening]) -> Optional[openings.Opening]:
    d = Dialog(parent, "Openings", 760, 600)
    d.label("Which opening should the computer play?", 24, 14, 712, 36, 16, True)
    sub = d.label("", 24, 50, 712, 40, 10, color=Pal.text_soft, translate=False)
    sub.setText(t("The computer always plays the standard lines of the opening and sticks to its ideas for the "
                  "first 12 moves. After that it plays like your Personal Trainer (" +
                  str(trainer.TrainerProfile.load().elo) + " Elo)."))
    groups = (openings.BLACK, openings.WHITE)
    heads = ("Computer plays Black – you play White", "Computer plays White – you play Black")
    info = d.label("", 24, 420, 712, 96, 10, color=Pal.text_soft, translate=False)
    ok = d.button("Start game", Pal.menu_teal, 24, 526, 350, 50, True)
    ok.setEnabled(False)
    d.button("Cancel", Pal.btn, 386, 526, 350, 50, False)
    chosen = {"o": None}
    boxes = []
    for g in range(2):
        d.label(heads[g], 24 + g * 364, 96, 348, 24, 10.5, True)
        lb = QListWidget(d)
        lb.setGeometry(24 + g * 364, 122, 348, 290)
        lb.setFont(gfx.font(11))
        lb.setStyleSheet(f"QListWidget{{background:{css(Pal.btn)};color:{css(Pal.text)};border:none;}}"
                         f"QListWidget::item:selected{{background:{css(Pal.view)};color:{css(Pal.text_on(Pal.view))};}}")
        for o in groups[g]:
            lb.addItem(o.name)
        boxes.append(lb)

    def selected(gi):
        row = boxes[gi].currentRow()
        if row < 0 or not boxes[gi].selectedItems():
            return
        boxes[1 - gi].clearSelection()
        o = groups[gi][row]
        chosen["o"] = o
        side = t("you play Black") if o.computer_white else lang.f("you play White, start with {0}", o.your_first_move)
        info.setText(o.name + " – " + side + "\n" + t("Lines:") + " " +
                     ", ".join(openings.variation_name(l) for l in o.lines))
        ok.setEnabled(True)

    for g in range(2):
        boxes[g].itemSelectionChanged.connect(lambda gi=g: selected(gi))
        boxes[g].itemDoubleClicked.connect(lambda _i: d.accept() if chosen["o"] else None)
    if last is not None:
        for g in range(2):
            if last in groups[g]:
                boxes[g].setCurrentRow(groups[g].index(last))
    if d.exec() != Dialog.Accepted:
        return None
    return chosen["o"]


def elo_description(elo: int) -> str:
    if elo >= 3200:
        return "Stockfish – maximum strength"
    if elo >= 2800:
        return "World class"
    if elo >= 2400:
        return "International Master / Grandmaster"
    if elo >= 2000:
        return "Expert / master level"
    if elo >= 1600:
        return "Strong club player"
    if elo >= 1200:
        return "Intermediate"
    if elo >= 800:
        return "Casual player"
    return "Beginner"


def computer_win_bonus(computer_elo: int, rating: int) -> int:
    """Beating a computer at least 400 Elo above your trainer: +40 for every full 400 Elo."""
    steps = (computer_elo - rating) // 400 if computer_elo >= rating else -1
    return 40 * steps if steps >= 1 else 0


def ask_computer_setup(parent, elo: int, color: int) -> Optional[Tuple[int, int]]:
    """color: 0 White, 1 Black, 2 random. Returns (elo, color) or None."""
    d = Dialog(parent, "Play the computer", 480, 412)
    d.label("Your color", 20, 14, 440, 28, 12, True)
    rbs = []
    for i, n in enumerate(("White", "Black", "Random")):
        rb = ToggleButton(n, d, 11)
        rb.setGeometry(20 + i * 148, 48, 140, 42)
        rb.setChecked(i == color)
        rbs.append(rb)
    d.label("Computer strength", 20, 112, 440, 28, 12, True)
    tr = QSlider(Qt.Horizontal, d)
    tr.setRange(0, 14)
    tr.setPageStep(1)
    tr.setTickPosition(QSlider.TicksBelow)
    tr.setTickInterval(1)
    tr.setGeometry(14, 146, 452, 40)
    tr.setValue(max(0, min(14, (elo - 400) // 200)))
    d.label("400", 20, 190, 60, 20, 9, color=Pal.text_faint, translate=False)
    d.label("3200", 410, 190, 56, 20, 9, color=Pal.text_faint, align=Qt.AlignRight | Qt.AlignTop, translate=False)
    center = Qt.AlignHCenter | Qt.AlignVCenter
    elo_l = d.label("", 20, 214, 440, 40, 20, True, color=Pal.accent_yellow, align=center, translate=False)
    desc_l = d.label("", 20, 256, 440, 48, 10.5, color=Pal.text_soft, align=Qt.AlignHCenter | Qt.AlignTop, translate=False)
    rec_l = d.label("", 20, 306, 440, 26, 11, True, align=Qt.AlignHCenter | Qt.AlignTop, translate=False)
    st = stats.current()
    rating = trainer.TrainerProfile.load().elo

    def update():
        e = 400 + tr.value() * 200
        elo_l.setText(f"{e} Elo")
        if e <= 1200:
            eng = "built-in engine"
        elif stockfish.available():
            eng = "Stockfish at full strength" if e >= 3200 else f"Stockfish limited to {e} Elo"
        else:
            eng = "Stockfish not found – built-in engine (full strength)"
        text = t(elo_description(e)) + "\n" + t(eng)
        w, l = st.wins_at(e), st.losses_at(e)
        rec_l.setText(lang.f("Your record at {0} Elo:", e) + "  " + t(f"{w} " + ("win" if w == 1 else "wins")) +
                      "  ·  " + t(f"{l} " + ("loss" if l == 1 else "losses")))
        set_color(rec_l, Pal.accent_green if w > l else Pal.accent_orange if l > w else Pal.text_soft)
        bonus = computer_win_bonus(e, rating)
        if bonus > 0:
            text += "  ·  " + lang.f("Win: +{0} Elo for you", bonus)
        desc_l.setText(text)

    tr.valueChanged.connect(update)
    update()
    d.button("Start game", Pal.green, 20, 346, 216, 46, True)
    d.button("Cancel", Pal.btn, 244, 346, 216, 46, False)
    d.slider = tr
    if d.exec() != Dialog.Accepted:
        return None
    return 400 + tr.value() * 200, checked_index(rbs, color)


# ---------------------------------------------------------------- language

def _flag_icon(code: str) -> QIcon:
    pm = QPixmap(33, 22)
    pm.fill(Qt.transparent)
    g = QPainter(pm)
    gfx.draw_flag(g, code, QRectF(0, 0, 33, 22))
    g.setPen(C(128, 128, 128, 90))
    g.drawRect(QRectF(0, 0, 32, 21))
    g.end()
    return QIcon(pm)


def choose_language(parent, first_start: bool) -> bool:
    """Dropdown with flag + name of each language in its own language. The window switches language
    right away as a preview. Returns True if the language was changed."""
    before = lang.code
    d = Dialog(parent, "Language", 440, 230)
    d.label("Language", 24, 16, 392, 44, 20, True)
    d.label("Choose the language of the game.", 24, 62, 392, 26, 11, color=Pal.text_dim)
    box = QComboBox(d)
    box.setGeometry(24, 98, 392, 44)
    box.setFont(gfx.font(13))
    box.setIconSize(QSize(33, 22))
    box.setStyleSheet(f"QComboBox{{background:{css(Pal.panel)};color:{css(Pal.text)};border:1px solid {css(Pal.frame)};padding-left:8px;}}"
                      f"QComboBox QAbstractItemView{{background:{css(Pal.panel)};color:{css(Pal.text)};"
                      f"selection-background-color:{css(Pal.view)};selection-color:{css(Pal.text_on(Pal.view))};}}")
    for c, n in zip(lang.CODES, lang.NAMES):
        box.addItem(_flag_icon(c), n)
    box.setCurrentIndex(max(0, lang.CODES.index(lang.code) if lang.code in lang.CODES else 0))

    def preview(i):
        lang.use(lang.CODES[i])
        retranslate_all()
    box.currentIndexChanged.connect(preview)
    d.button("OK", Pal.green, 276 if first_start else 128, 164, 140, 44, True)
    if not first_start:
        d.button("Cancel", Pal.btn, 276, 164, 140, 44, False)
    d.combo = box
    done = d.exec() == Dialog.Accepted or first_start
    if done:
        lang.set_language(lang.CODES[max(0, box.currentIndex())])
    else:
        lang.use(before)
        retranslate_all()
    return done and lang.code != before
