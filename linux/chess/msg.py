"""Message box in the app's style with translated buttons (Yes / No / Cancel / OK).
Port of src/Msg.cs. Returns "ok", "yes", "no" or "cancel"."""
from __future__ import annotations

from typing import Optional, Tuple

from PySide6.QtCore import QRect, QRectF, Qt
from PySide6.QtGui import QFontMetrics, QPainter
from PySide6.QtWidgets import QWidget

from . import gfx
from .lang import t
from .theme import C, Pal
from .widgets import Dialog, FlatButton, PaintBox, make_check, make_label

ICONS = {"info": (C(27, 160, 150), "i"), "warning": (C(232, 160, 40), "!"),
         "error": (C(205, 60, 50), "×"), "question": (C(70, 130, 210), "?")}
BUTTONS = {"ok": ["OK"], "yesno": ["Yes", "No"], "yesnocancel": ["Yes", "No", "Cancel"],
           "okcancel": ["OK", "Cancel"]}

# Tests can set this to answer message boxes automatically: a function (text, caption) -> result
auto_answer = None


def show(parent: Optional[QWidget], text: str, caption: str, buttons: str = "ok", icon: str = "info",
         default: int = 0, check_text: Optional[str] = None) -> str:
    return show_with_check(parent, text, caption, buttons, icon, default, check_text)[0]


def show_with_check(parent, text, caption, buttons="ok", icon="info", default=0,
                    check_text=None) -> Tuple[str, bool]:
    if auto_answer is not None:
        return auto_answer(text, caption), False
    names = BUTTONS[buttons]
    default = min(default, len(names) - 1)
    text, caption = t(text), t(caption)
    W, ICON, PAD = 480, 44, 22
    text_w = W - PAD * 3 - ICON
    f = gfx.font(11)
    br = QFontMetrics(f).boundingRect(QRect(0, 0, text_w, 4000), Qt.TextWordWrap, text)
    text_h = max(ICON, br.height() + 6)
    btn_y = PAD + text_h + 20 + (36 if check_text else 0)
    d = Dialog(parent, caption, W, btn_y + 46 + PAD)
    color, ch = ICONS.get(icon, ICONS["info"])

    def paint_icon(g: QPainter, r: QRectF) -> None:
        g.setPen(Qt.NoPen)
        g.setBrush(color)
        g.drawEllipse(QRectF(1, 1, ICON - 3, ICON - 3))
        g.setPen(C(255, 255, 255))
        g.setFont(gfx.pixel_font(20, True))
        g.drawText(QRectF(0, 0, ICON - 1, ICON - 1), Qt.AlignCenter, ch)

    PaintBox(d, paint_icon, QRect(PAD, PAD, ICON, ICON))
    lbl = make_label(d, text, PAD * 2 + ICON, PAD, text_w, text_h, 11, translate=False)
    lbl.setTextInteractionFlags(Qt.TextSelectableByMouse)
    chk = None
    if check_text:
        chk = make_check(d, check_text, PAD * 2 + ICON, PAD + text_h + 12, text_w, 28, 10, color=Pal.text_dim)
    bw, gap = 120, 10
    x = W - PAD - len(names) * bw - (len(names) - 1) * gap
    result = {"v": None}
    for i, n in enumerate(names):
        b = FlatButton(n, Pal.green if i == default else Pal.btn, d)
        b.setGeometry(x + i * (bw + gap), btn_y, bw, 42)
        b.clicked.connect(lambda _=False, v=n.lower(): (result.__setitem__("v", v), d.accept()))
        if i == default:
            b.setDefault(True)
            b.setFocus()
    d.exec()
    # closing with the X (or Esc) counts as Cancel, or No when there is no Cancel
    closed = "cancel" if "Cancel" in names else names[-1].lower()
    return result["v"] or closed, chk is not None and chk.isChecked()
