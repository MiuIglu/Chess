"""Small building blocks in the app's style: flat buttons, toggle buttons that stay readable when
checked, labels, check boxes, round badges, dialogs, and automatic translation of widget texts
(like L.Track in the Windows version: texts are English keys from lang/*.txt)."""
from __future__ import annotations

from typing import Callable, Optional

from PySide6.QtCore import QRect, QRectF, Qt, Signal
from PySide6.QtGui import QColor, QPainter
from PySide6.QtWidgets import (QApplication, QCheckBox, QDialog, QLabel, QPushButton, QWidget)

from . import gfx, lang
from .lang import t
from .theme import Pal

# ---------------------------------------------------------------- translation

_installed = False


def set_text(w, key: str) -> None:
    """Shows the translation of key and remembers key, so a language switch updates the widget."""
    w.setProperty("tr_key", key)
    w.setText(t(key))


def set_tip(w, key: str) -> None:
    w.setProperty("tr_tip", key)
    w.setToolTip(t(key) if key else "")


def set_title(w, key: str) -> None:
    w.setProperty("tr_title", key)
    w.setWindowTitle(t(key))


def retranslate_all() -> None:
    app = QApplication.instance()
    if app is None:
        return
    for w in app.allWidgets():
        k = w.property("tr_key")
        if k is not None and hasattr(w, "setText"):
            w.setText(t(k))
        k = w.property("tr_tip")
        if k is not None:
            w.setToolTip(t(k) if k else "")
        k = w.property("tr_title")
        if k is not None:
            w.setWindowTitle(t(k))
        if isinstance(w, RoundBadge):
            w.update()


def install_translation() -> None:
    global _installed
    if not _installed:
        lang.on_change(retranslate_all)
        _installed = True


# ---------------------------------------------------------------- colors

def css(c: QColor) -> str:
    return "rgba(%d,%d,%d,%d)" % (c.red(), c.green(), c.blue(), c.alpha())


# ---------------------------------------------------------------- buttons

class FlatButton(QPushButton):
    """Flat colored button without a border; the text color is readable on its background."""

    def __init__(self, text: str = "", back: Optional[QColor] = None, parent: Optional[QWidget] = None):
        super().__init__(parent)
        self.setCursor(Qt.PointingHandCursor)
        self.setFocusPolicy(Qt.TabFocus)
        self.setFont(gfx.font(11, True))
        self.back = back or Pal.btn
        self.fore: Optional[QColor] = None
        self.off_back: Optional[QColor] = None
        if text:
            set_text(self, text)
        self.apply()

    def set_colors(self, back: QColor, fore: Optional[QColor] = None, off_back: Optional[QColor] = None) -> None:
        self.back, self.fore, self.off_back = QColor(back), fore, off_back
        self.apply()

    def apply(self) -> None:
        fore = self.fore or Pal.text_on(self.back)
        hover = Pal.blend(self.back, Pal.text_on(self.back), 0.12)
        off = self.off_back or self.back
        dim = Pal.blend(fore, off, 0.45)
        self.setStyleSheet(
            f"QPushButton{{background:{css(self.back)};color:{css(fore)};border:none;padding:2px 6px;}}"
            f"QPushButton:hover{{background:{css(hover)};}}"
            f"QPushButton:pressed{{background:{css(Pal.blend(self.back, QColor(0, 0, 0), 0.15))};}}"
            f"QPushButton:disabled{{background:{css(off)};color:{css(dim)};}}")


def set_enabled(b: FlatButton, on: bool, on_color: QColor, off_color: QColor) -> None:
    """Like SetEnabled in MainForm: a disabled button takes the faded color."""
    b.setEnabled(on)
    b.set_colors(on_color, Pal.text_on(on_color), off_color)


class ToggleButton(QPushButton):
    """Radio button that looks like a button. The checked one gets the highlight color and a text
    color that is readable on it (ReadableWhenChecked in the Windows version)."""

    def __init__(self, text: str, parent: Optional[QWidget] = None, pt: float = 10.5):
        super().__init__(parent)
        self.setCheckable(True)
        self.setAutoExclusive(True)
        self.setCursor(Qt.PointingHandCursor)
        self.setFont(gfx.font(pt, True))
        set_text(self, text)
        self.apply()

    def apply(self) -> None:
        self.setStyleSheet(
            f"QPushButton{{background:{css(Pal.btn)};color:{css(Pal.text)};border:none;}}"
            f"QPushButton:hover{{background:{css(Pal.blend(Pal.btn, Pal.text, 0.12))};}}"
            f"QPushButton:checked{{background:{css(Pal.view)};color:{css(Pal.text_on(Pal.view))};}}")


def checked_index(buttons, fallback: int) -> int:
    for i, b in enumerate(buttons):
        if b.isChecked():
            return i
    return fallback


# ---------------------------------------------------------------- labels and check boxes

def make_label(parent: QWidget, text: str, x: int, y: int, w: int, h: int, pt: float = 11,
               bold: bool = False, italic: bool = False, color: Optional[QColor] = None,
               align=Qt.AlignLeft | Qt.AlignTop, translate: bool = True) -> QLabel:
    l = QLabel(parent)
    l.setGeometry(x, y, w, h)
    l.setFont(gfx.font(pt, bold, italic))
    l.setWordWrap(True)
    l.setAlignment(align)
    set_color(l, color or Pal.text)
    if translate:
        set_text(l, text)
    else:
        l.setText(text)
    return l


def set_color(w: QWidget, c: QColor) -> None:
    w.setStyleSheet(f"color:{css(c)};background:transparent;")


def make_check(parent: QWidget, text: str, x: int, y: int, w: int, h: int, pt: float = 10,
               bold: bool = False, color: Optional[QColor] = None, checked: bool = False) -> QCheckBox:
    cb = QCheckBox(parent)
    cb.setGeometry(x, y, w, h)
    cb.setFont(gfx.font(pt, bold))
    cb.setCursor(Qt.PointingHandCursor)
    cb.setChecked(checked)
    cb.setStyleSheet(f"QCheckBox{{color:{css(color or Pal.text)};background:transparent;}}")
    set_text(cb, text)
    return cb


# ---------------------------------------------------------------- round badges

class RoundBadge(QWidget):
    """Round button drawn by a painter function (gear, palette, flag, knight …)."""
    clicked = Signal()

    def __init__(self, painter: Callable, parent: Optional[QWidget] = None, size: int = 46, tip: str = ""):
        super().__init__(parent)
        self.painter = painter
        self.hover = False
        self.is_full = False
        self.resize(size, size)
        self.setCursor(Qt.PointingHandCursor)
        self.setAttribute(Qt.WA_TranslucentBackground)
        if tip:
            set_tip(self, tip)

    def enterEvent(self, e) -> None:
        if self.isEnabled():
            self.hover = True
            self.update()

    def leaveEvent(self, e) -> None:
        self.hover = False
        self.update()

    def mouseReleaseEvent(self, e) -> None:
        if e.button() == Qt.LeftButton and self.rect().contains(e.position().toPoint()):
            self.clicked.emit()

    def paintEvent(self, _e) -> None:
        g = QPainter(self)
        g.setRenderHint(QPainter.Antialiasing)
        if self.painter is gfx.paint_fullscreen:
            gfx.paint_fullscreen(g, self.width(), self.hover, self.is_full)
        else:
            self.painter(g, self.width(), self.hover)
        g.end()


# ---------------------------------------------------------------- dialogs

class Dialog(QDialog):
    """Fixed-size dialog in the app's colors; children are placed like in the Windows version."""

    def __init__(self, parent: Optional[QWidget], title: str, w: int, h: int):
        super().__init__(parent)
        set_title(self, title)
        self.setFixedSize(w, h)
        self.setWindowFlag(Qt.WindowContextHelpButtonHint, False)
        self.setAutoFillBackground(True)
        p = self.palette()
        p.setColor(self.backgroundRole(), Pal.background)
        p.setColor(self.foregroundRole(), Pal.text)
        self.setPalette(p)
        self.setFont(gfx.font(11))
        self.setStyleSheet(f"QDialog{{background:{css(Pal.background)};}}")

    def button(self, text: str, back: QColor, x: int, y: int, w: int, h: int,
               accept: Optional[bool] = None) -> FlatButton:
        b = FlatButton(text, back, self)
        b.setGeometry(x, y, w, h)
        if accept is True:
            b.clicked.connect(self.accept)
            b.setDefault(True)
        elif accept is False:
            b.clicked.connect(self.reject)
        return b

    def label(self, text, x, y, w, h, pt=11, bold=False, italic=False, color=None,
              align=Qt.AlignLeft | Qt.AlignTop, translate=True) -> QLabel:
        return make_label(self, text, x, y, w, h, pt, bold, italic, color, align, translate)


class PaintBox(QWidget):
    """A widget that paints with a callback (preview boxes, swatches, tiles)."""
    clicked = Signal(object)

    def __init__(self, parent: QWidget, paint: Callable, rect: QRect = None):
        super().__init__(parent)
        self.paint = paint
        if rect is not None:
            self.setGeometry(rect)

    def paintEvent(self, _e) -> None:
        g = QPainter(self)
        g.setRenderHint(QPainter.Antialiasing)
        self.paint(g, QRectF(self.rect()))
        g.end()

    def mouseReleaseEvent(self, e) -> None:
        if e.button() == Qt.LeftButton:
            self.clicked.emit(e.position())
