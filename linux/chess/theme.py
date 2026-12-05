"""Window colors (Pal), color themes, board themes and piece sets, saved settings.
Port of src/Theme.cs and the Pal / ColorTheme classes of src/Program.cs.
Everything is drawn by the program itself: colors, gradients and generated wood / marble textures."""
from __future__ import annotations

import math
import random
from typing import Dict, List, Optional

from PySide6.QtCore import QRectF
from PySide6.QtGui import QColor, QImage, QPainter

from . import storage

try:  # numpy makes the textures and the 3D pieces fast; without it simpler fallbacks are used
    import numpy as np
except ImportError:  # pragma: no cover
    np = None


def C(r: int, g: int, b: int, a: int = 255) -> QColor:
    return QColor(r, g, b, a)


def with_alpha(c: QColor, a: int) -> QColor:
    return QColor(c.red(), c.green(), c.blue(), a)


# ---------------------------------------------------------------- palette

class _Pal:
    """Window colors for dark and light mode (the board itself comes from the board theme)."""

    def __init__(self):
        self.dark = True
        # own colors chosen in Settings -> Colors (None = dark / light default)
        self.custom_background: Optional[QColor] = None
        self.custom_green: Optional[QColor] = None
        self.custom_blue: Optional[QColor] = None
        self.custom_purple: Optional[QColor] = None
        self.custom_brown: Optional[QColor] = None
        self.custom_gray: Optional[QColor] = None

    # M: depends on dark/light mode; T: depends on how bright the background really is
    def _m(self, r, g, b, lr, lg, lb) -> QColor:
        return C(r, g, b) if self.dark else C(lr, lg, lb)

    def _t(self, r, g, b, lr, lg, lb) -> QColor:
        return C(r, g, b) if self.dark_background else C(lr, lg, lb)

    @staticmethod
    def luminance(c: QColor) -> float:
        return (0.299 * c.red() + 0.587 * c.green() + 0.114 * c.blue()) / 255.0

    @property
    def dark_background(self) -> bool:
        return self.luminance(self.background) < 0.5

    @staticmethod
    def text_on(c: QColor) -> QColor:
        """Readable text color on top of a given color."""
        return C(25, 25, 25) if _Pal.luminance(c) > 0.58 else C(255, 255, 255)

    @staticmethod
    def blend(a: QColor, b: QColor, t: float) -> QColor:
        return C(int(a.red() + (b.red() - a.red()) * t), int(a.green() + (b.green() - a.green()) * t),
                 int(a.blue() + (b.blue() - a.blue()) * t))

    @staticmethod
    def _shift(c: QColor, amount: int) -> QColor:
        f = lambda v: max(0, min(255, v + amount))
        return C(f(c.red()), f(c.green()), f(c.blue()))

    @property
    def background(self) -> QColor:
        return QColor(self.custom_background) if self.custom_background else self._m(8, 8, 8, 250, 250, 248)

    @property
    def panel(self) -> QColor:
        if self.custom_background:
            return self._shift(self.background, 24 if self.dark_background else -16)
        return self._m(30, 30, 30, 236, 236, 233)

    @property
    def frame(self) -> QColor:
        if self.custom_background:
            return self._shift(self.background, 40 if self.dark_background else -90)
        return self._m(45, 45, 45, 140, 140, 136)

    text = property(lambda s: s._t(255, 255, 255, 25, 25, 25))
    text_soft = property(lambda s: s._t(225, 220, 212, 50, 50, 48))
    text_dim = property(lambda s: s._t(175, 170, 162, 95, 95, 92))
    text_faint = property(lambda s: s._t(120, 116, 110, 145, 145, 140))

    @property
    def btn(self) -> QColor:
        return QColor(self.custom_gray) if self.custom_gray else self._m(58, 58, 60, 212, 212, 208)

    @property
    def btn_off(self) -> QColor:
        return self.blend(self.btn, self.background, 0.55) if self.custom_gray else self._m(30, 30, 32, 234, 234, 232)

    @property
    def green(self) -> QColor:
        return QColor(self.custom_green) if self.custom_green else self._m(22, 76, 40, 160, 216, 160)

    @property
    def green_off(self) -> QColor:
        return self.blend(self.green, self.background, 0.6) if self.custom_green else self._m(16, 32, 22, 218, 236, 218)

    @property
    def view(self) -> QColor:
        return QColor(self.custom_blue) if self.custom_blue else self._m(22, 52, 92, 165, 200, 240)

    @property
    def view_off(self) -> QColor:
        return self.blend(self.view, self.background, 0.6) if self.custom_blue else self._m(16, 22, 34, 222, 232, 244)

    danger = property(lambda s: s._m(140, 50, 44, 242, 172, 162))

    @property
    def menu_blue(self) -> QColor:
        return QColor(self.custom_blue) if self.custom_blue else self._m(22, 56, 106, 162, 202, 246)

    @property
    def menu_purple(self) -> QColor:
        return QColor(self.custom_purple) if self.custom_purple else self._m(110, 64, 140, 206, 176, 232)

    @property
    def menu_purple_dim(self) -> QColor:
        if self.custom_purple:
            return self.blend(self.menu_purple, self.background, 0.22)
        return self._m(84, 52, 110, 222, 202, 240)

    menu_teal = property(lambda s: s._m(20, 98, 94, 150, 220, 210))

    @property
    def menu_brown(self) -> QColor:
        return QColor(self.custom_brown) if self.custom_brown else self._m(104, 76, 36, 234, 208, 158)

    @property
    def locked(self) -> QColor:
        if self.custom_background:
            return self._shift(self.background, 28 if self.dark_background else -18)
        return self._m(36, 32, 42, 230, 226, 234)

    locked_text = property(lambda s: s._t(150, 140, 162, 150, 145, 160))
    accent_yellow = property(lambda s: s._t(255, 210, 90, 176, 120, 0))
    accent_red = property(lambda s: s._t(255, 120, 110, 200, 50, 40))
    accent_blue = property(lambda s: s._t(150, 200, 255, 30, 100, 200))
    accent_green = property(lambda s: s._t(140, 220, 120, 40, 140, 50))
    accent_purple = property(lambda s: s._t(220, 180, 255, 130, 60, 170))
    accent_orange = property(lambda s: s._t(255, 170, 110, 210, 110, 30))

    # for saving in settings.txt
    @staticmethod
    def to_text(c: Optional[QColor]) -> str:
        return "#%02X%02X%02X" % (c.red(), c.green(), c.blue()) if c else "default"

    @staticmethod
    def from_text(s: str) -> Optional[QColor]:
        s = (s or "").strip()
        if len(s) != 7 or s[0] != "#":
            return None
        try:
            return C(int(s[1:3], 16), int(s[3:5], 16), int(s[5:7], 16))
        except ValueError:
            return None

    def button_colors(self) -> list:
        return [self.custom_green, self.custom_blue, self.custom_purple, self.custom_brown, self.custom_gray]

    def set_button_colors(self, cs: list) -> None:
        (self.custom_green, self.custom_blue, self.custom_purple,
         self.custom_brown, self.custom_gray) = cs


Pal = _Pal()
BRILLIANT = C(27, 173, 166)


class ColorTheme:
    """Ready-made color palettes (Settings -> Theme). Buttons: green, blue, purple, brown, gray."""

    def __init__(self, name: str, dark: bool, bg: Optional[str], *buttons: str):
        self.name, self.dark = name, dark
        self.background = Pal.from_text(bg) if bg else None
        self.buttons = [Pal.from_text(b) for b in buttons] if len(buttons) == 5 else [None] * 5

    def background_or_default(self) -> QColor:
        return self.background or (C(8, 8, 8) if self.dark else C(250, 250, 248))

    def buttons_or_default(self) -> list:
        d = ([C(22, 76, 40), C(22, 56, 106), C(110, 64, 140), C(104, 76, 36), C(58, 58, 60)] if self.dark else
             [C(160, 216, 160), C(162, 202, 246), C(206, 176, 232), C(234, 208, 158), C(212, 212, 208)])
        return [self.buttons[i] or d[i] for i in range(5)]

    @staticmethod
    def _same(a: Optional[QColor], b: Optional[QColor]) -> bool:
        if (a is None) != (b is None):
            return False
        return a is None or a.rgb() == b.rgb()

    @staticmethod
    def find(dark: bool, bg: Optional[QColor], buttons: list) -> Optional["ColorTheme"]:
        for t in COLOR_THEMES:
            if t.dark != dark or not ColorTheme._same(t.background, bg):
                continue
            if all(ColorTheme._same(t.buttons[i], buttons[i]) for i in range(5)):
                return t
        return None


COLOR_THEMES = [
    ColorTheme("Classic Dark", True, None),
    ColorTheme("Classic Light", False, None),
    ColorTheme("Blue", True, "#0F0F56", "#CFCFF1", "#FFFFFF", "#F1F1CF", "#878787", "#96B3EC"),
    ColorTheme("Forest", True, "#0E1F14", "#2E8B57", "#3A7D6E", "#6B8E23", "#8B6B3D", "#2F4A38"),
    ColorTheme("Graphite", True, "#1C1C1E", "#5A5A60", "#6E6E76", "#86868E", "#46464C", "#323236"),
    ColorTheme("Sunshine", False, "#FFF8DC", "#F4C430", "#FFD966", "#F0A500", "#E6B85C", "#EDE3C0"),
    ColorTheme("Ocean", True, "#06263A", "#1FA39A", "#2E86C1", "#5DADE2", "#148F77", "#1B4F72"),
    ColorTheme("Rose", False, "#FFF0F3", "#F4A6B8", "#F7C5D0", "#E58AA8", "#D9A5B3", "#EED9DE"),
    ColorTheme("Sunset", True, "#2B1331", "#F28C38", "#E4572E", "#A23B72", "#F2C14E", "#4A2545"),
    ColorTheme("Mint", False, "#EFFAF4", "#8FD9B6", "#A8DADC", "#B5C7F0", "#DCC9A3", "#D6E7DE"),
]


# ---------------------------------------------------------------- boards and piece sets

NONE, WOOD, MARBLE, IMAGE = "none", "wood", "marble", "image"


class BoardTheme:
    def __init__(self, name: str, light: QColor, dark: QColor, texture: str = NONE):
        self.name, self.light, self.dark, self.texture = name, light, dark, texture
        self.image: Optional[QImage] = None   # custom board picture (whole 8x8 board)


# Piece looks
CLASSIC, FLAT, SHADED3D, METAL, GLASS, NEON, BOLD, GLOSSY, REAL3D, INVISIBLE, CUSTOM = (
    "classic", "flat", "shaded3d", "metal", "glass", "neon", "bold", "glossy", "real3d", "invisible", "custom")


class PieceSet:
    def __init__(self, name, look, w1, w2, wl, b1, b2, bl):
        self.name, self.look = name, look
        self.white1, self.white2, self.white_line = w1, w2, wl
        self.black1, self.black2, self.black_line = b1, b2, bl
        self.images: Optional[Dict[int, QImage]] = None   # custom piece pictures


WHITE, BLACK = C(255, 255, 255), C(0, 0, 0)

BASE_BOARDS = [
    BoardTheme("Brown", C(240, 217, 181), C(181, 136, 99)),
    BoardTheme("Green", C(238, 238, 210), C(118, 150, 86)),
    BoardTheme("Blue", C(222, 227, 230), C(140, 162, 173)),
    BoardTheme("Ice", C(236, 244, 250), C(122, 166, 200)),
    BoardTheme("Gray", C(222, 222, 222), C(140, 140, 140)),
    BoardTheme("Purple", C(239, 234, 248), C(137, 118, 184)),
    BoardTheme("Pink", C(252, 232, 236), C(226, 140, 160)),
    BoardTheme("Coral", C(246, 230, 214), C(201, 106, 82)),
    BoardTheme("Wood", C(226, 190, 140), C(150, 98, 56), WOOD),
    BoardTheme("Marble", C(232, 232, 228), C(112, 118, 124), MARBLE),
    BoardTheme("Night", C(108, 114, 126), C(58, 62, 72)),
    BoardTheme("Sand", C(250, 240, 210), C(214, 178, 110)),
]

BASE_PIECES = [
    PieceSet("Classic", CLASSIC, WHITE, WHITE, C(25, 25, 25), C(25, 25, 25), C(25, 25, 25), C(200, 200, 200)),
    PieceSet("3D", SHADED3D, C(255, 250, 238), C(196, 182, 156), C(70, 58, 44), C(92, 88, 86), C(18, 16, 16), C(170, 165, 160)),
    PieceSet("3D Gold & Silver", METAL, C(255, 226, 120), C(168, 116, 24), C(96, 62, 10), C(226, 230, 236), C(92, 98, 110), C(40, 44, 52)),
    PieceSet("Blue & Red", SHADED3D, C(120, 180, 255), C(30, 90, 200), C(10, 30, 80), C(255, 120, 110), C(176, 28, 28), C(70, 8, 8)),
    PieceSet("Wood", SHADED3D, C(246, 216, 166), C(196, 148, 92), C(92, 58, 24), C(150, 96, 54), C(74, 42, 18), C(232, 196, 150)),
    PieceSet("Glass", GLASS, C(220, 240, 255), C(150, 200, 240), C(40, 80, 120), C(80, 90, 110), C(20, 26, 40), C(170, 200, 230)),
    PieceSet("Neon", NEON, C(60, 240, 255), C(0, 160, 200), C(200, 255, 255), C(255, 70, 220), C(170, 0, 140), C(255, 200, 250)),
    PieceSet("Stone", SHADED3D, C(236, 236, 230), C(160, 160, 152), C(60, 60, 58), C(120, 124, 128), C(48, 50, 54), C(200, 204, 208)),
    PieceSet("Green & Cream", FLAT, C(250, 246, 226), C(250, 246, 226), C(40, 60, 30), C(52, 110, 64), C(52, 110, 64), C(220, 240, 200)),
    PieceSet("Bold", BOLD, WHITE, WHITE, C(0, 0, 0), C(0, 0, 0), C(0, 0, 0), C(255, 255, 255)),
    PieceSet("3D Glossy", GLOSSY, C(255, 222, 130), C(190, 122, 34), C(110, 66, 10), C(212, 124, 66), C(86, 36, 12), C(50, 20, 6)),
    PieceSet("3D Real", REAL3D, C(236, 178, 66), C(236, 178, 66), C(0, 0, 0), C(140, 78, 34), C(140, 78, 34), C(0, 0, 0)),
    PieceSet("Invisible", INVISIBLE, WHITE, WHITE, WHITE, BLACK, BLACK, BLACK),
]

# Built-in designs followed by your uploaded ones (see custom_art)
boards: List[BoardTheme] = list(BASE_BOARDS)
pieces: List[PieceSet] = list(BASE_PIECES)
board_index = 0
piece_index = 0

# General settings (gear button)
sound_check = True
sound_capture = True
highlight_last_move = True
show_invisible_info = True
EVAL_MODES = ("Friend", "Computer", "Openings", "Trainer", "Middlegame", "Endgame")
_eval_bar_on: set = set()

FILE = "settings.txt"


def eval_bar(mode: Optional[str]) -> bool:
    return mode is not None and mode in _eval_bar_on


def set_eval_bar(mode: str, on: bool) -> None:
    if on:
        _eval_bar_on.add(mode)
    else:
        _eval_bar_on.discard(mode)


def board() -> BoardTheme:
    b = boards[board_index] if 0 <= board_index < len(boards) else boards[0]
    return boards[0] if b.texture == IMAGE and b.image is None else b


def piece_set() -> PieceSet:
    s = pieces[piece_index] if 0 <= piece_index < len(pieces) else pieces[0]
    return pieces[0] if s.look == CUSTOM and s.images is None else s


def _find(items, name: str, default: int) -> int:
    if name == "Custom":
        name = "Custom 1"  # the first version had a single upload
    for i, it in enumerate(items):
        if it.name == name:
            return i
    return default


def load() -> None:
    """Reads settings.txt (same format as the Windows version)."""
    global board_index, piece_index, sound_check, sound_capture, highlight_last_move, show_invisible_info
    from . import custom_art
    custom_art.load()
    for k, v in storage.read_settings(FILE).items():
        if k == "Board":
            board_index = _find(boards, v, board_index)
        elif k == "Pieces":
            piece_index = _find(pieces, v, piece_index)
        elif k == "SoundCheck":
            sound_check = v != "off"
        elif k == "SoundCapture":
            sound_capture = v != "off"
        elif k == "HighlightLastMove":
            highlight_last_move = v != "off"
        elif k == "Mode":
            Pal.dark = v != "light"
        elif k == "InvisibleInfo":
            show_invisible_info = v != "off"
        elif k.startswith("EvalBar "):
            set_eval_bar(k[8:], v == "on")
        elif k == "BackgroundColor":
            Pal.custom_background = Pal.from_text(v)
        elif k == "ColorGreen":
            Pal.custom_green = Pal.from_text(v)
        elif k == "ColorBlue":
            Pal.custom_blue = Pal.from_text(v)
        elif k == "ColorPurple":
            Pal.custom_purple = Pal.from_text(v)
        elif k == "ColorBrown":
            Pal.custom_brown = Pal.from_text(v)
        elif k == "ColorGray":
            Pal.custom_gray = Pal.from_text(v)
    if piece_set().look == REAL3D:
        from . import render3d
        render3d.warmup(piece_set().white1, piece_set().black1)


def save() -> None:
    onoff = lambda b: "on" if b else "off"
    lines = [f"EvalBar {m}: {onoff(eval_bar(m))}" for m in EVAL_MODES]
    lines += [
        "Board: " + board().name, "Pieces: " + piece_set().name,
        "SoundCheck: " + onoff(sound_check), "SoundCapture: " + onoff(sound_capture),
        "HighlightLastMove: " + onoff(highlight_last_move),
        "Mode: " + ("dark" if Pal.dark else "light"),
        "InvisibleInfo: " + onoff(show_invisible_info),
        "BackgroundColor: " + Pal.to_text(Pal.custom_background),
        "ColorGreen: " + Pal.to_text(Pal.custom_green),
        "ColorBlue: " + Pal.to_text(Pal.custom_blue),
        "ColorPurple: " + Pal.to_text(Pal.custom_purple),
        "ColorBrown: " + Pal.to_text(Pal.custom_brown),
        "ColorGray: " + Pal.to_text(Pal.custom_gray),
    ]
    storage.write_text(FILE, "".join(l + "\r\n" for l in lines))


# ---------------------------------------------------------------- board squares

_textures: Dict[str, QImage] = {}


def fill_square(g: QPainter, r: QRectF, light: bool, t: Optional[BoardTheme] = None) -> None:
    t = t or board()
    r = QRectF(r)
    if t.texture == IMAGE:
        if t.image is None:
            g.fillRect(r, t.light if light else t.dark)
            return
        # light square = a8 (top-left), dark square = b8 of the uploaded board
        cw, ch = t.image.width() / 8, t.image.height() / 8
        g.save()
        g.setRenderHint(QPainter.SmoothPixmapTransform)
        g.drawImage(r, t.image, QRectF(0 if light else cw, 0, cw, ch))
        g.restore()
        from . import custom_art
        if custom_art.is_picture(t):
            custom_art.square_overlay(g, r, light)
        return
    if t.texture == NONE:
        g.fillRect(r, t.light if light else t.dark)
        return
    key = t.name + ("L" if light else "D")
    img = _textures.get(key)
    if img is None:
        img = make_texture(t.texture, t.light if light else t.dark, _seed(key))
        _textures[key] = img
    # shift the texture per square so neighbouring squares don't look identical
    ox = (r.x() * 0.7 + r.y() * 1.3) % img.width()
    oy = (r.y() * 0.9) % img.height()
    g.save()
    g.setClipRect(r)
    from PySide6.QtGui import QBrush, QTransform
    brush = QBrush(img)
    brush.setTransform(QTransform.fromTranslate(ox, oy))
    g.fillRect(r, brush)
    g.restore()


def _seed(key: str) -> int:
    h = 0
    for ch in key:
        h = (h * 31 + ord(ch)) & 0x7FFFFFFF
    return h


def make_texture(kind: str, base: QColor, seed: int) -> QImage:
    """Tileable wood grain or cloudy marble in the given color."""
    S, N = (256, 8) if np is not None else (96, 8)
    rnd = random.Random(seed)

    def grid(n):
        a = [[rnd.random() for _ in range(n + 1)] for _ in range(n + 1)]
        for i in range(n + 1):  # tileable
            a[i][n] = a[i][0]
            a[n][i] = a[0][i]
        return a

    g1, g2, g3 = grid(N), grid(N * 2), grid(4)
    if np is not None:
        def noise(gr, n, x, y):
            ga = np.array(gr, dtype=np.float32)
            fx0, fy0 = np.floor(x), np.floor(y)
            x0 = (fx0.astype(int) % n)
            y0 = (fy0.astype(int) % n)
            fx, fy = x - fx0, y - fy0
            fx = fx * fx * (3 - 2 * fx)
            fy = fy * fy * (3 - 2 * fy)
            a, b = ga[x0, y0], ga[x0 + 1, y0]
            c, d = ga[x0, y0 + 1], ga[x0 + 1, y0 + 1]
            top = a + (b - a) * fx
            return top + ((c + (d - c) * fx) - top) * fy

        ys, xs = np.mgrid[0:S, 0:S].astype(np.float32)
        u, v = xs / S, ys / S
        turb = noise(g1, N, u * N, v * N) * 0.65 + noise(g2, N * 2, u * N * 2, v * N * 2) * 0.35
        if kind == WOOD:
            bend = noise(g3, 4, u * 4, v * 4)
            ring = np.sin((v * 12 + bend * 1.3) * math.pi * 2)
            fine = noise(g2, N * 2, u * N * 2, v * N * 2)
            jitter = np.array([rnd.random() for _ in range(S * S)], dtype=np.float32).reshape(S, S)
            shade = 0.92 + ring * 0.055 + (fine - 0.5) * 0.05 + (jitter - 0.5) * 0.025
        else:
            vein = np.abs(np.sin((u * 2 + v + turb * 1.6) * math.pi))
            shade = 0.97 + (turb - 0.5) * 0.1 - 0.16 * np.exp(-(vein * vein) / 0.0025)
        rgb = np.empty((S, S, 4), dtype=np.uint8)
        rgb[..., 0] = np.clip(base.blue() * shade, 0, 255)
        rgb[..., 1] = np.clip(base.green() * shade, 0, 255)
        rgb[..., 2] = np.clip(base.red() * shade, 0, 255)
        rgb[..., 3] = 255
        img = QImage(rgb.tobytes(), S, S, S * 4, QImage.Format_ARGB32)
        return img.copy()

    def noise1(gr, n, x, y):
        x0, y0 = int(math.floor(x)) % n, int(math.floor(y)) % n
        fx, fy = x - math.floor(x), y - math.floor(y)
        fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        a, b, c, d = gr[x0][y0], gr[x0 + 1][y0], gr[x0][y0 + 1], gr[x0 + 1][y0 + 1]
        top = a + (b - a) * fx
        return top + ((c + (d - c) * fx) - top) * fy

    img = QImage(S, S, QImage.Format_RGB32)
    for y in range(S):
        for x in range(S):
            u, v = x / S, y / S
            turb = noise1(g1, N, u * N, v * N) * 0.65 + noise1(g2, N * 2, u * N * 2, v * N * 2) * 0.35
            if kind == WOOD:
                bend = noise1(g3, 4, u * 4, v * 4)
                ring = math.sin((v * 12 + bend * 1.3) * math.pi * 2)
                shade = 0.92 + ring * 0.055 + (noise1(g2, N * 2, u * N * 2, v * N * 2) - 0.5) * 0.05
            else:
                vein = abs(math.sin((u * 2 + v + turb * 1.6) * math.pi))
                shade = 0.97 + (turb - 0.5) * 0.1 - 0.16 * math.exp(-(vein * vein) / 0.0025)
            cl = lambda c: max(0, min(255, int(c * shade)))
            img.setPixel(x, y, QColor(cl(base.red()), cl(base.green()), cl(base.blue())).rgb())
    return img
