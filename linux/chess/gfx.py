"""Drawing helpers: fonts, piece glyphs, all piece looks, round badges, flags and the app icon.
Port of the Gfx class (src/Program.cs), Theme.DrawStyledPiece (src/Theme.cs), the badge controls
and L.DrawFlag (src/Lang.cs)."""
from __future__ import annotations

import math
from typing import Dict, Optional, Tuple

from PySide6.QtCore import QPointF, QRectF, Qt
from PySide6.QtGui import (QBrush, QColor, QFont, QFontDatabase, QFontMetricsF, QGradient, QImage,
                           QLinearGradient, QPainter, QPainterPath, QPen, QPixmap, QPolygonF,
                           QRadialGradient, QTransform)

from . import rules, theme
from .theme import BRILLIANT, Pal, C, with_alpha

SOLID = "♚♛♜♝♞♟"    # king, queen, rook, bishop, knight, pawn (index 6 - piece type)
OUTLINE = "♔♕♖♗♘♙"

_ui_family: Optional[str] = None
_piece_family: Optional[str] = None


def _families() -> set:
    try:
        return set(QFontDatabase.families())
    except Exception:  # pragma: no cover - no application yet
        return set()


def ui_family() -> str:
    """Segoe UI on Windows (like the original), otherwise a common Linux UI font."""
    global _ui_family
    if _ui_family is None:
        fams = _families()
        _ui_family = next((f for f in ("Segoe UI", "Noto Sans", "DejaVu Sans", "Liberation Sans", "Cantarell",
                                       "Ubuntu") if f in fams), QFont().defaultFamily())
    return _ui_family


def piece_family() -> str:
    global _piece_family
    if _piece_family is None:
        fams = _families()
        _piece_family = next((f for f in ("Segoe UI Symbol", "Arial Unicode MS", "DejaVu Sans",
                                          "Noto Sans Symbols2", "FreeSerif") if f in fams),
                             QFont().defaultFamily())
    return _piece_family


def font(pt: float, bold: bool = False, italic: bool = False, family: Optional[str] = None) -> QFont:
    """Font size in points, like the WinForms fonts."""
    f = QFont(family or ui_family())
    f.setPointSizeF(pt)
    f.setBold(bold)
    f.setItalic(italic)
    return f


def pixel_font(px: float, bold: bool = False, italic: bool = False, family: Optional[str] = None) -> QFont:
    f = QFont(family or ui_family())
    f.setPixelSize(max(1, int(round(px))))
    f.setBold(bold)
    f.setItalic(italic)
    return f


# ---------------------------------------------------------------- glyphs

_path_cache: Dict[Tuple, QPainterPath] = {}


def glyph_path(ch: str, rect: QRectF, winding: bool = False) -> QPainterPath:
    """The glyph as a path, centered in rect, em size = 80% of the rect height."""
    rect = QRectF(rect)
    key = (ch, round(rect.width(), 1), round(rect.height(), 1), winding)
    base = _path_cache.get(key)
    if base is None:
        f = QFont(piece_family())
        f.setPixelSize(max(1, int(round(rect.height() * 0.80))))
        fm = QFontMetricsF(f)
        x = rect.width() / 2 - fm.horizontalAdvance(ch) / 2
        y = rect.height() / 2 - fm.height() / 2 + fm.ascent()
        base = QPainterPath()
        base.addText(x, y, f, ch)
        base.setFillRule(Qt.WindingFill if winding else Qt.OddEvenFill)
        if len(_path_cache) > 3000:
            _path_cache.clear()
        _path_cache[key] = base
    return base.translated(rect.x(), rect.y())


_sil_cache: Dict[Tuple, QPainterPath] = {}


def silhouette(ch: str, rect: QRectF) -> QPainterPath:
    """The whole piece area (holes of the glyph filled in): union of all sub-paths."""
    rect = QRectF(rect)
    key = (ch, round(rect.width(), 1), round(rect.height(), 1))
    base = _sil_cache.get(key)
    if base is None:
        src = glyph_path(ch, QRectF(0, 0, rect.width(), rect.height()))
        base = QPainterPath()
        base.setFillRule(Qt.WindingFill)
        for poly in src.toSubpathPolygons():
            one = QPainterPath()
            one.addPolygon(poly)
            one.closeSubpath()
            base = base.united(one)
        base = base.simplified()
        if len(_sil_cache) > 3000:
            _sil_cache.clear()
        _sil_cache[key] = base
    return base.translated(rect.x(), rect.y())


# ---------------------------------------------------------------- pieces

def draw_piece(g: QPainter, v: int, rect: QRectF, strong_outline: bool = False) -> None:
    """Draws a piece in the chosen set. strong_outline: small icons (captured pieces, promotion),
    black pieces filled completely; these stay visible even with the invisible set."""
    if v == 0:
        return
    rect = QRectF(rect)
    force_classic = strong_outline and theme.piece_set().look == theme.INVISIBLE
    if theme.piece_index != 0 and not force_classic:
        draw_styled_piece(g, v, rect, theme.piece_set())
        return
    _draw_classic(g, v, rect, strong_outline)


def _draw_classic(g: QPainter, v: int, rect: QRectF, strong_outline: bool) -> None:
    idx = 6 - abs(v)
    g.save()
    g.setRenderHint(QPainter.Antialiasing)
    g.setPen(Qt.NoPen)
    if v > 0:
        g.setBrush(C(255, 255, 255))
        g.drawPath(glyph_path(SOLID[idx], rect, True))
        g.setBrush(C(25, 25, 25))
        g.drawPath(glyph_path(OUTLINE[idx], rect))
    elif strong_outline:
        # solid dark silhouette, details as grey lines
        g.setBrush(C(25, 25, 25))
        g.drawPath(silhouette(SOLID[idx], rect))
        g.setBrush(Qt.NoBrush)
        g.setPen(QPen(C(150, 150, 150), max(1.0, rect.height() / 40)))
        g.drawPath(glyph_path(SOLID[idx], rect))
    else:
        g.setBrush(C(25, 25, 25))
        g.setPen(QPen(C(255, 255, 255, 120), max(1.0, rect.height() / 70)))
        g.drawPath(glyph_path(SOLID[idx], rect))
    g.restore()


def _darken(c: QColor, t: float) -> QColor:
    return C(int(c.red() * (1 - t)), int(c.green() * (1 - t)), int(c.blue() * (1 - t)), c.alpha())


def _lighten(c: QColor, t: float) -> QColor:
    return C(int(c.red() + (255 - c.red()) * t), int(c.green() + (255 - c.green()) * t),
             int(c.blue() + (255 - c.blue()) * t), c.alpha())


def _linear(r: QRectF, angle: float, stops) -> QLinearGradient:
    """Gradient across r at the given angle (degrees, 0 = left to right, 90 = top to bottom)."""
    a = math.radians(angle)
    dx, dy = math.cos(a), math.sin(a)
    half = (abs(r.width() * dx) + abs(r.height() * dy)) / 2
    c = r.center()
    lg = QLinearGradient(c.x() - dx * half, c.y() - dy * half, c.x() + dx * half, c.y() + dy * half)
    for pos, col in stops:
        lg.setColorAt(pos, col)
    return lg


def _grow(r: QRectF) -> QRectF:
    return r.adjusted(-1, -1, 1, 1)


def _shine(g: QPainter, body: QPainterPath, b: QRectF, alpha: int) -> None:
    """Soft highlight in the upper left, clipped to the piece."""
    g.save()
    g.setClipPath(body, Qt.IntersectClip)
    hl = QRectF(b.x() - b.width() * 0.15, b.y() - b.height() * 0.2, b.width() * 0.85, b.height() * 0.7)
    rg = QRadialGradient(QPointF(0.5, 0.5), 0.5, QPointF(0.45, 0.45))
    rg.setCoordinateMode(QGradient.ObjectBoundingMode)
    rg.setColorAt(0, C(255, 255, 255, alpha))
    rg.setColorAt(1, C(255, 255, 255, 0))
    g.setPen(Qt.NoPen)
    g.setBrush(QBrush(rg))
    g.drawEllipse(hl)
    g.restore()


def draw_styled_piece(g: QPainter, v: int, rect: QRectF, s: theme.PieceSet) -> None:
    """The silhouette is filled (with gradients/shine for 3D looks), then the outline glyph adds
    the contour and inner detail lines."""
    if v == 0 or s.look == theme.INVISIBLE:
        return
    rect = QRectF(rect)
    if s.look == theme.CUSTOM:
        from . import custom_art
        custom_art.draw_piece(g, v, rect, s)
        return
    if s.look == theme.REAL3D:
        from . import render3d
        if render3d.available():
            render3d.draw(g, v, rect, s.white1, s.black1)
            return
        s = theme.BASE_PIECES[1]  # no numpy: the plain 3D look instead
    if s.look == theme.CLASSIC:
        _draw_classic(g, v, rect, False)
        return
    white = v > 0
    idx = 6 - abs(v)
    c1 = s.white1 if white else s.black1
    c2 = s.white2 if white else s.black2
    line = s.white_line if white else s.black_line
    h = rect.height()
    lines = glyph_path(OUTLINE[idx], rect)
    body = silhouette(SOLID[idx], rect)
    bounds = body.boundingRect()
    if bounds.width() <= 0:
        return
    g.save()
    g.setRenderHint(QPainter.Antialiasing)
    g.setPen(Qt.NoPen)

    if s.look in (theme.SHADED3D, theme.METAL, theme.GLASS):  # drop shadow
        g.setBrush(C(0, 0, 0, 45 if s.look == theme.GLASS else 70))
        g.drawPath(body.translated(h * 0.035, h * 0.05))

    if s.look == theme.GLOSSY:  # soft round shadow on the "floor"
        floor = QRectF(bounds.x() - bounds.width() * 0.02, bounds.bottom() - h * 0.05,
                       bounds.width() * 1.08, h * 0.11)
        rg = QRadialGradient(QPointF(0.5, 0.5), 0.5)
        rg.setCoordinateMode(QGradient.ObjectBoundingMode)
        rg.setColorAt(0, C(0, 0, 0, 110))
        rg.setColorAt(1, C(0, 0, 0, 0))
        g.setBrush(QBrush(rg))
        g.drawEllipse(floor)

    look = s.look
    if look == theme.GLOSSY:
        # round, turned-wood look: dark at both sides, bright band left of the middle
        g.setBrush(QBrush(_linear(_grow(bounds), 0, [
            (0, _darken(c2, 0.25)), (0.12, c2), (0.3, c1), (0.4, _lighten(c1, 0.55)),
            (0.55, c1), (0.82, c2), (1, _darken(c2, 0.35))])))
        g.drawPath(body)
        g.setBrush(QBrush(_linear(_grow(bounds), 90, [(0, C(255, 255, 255, 25)), (1, C(0, 0, 0, 110))])))
        g.drawPath(body)
        _shine(g, body, bounds, 170)
        g.setBrush(C(255, 255, 255, 70))  # thin bright rim on the right edge
        g.drawPath(body.subtracted(body.translated(-h * 0.02, 0)))
    elif look in (theme.FLAT, theme.BOLD):
        g.setBrush(c1)
        g.drawPath(body)
    elif look == theme.SHADED3D:
        g.setBrush(QBrush(_linear(_grow(bounds), 65, [(0, c1), (1, c2)])))
        g.drawPath(body)
        _shine(g, body, bounds, 150)
    elif look == theme.METAL:
        g.setBrush(QBrush(_linear(_grow(bounds), 0, [
            (0, c2), (0.25, c1), (0.42, _lighten(c1, 0.6)), (0.6, c1), (0.85, c2), (1, _lighten(c2, 0.2))])))
        g.drawPath(body)
        _shine(g, body, bounds, 110)
    elif look == theme.GLASS:
        g.setBrush(QBrush(_linear(_grow(bounds), 80, [(0, with_alpha(c1, 170)), (1, with_alpha(c2, 215))])))
        g.drawPath(body)
        _shine(g, body, bounds, 200)
    elif look == theme.NEON:
        g.setBrush(C(18, 16, 28, 235))
        g.drawPath(body)
        g.setBrush(Qt.NoBrush)
        for i in (3, 2, 1):  # glow: wide transparent strokes, then a bright thin one
            pen = QPen(with_alpha(c1, 40 + (3 - i) * 30), h * 0.025 * i)
            pen.setJoinStyle(Qt.RoundJoin)
            g.setPen(pen)
            g.drawPath(lines)
        g.setPen(Qt.NoPen)

    # contour and inner detail lines
    if look == theme.NEON:
        g.setBrush(line)
        g.drawPath(lines)
    else:
        alpha = 255 if look in (theme.FLAT, theme.BOLD) else 150 if look == theme.GLOSSY else 215
        g.setBrush(with_alpha(line, alpha))
        g.drawPath(lines)
        if look == theme.BOLD:
            pen = QPen(line, max(1.2, h * 0.022))
            pen.setJoinStyle(Qt.RoundJoin)
            g.setPen(pen)
            g.setBrush(Qt.NoBrush)
            g.drawPath(lines)
    g.restore()


# ---------------------------------------------------------------- app icon

def icon_image(size: int) -> QImage:
    """Rounded square in the board colors with a knight."""
    img = QImage(size, size, QImage.Format_ARGB32_Premultiplied)
    img.fill(Qt.transparent)
    g = QPainter(img)
    g.setRenderHint(QPainter.Antialiasing)
    r = size * 0.18
    path = QPainterPath()
    path.addRoundedRect(QRectF(0, 0, size - 1, size - 1), r, r)
    b = theme.board()
    g.fillPath(path, QBrush(_linear(QRectF(0, 0, size, size), 45, [(0, b.light), (1, b.dark)])))
    draw_piece(g, rules.N, QRectF(0, size * 0.02, size, size))
    g.end()
    return img


# ---------------------------------------------------------------- round badges

def _badge_base(g: QPainter, w: float, hover: bool, color: QColor) -> QRectF:
    g.setRenderHint(QPainter.Antialiasing)
    pad = 0 if hover else 2
    d = w - 2 * pad
    r = QRectF(pad, pad, d * 0.94, d * 0.94)
    g.setPen(Qt.NoPen)
    g.setBrush(C(0, 0, 0, 90))
    g.drawEllipse(QRectF(r.x() + d * 0.04, r.y() + d * 0.06, r.width(), r.height()))
    g.setBrush(color)
    g.drawEllipse(r)
    g.setBrush(Qt.NoBrush)
    g.setPen(QPen(C(255, 255, 255), max(1.5, d / 14)))
    g.drawEllipse(r)
    g.setPen(Qt.NoPen)
    return r


def draw_brilliant_badge(g: QPainter, r: QRectF) -> None:
    """Round teal "!!" badge used for brilliant moves."""
    r = QRectF(r)
    g.save()
    g.setRenderHint(QPainter.Antialiasing)
    d = min(r.width(), r.height())
    g.setPen(Qt.NoPen)
    g.setBrush(C(0, 0, 0, 90))
    g.drawEllipse(QRectF(r.x() + d * 0.04, r.y() + d * 0.06, d * 0.94, d * 0.94))
    g.setBrush(BRILLIANT)
    g.drawEllipse(QRectF(r.x(), r.y(), d * 0.94, d * 0.94))
    g.setBrush(Qt.NoBrush)
    g.setPen(QPen(C(255, 255, 255), max(1.5, d / 14)))
    g.drawEllipse(QRectF(r.x(), r.y(), d * 0.94, d * 0.94))
    g.setFont(pixel_font(d * 0.5, True))
    g.drawText(QRectF(r.x(), r.y() + d * 0.02, d * 0.94, d * 0.94), Qt.AlignCenter, "!!")
    g.restore()


def paint_brilliant(g: QPainter, w: float, hover: bool) -> None:
    pad = 0 if hover else 2
    draw_brilliant_badge(g, QRectF(pad, pad, w - 2 * pad, w - 2 * pad))


def paint_design(g: QPainter, w: float, hover: bool) -> None:
    """Paint brush on purple: board and piece design."""
    r = _badge_base(g, w, hover, C(130, 80, 150))
    P = lambda x, y: QPointF(r.x() + r.width() * x, r.y() + r.height() * y)
    pen = QPen(C(235, 190, 120), r.width() * 0.13)
    pen.setCapStyle(Qt.RoundCap)
    g.setPen(pen)
    g.drawLine(P(0.78, 0.2), P(0.53, 0.45))
    pen = QPen(C(205, 210, 218), r.width() * 0.16)
    pen.setCapStyle(Qt.FlatCap)
    g.setPen(pen)
    g.drawLine(P(0.55, 0.43), P(0.45, 0.53))
    tip = QPainterPath(P(0.4, 0.48))
    tip.cubicTo(P(0.32, 0.55), P(0.24, 0.7), P(0.2, 0.8))
    tip.cubicTo(P(0.3, 0.76), P(0.45, 0.68), P(0.5, 0.58))
    tip.closeSubpath()
    g.setPen(Qt.NoPen)
    g.setBrush(C(255, 205, 60))
    g.drawPath(tip)
    stroke = QPainterPath(P(0.2, 0.84))
    stroke.cubicTo(P(0.35, 0.9), P(0.55, 0.78), P(0.7, 0.82))
    pen = QPen(C(255, 205, 60), r.width() * 0.07)
    pen.setCapStyle(Qt.RoundCap)
    g.setPen(pen)
    g.setBrush(Qt.NoBrush)
    g.drawPath(stroke)


def paint_gear(g: QPainter, w: float, hover: bool) -> None:
    r = _badge_base(g, w, hover, C(96, 104, 118))
    cx, cy = r.center().x(), r.center().y()
    outer, inner, hole = r.width() * 0.34, r.width() * 0.25, r.width() * 0.1
    teeth = 8
    pts = []
    for i in range(teeth):
        a = i * 2 * math.pi / teeth
        wdt = math.pi / teeth * 0.55
        for ang, rad in ((a - wdt * 1.25, inner), (a - wdt * 0.8, outer), (a + wdt * 0.8, outer),
                         (a + wdt * 1.25, inner)):
            pts.append(QPointF(cx + math.cos(ang) * rad, cy + math.sin(ang) * rad))
    gear = QPainterPath()
    gear.addPolygon(QPolygonF(pts))
    gear.closeSubpath()
    gear.addEllipse(QPointF(cx, cy), hole, hole)
    gear.setFillRule(Qt.OddEvenFill)
    g.setBrush(C(255, 255, 255))
    g.drawPath(gear)


def paint_lamp(g: QPainter, w: float, hover: bool) -> None:
    r = _badge_base(g, w, hover, C(214, 160, 20))
    cx, ww, y = r.center().x(), r.width(), r.y()
    g.setBrush(C(255, 255, 255))
    g.drawEllipse(QRectF(cx - ww * 0.2, y + ww * 0.16, ww * 0.4, ww * 0.4))
    g.drawPolygon(QPolygonF([QPointF(cx - ww * 0.15, y + ww * 0.46), QPointF(cx + ww * 0.15, y + ww * 0.46),
                             QPointF(cx + ww * 0.1, y + ww * 0.62), QPointF(cx - ww * 0.1, y + ww * 0.62)]))
    g.drawRect(QRectF(cx - ww * 0.1, y + ww * 0.65, ww * 0.2, ww * 0.06))
    g.drawRect(QRectF(cx - ww * 0.07, y + ww * 0.73, ww * 0.14, ww * 0.05))


def paint_stats(g: QPainter, w: float, hover: bool) -> None:
    r = _badge_base(g, w, hover, C(46, 140, 110))
    bw, gap = r.width() * 0.12, r.width() * 0.06
    base_y = r.y() + r.height() * 0.72
    x0 = r.x() + r.width() / 2 - (3 * bw + 2 * gap) / 2
    g.setBrush(C(255, 255, 255))
    for i, hh in enumerate((0.2, 0.32, 0.44)):
        g.drawRect(QRectF(x0 + i * (bw + gap), base_y - r.height() * hh, bw, r.height() * hh))


def paint_fullscreen(g: QPainter, w: float, hover: bool, is_full: bool = False) -> None:
    r = _badge_base(g, w, hover, C(70, 90, 120))
    d = w - 2 * (0 if hover else 2)
    cx, cy = r.center().x(), r.center().y()
    a, l = r.width() * 0.2, r.width() * 0.11
    pen = QPen(C(255, 255, 255), max(2.0, d / 16))
    pen.setCapStyle(Qt.RoundCap)
    pen.setJoinStyle(Qt.RoundJoin)
    g.setPen(pen)
    for i in range(4):
        sx = -1 if i % 2 == 0 else 1
        sy = -1 if i < 2 else 1
        x, y = cx + sx * a, cy + sy * a
        dr = -1 if is_full else 1
        tx = x - sx * l if is_full else x
        ty = y - sy * l if is_full else y
        g.drawPolyline(QPolygonF([QPointF(tx, ty - sy * l * dr), QPointF(tx, ty), QPointF(tx - sx * l * dr, ty)]))


def paint_learn(g: QPainter, w: float, hover: bool) -> None:
    r = _badge_base(g, w, hover, C(214, 128, 30))
    pr = QRectF(r.x() + r.width() * 0.12, r.y() + r.height() * 0.12, r.width() * 0.76, r.height() * 0.76)
    g.setBrush(C(255, 255, 255))
    g.drawPath(glyph_path(SOLID[4], pr, True))


def paint_language(g: QPainter, w: float, hover: bool) -> None:
    from . import lang
    g.setRenderHint(QPainter.Antialiasing)
    pad = 0 if hover else 2
    d = w - 2 * pad
    r = QRectF(pad, pad, d * 0.94, d * 0.94)
    g.setPen(Qt.NoPen)
    g.setBrush(C(0, 0, 0, 90))
    g.drawEllipse(QRectF(r.x() + d * 0.04, r.y() + d * 0.06, r.width(), r.height()))
    # Draw the flag into a picture and fill a smooth circle with it (round edge, no square corners;
    # a clip path would be replaced by the clipping inside draw_flag)
    size = max(1, int(math.ceil(r.width())))
    img = QImage(size, size, QImage.Format_ARGB32_Premultiplied)
    img.fill(0)
    bg = QPainter(img)
    fw = size * 1.5  # flag 3:2, centered: the middle part fills the circle
    draw_flag(bg, lang.code, QRectF((size - fw) / 2, 0, fw, size))
    bg.end()
    brush = QBrush(img)
    brush.setTransform(QTransform.fromTranslate(r.x(), r.y()))
    g.setPen(Qt.NoPen)
    g.setBrush(brush)
    g.drawEllipse(r)
    g.setBrush(Qt.NoBrush)
    g.setPen(QPen(C(255, 255, 255), max(1.5, d / 14)))
    g.drawEllipse(r)


# ---------------------------------------------------------------- flags

def draw_flag(g: QPainter, code: str, r: QRectF) -> None:
    r = QRectF(r)
    g.save()
    g.setRenderHint(QPainter.Antialiasing)
    g.setPen(Qt.NoPen)
    if code == "de":
        _stripes(g, r, False, C(0, 0, 0), C(221, 0, 0), C(255, 206, 0))
    elif code == "fr":
        _stripes(g, r, True, C(0, 35, 149), C(255, 255, 255), C(237, 41, 57))
    elif code == "it":
        _stripes(g, r, True, C(0, 146, 70), C(255, 255, 255), C(206, 43, 55))
    elif code == "ru":
        _stripes(g, r, False, C(255, 255, 255), C(0, 57, 166), C(213, 43, 30))
    elif code == "es":
        g.fillRect(r, C(198, 11, 30))
        g.fillRect(QRectF(r.x(), r.y() + r.height() / 4, r.width(), r.height() / 2), C(255, 196, 0))
    elif code == "tr":
        g.fillRect(r, C(227, 10, 23))
        h = r.height()
        cx, cy = r.x() + r.width() * 0.38, r.y() + h / 2
        r1, r2 = h * 0.25, h * 0.2
        moon = QPainterPath()
        moon.addEllipse(QPointF(cx, cy), r1, r1)
        cut = QPainterPath()
        cut.addEllipse(QPointF(cx + h * 0.06, cy), r2, r2)
        g.setBrush(C(255, 255, 255))
        g.drawPath(moon.subtracted(cut))
        _star(g, cx + h * 0.27, cy, h * 0.12)
    else:
        _union_jack(g, r)
    g.restore()


def _stripes(g, r, vertical, a, b, c):
    for i, col in enumerate((a, b, c)):
        if vertical:
            g.fillRect(QRectF(r.x() + r.width() * i / 3, r.y(), r.width() / 3 + 0.5, r.height()), col)
        else:
            g.fillRect(QRectF(r.x(), r.y() + r.height() * i / 3, r.width(), r.height() / 3 + 0.5), col)


def _star(g, cx, cy, rad):
    pts = []
    for i in range(10):
        a = math.pi * i / 5 + math.pi  # one tip points left, like the Turkish flag
        rr = rad if i % 2 == 0 else rad * 0.4
        pts.append(QPointF(cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    g.setBrush(C(255, 255, 255))
    g.drawPolygon(QPolygonF(pts))


def _union_jack(g, r):
    blue, red = C(1, 33, 105), C(200, 16, 46)
    g.fillRect(r, blue)
    g.save()
    g.setClipRect(r)
    t = r.height() / 30
    for col, wdt in ((C(255, 255, 255), 6 * t), (red, 2 * t)):
        g.setPen(QPen(col, wdt))
        g.drawLine(r.topLeft(), r.bottomRight())
        g.drawLine(r.topRight(), r.bottomLeft())
    g.setPen(Qt.NoPen)
    cx, cy = r.center().x(), r.center().y()
    g.fillRect(QRectF(cx - 5 * t, r.top(), 10 * t, r.height()), C(255, 255, 255))
    g.fillRect(QRectF(r.left(), cy - 5 * t, r.width(), 10 * t), C(255, 255, 255))
    g.fillRect(QRectF(cx - 3 * t, r.top(), 6 * t, r.height()), red)
    g.fillRect(QRectF(r.left(), cy - 3 * t, r.width(), 6 * t), red)
    g.restore()


def rounded(r: QRectF, rad: float) -> QPainterPath:
    p = QPainterPath()
    p.addRoundedRect(QRectF(r), rad, rad)
    return p
