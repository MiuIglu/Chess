"""Your own boards and piece sets from image files, stored in <data>/custom (never in the repo).
  Board:  one picture of the whole 8x8 board (PNG, JPG or BMP), a8 = light square top-left
          -> custom/boards/<n>.png   (not square: the square in the middle is used)
  Pieces: 12 PNG pictures with transparent background, named wK wQ wR wB wN wP bK bQ bR bB bN bP
          (also accepted: white_king.png, black-pawn.png …)  -> custom/pieces/<n>/wK.png …
Every upload becomes its own design ("Custom 1", "Custom 2", …) and can be deleted again.
Port of src/CustomArt.cs."""
from __future__ import annotations

import glob
import os
import shutil
from typing import Dict, List, Optional, Tuple

from PySide6.QtCore import QRectF
from PySide6.QtGui import QColor, QImage, QPainter

from . import storage, theme
from .theme import IMAGE, CUSTOM, BoardTheme, PieceSet, Pal, C

BOARD_FORMATS = "Images (*.png *.jpg *.jpeg *.bmp)"
PIECE_FORMATS = "PNG images (*.png)"
PREFIX = "Custom "
CODES = ("", "P", "N", "B", "R", "Q", "K")
NAMES = ("", "pawn", "knight", "bishop", "rook", "queen", "king")

boards: List[BoardTheme] = []
piece_sets: List[PieceSet] = []


def _dir(*sub) -> str:
    d = os.path.join(storage.data_dir(), "custom", *sub)
    os.makedirs(d, exist_ok=True)
    return d


def is_custom_board(b: BoardTheme) -> bool:
    return b.texture == IMAGE


def is_custom_set(s: PieceSet) -> bool:
    return s.look == CUSTOM


def _number(name: str) -> int:
    rest = name[len(PREFIX):] if name.startswith(PREFIX) else ""
    return int(rest) if rest.isdigit() else 0


def _file_number(path: str) -> int:
    n = os.path.splitext(os.path.basename(path))[0]
    return int(n) if n.isdigit() else 0


def _publish() -> None:
    theme.boards[:] = theme.BASE_BOARDS + boards
    theme.pieces[:] = theme.BASE_PIECES + piece_sets


def load() -> None:
    boards.clear()
    piece_sets.clear()
    try:  # files from the first version (one board / one set) become design no. 1
        old = os.path.join(_dir(), "board.png")
        if os.path.isfile(old) and not os.path.isfile(os.path.join(_dir("boards"), "1.png")):
            os.replace(old, os.path.join(_dir("boards"), "1.png"))
        old_pieces = glob.glob(os.path.join(_dir("pieces"), "*.png"))
        if old_pieces:
            d1 = _dir("pieces", "1")
            for f in old_pieces:
                os.replace(f, os.path.join(d1, os.path.basename(f)))
    except OSError:
        pass
    for f in sorted(glob.glob(os.path.join(_dir("boards"), "*.png")), key=_file_number):
        n = _file_number(f)
        img = QImage(f)
        if n > 0 and not img.isNull():
            boards.append(_make_board(n, img))
    for d in sorted((p for p in glob.glob(os.path.join(_dir("pieces"), "*")) if os.path.isdir(p)), key=_file_number):
        n = _file_number(d)
        if n <= 0:
            continue
        imgs = {}
        for t in range(1, 7):
            for white in (True, False):
                img = QImage(os.path.join(d, ("w" if white else "b") + CODES[t] + ".png"))
                if not img.isNull():
                    imgs[t if white else -t] = img
        if len(imgs) == 12:
            piece_sets.append(_make_pieces(n, imgs))
    _publish()


def _average(img: QImage, x0: int, y0: int, w: int, h: int) -> QColor:
    step = max(1, w // 12)
    rr = gg = bb = n = 0
    for y in range(y0, y0 + h, step):
        for x in range(x0, x0 + w, step):
            c = img.pixelColor(x, y)
            rr, gg, bb, n = rr + c.red(), gg + c.green(), bb + c.blue(), n + 1
    return C(128, 128, 128) if n == 0 else C(rr // n, gg // n, bb // n)


def _make_board(n: int, img: QImage) -> BoardTheme:
    # average colors of a8 / b8, used for the coordinates
    cw, ch = img.width() // 8, img.height() // 8
    b = BoardTheme(PREFIX + str(n), _average(img, 0, 0, cw, ch), _average(img, cw, 0, cw, ch), IMAGE)
    b.image = img
    return b


def _make_pieces(n: int, imgs: Dict[int, QImage]) -> PieceSet:
    w, k = C(255, 255, 255), C(0, 0, 0)
    s = PieceSet(PREFIX + str(n), CUSTOM, w, w, k, k, k, w)
    s.images = imgs
    return s


def _next(items) -> int:
    return max([_number(i.name) for i in items] + [0]) + 1


def center_square(img: QImage) -> QImage:
    """Not square: use the square in the middle of the picture."""
    ratio = img.width() / img.height()
    if 0.9 <= ratio <= 1.1:
        return img
    s = min(img.width(), img.height())
    return img.copy((img.width() - s) // 2, (img.height() - s) // 2, s, s)


def import_board(path: str) -> Tuple[Optional[str], Optional[BoardTheme]]:
    """Adds a board. Returns (error message or None, the new design)."""
    img = QImage(path)
    if img.isNull():
        return "This file could not be read as an image.\nPlease use a PNG, JPG or BMP file.", None
    if img.width() < 64 or img.height() < 64:
        return (f"The picture is too small ({img.width()} × {img.height()}). It should be at least "
                f"64 × 64 pixels, better 512 × 512 or more."), None
    img = center_square(img)
    n = _next(boards)
    if not img.save(os.path.join(_dir("boards"), f"{n}.png"), "PNG"):
        return "Could not save the board: write error", None
    added = _make_board(n, img)
    boards.append(added)
    _publish()
    return None, added


def piece_from_name(path: str) -> int:
    """Which piece a file name stands for (0 = none): "wK", "bp", "white_king", "Black-Pawn" …"""
    n = os.path.splitext(os.path.basename(path))[0].lower().strip()
    if len(n) == 2 and n[0] in "wb":
        t = "?pnbrqk".find(n[1])
        if t > 0:
            return t if n[0] == "w" else -t
    white, black = "white" in n, "black" in n
    if white == black:
        return 0
    for t in range(1, 7):
        if NAMES[t] in n:
            return t if white else -t
    return 0


def import_pieces(paths: List[str]) -> Tuple[Optional[str], Optional[PieceSet]]:
    imgs = {}
    for p in paths:
        v = piece_from_name(p)
        if v == 0:
            continue
        img = QImage(p)
        if img.isNull():
            return f"\"{os.path.basename(p)}\" could not be read as a PNG image.", None
        imgs[v] = img
    missing = [("w" if white else "b") + CODES[t] + ".png"
               for t in range(6, 0, -1) for white in (True, False) if (t if white else -t) not in imgs]
    if missing:
        return ("Please select all 12 piece pictures at once (hold Ctrl).\n\nMissing: " + ", ".join(missing) +
                "\n\nThe files must be named wK, wQ, wR, wB, wN, wP, bK, bQ, bR, bB, bN, bP (.png) – "
                "or like white_king.png, black_pawn.png."), None
    n = _next(piece_sets)
    d = _dir("pieces", str(n))
    for v, img in imgs.items():
        if not img.save(os.path.join(d, ("w" if v > 0 else "b") + CODES[abs(v)] + ".png"), "PNG"):
            return "Could not save the pieces: write error", None
    added = _make_pieces(n, imgs)
    piece_sets.append(added)
    _publish()
    return None, added


def delete_board(b: BoardTheme) -> None:
    current = theme.board().name
    try:
        os.remove(os.path.join(_dir("boards"), f"{_number(b.name)}.png"))
    except OSError:
        pass
    if b in boards:
        boards.remove(b)
    _publish()
    theme.board_index = max(0, next((i for i, x in enumerate(theme.boards) if x.name == current), 0))


def delete_pieces(s: PieceSet) -> None:
    current = theme.piece_set().name
    shutil.rmtree(os.path.join(_dir("pieces"), str(_number(s.name))), ignore_errors=True)
    if s in piece_sets:
        piece_sets.remove(s)
    _publish()
    theme.piece_index = max(0, next((i for i, x in enumerate(theme.pieces) if x.name == current), 0))


def draw_piece(g: QPainter, v: int, rect: QRectF, s: PieceSet) -> None:
    img = s.images.get(v) if s.images else None
    if img is None:
        return
    scale = min(rect.width() / img.width(), rect.height() / img.height())
    w, h = img.width() * scale, img.height() * scale
    g.save()
    g.setRenderHint(QPainter.SmoothPixmapTransform)
    g.drawImage(QRectF(rect.x() + (rect.width() - w) / 2, rect.y() + (rect.height() - h) / 2, w, h), img)
    g.restore()


def fill_board_square(g: QPainter, rc: QRectF, light: bool, screen_row: int, screen_col: int) -> None:
    """Main board: with a custom board picture each square shows its own part of the picture."""
    b = theme.board()
    if b.texture != IMAGE or b.image is None:
        theme.fill_square(g, rc, light)
        return
    cw, ch = b.image.width() / 8, b.image.height() / 8
    g.save()
    g.setRenderHint(QPainter.SmoothPixmapTransform)
    g.drawImage(QRectF(rc), b.image, QRectF(screen_col * cw, screen_row * ch, cw, ch))
    g.restore()
    if is_picture(b):
        square_overlay(g, rc, light)


def is_picture(b: BoardTheme) -> bool:
    """An uploaded picture that is not a chessboard itself (a8 and b8 look alike): the squares are
    laid over it half see-through, so the pattern stays visible."""
    return b.texture == IMAGE and abs(Pal.luminance(b.light) - Pal.luminance(b.dark)) < 0.12


def square_overlay(g: QPainter, rc: QRectF, light: bool) -> None:
    g.fillRect(QRectF(rc), C(255, 255, 255, 70) if light else C(30, 30, 40, 110))
