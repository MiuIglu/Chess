""""Welcome to Chess Offline": shown once at the first start, then a short tour of every button.
Port of src/Welcome.cs."""
from __future__ import annotations

import datetime as dt
import os

from PySide6.QtCore import QRect, QRectF, Qt, QUrl
from PySide6.QtGui import QDesktopServices, QPainter
from PySide6.QtWidgets import QLabel, QWidget

from . import gfx, storage
from .theme import C, Pal
from .widgets import Dialog, FlatButton, PaintBox, RoundBadge, css, make_label, set_text

GITHUB_URL = "https://github.com/MiuIglu/Chess"
FLAG = "welcome-shown.txt"
W, H = 880, 680


def already_shown() -> bool:
    try:
        return storage.exists(FLAG)
    except OSError:
        return True


def show(parent=None) -> None:
    WelcomeForm(parent).exec()
    try:
        storage.write_text(FLAG, dt.date.today().strftime("%Y-%m-%d"))
    except OSError:
        pass


def tour_icon(parent, color, symbol: str) -> PaintBox:
    """Small colored square with a symbol – stands for one of the big menu buttons."""
    def paint(g: QPainter, r: QRectF):
        g.setPen(Qt.NoPen)
        g.setBrush(color)
        g.drawPath(gfx.rounded(QRectF(2, 2, r.width() - 5, r.height() - 5), 10))
        g.setPen(Pal.text_on(color))
        g.setFont(gfx.font(11 if len(symbol) > 2 else 17, True))
        g.drawText(r, Qt.AlignCenter, symbol)
    return PaintBox(parent, paint, QRect(0, 0, 46, 46))


def _link(parent, y: int, pt: float) -> QLabel:
    l = QLabel(parent)
    l.setGeometry(40, y, W - 80, 30)
    l.setFont(gfx.font(pt, True))
    l.setAlignment(Qt.AlignHCenter | Qt.AlignVCenter)
    l.setText(f'<a href="{GITHUB_URL}" style="color:{css(Pal.accent_blue)}">{GITHUB_URL}</a>')
    l.setOpenExternalLinks(False)
    l.linkActivated.connect(lambda u: QDesktopServices.openUrl(QUrl(u)))
    l.setStyleSheet("background:transparent;")
    return l


class WelcomeForm(Dialog):
    def __init__(self, parent=None):
        super().__init__(parent, "Welcome to Chess Offline", W, H)
        self.page = 0
        self.pages = [self._welcome_page(),
                      self._list_page("Ways to play", [
                          (lambda p: tour_icon(p, Pal.green, "1v1"), "Play a Friend  (1 vs 1)",
                           "Two players on one computer – you take turns making your moves."),
                          (lambda p: tour_icon(p, Pal.menu_blue, "♚"), "Play the Computer",
                           "Choose how strong the computer is: from beginner up to Stockfish at full strength."),
                          (lambda p: tour_icon(p, Pal.menu_teal, "♜"), "Openings",
                           "Practise famous openings: the computer plays the real lines, so you learn them by playing."),
                          (lambda p: tour_icon(p, Pal.menu_purple, "Elo"), "Personal Trainer",
                           "An opponent that adapts to you. Good moves make it stronger – its Elo is your rating."),
                          (lambda p: tour_icon(p, Pal.menu_purple_dim, "♛"), "Middlegame & Endgame Training",
                           "Start right in the middle or at the end of a game. Unlocked after your first full game against the trainer."),
                          (lambda p: tour_icon(p, Pal.menu_brown, "▤"), "Saved Games",
                           "Save any game with the Save button and watch it again later, move by move."),
                      ], None),
                      self._list_page("The round buttons at the top", [
                          (lambda p: RoundBadge(gfx.paint_learn, p), "Learn Chess",
                           "How every piece moves, special rules like en passant and castling – with exercises."),
                          (lambda p: RoundBadge(gfx.paint_language, p), "Language",
                           "Change the language of the game at any time."),
                          (lambda p: RoundBadge(gfx.paint_brilliant, p), "Brilliant moves",
                           "Find out what a brilliant move (!!) is and when you get one."),
                          (lambda p: RoundBadge(gfx.paint_design, p), "Design",
                           "Change the board and the pieces – or upload your own pictures."),
                          (lambda p: RoundBadge(gfx.paint_gear, p), "Settings",
                           "Sounds, dark or light mode and the colors of the buttons."),
                          (lambda p: RoundBadge(gfx.paint_stats, p), "Stats",
                           "Your rating, your wins and losses and your brilliant moves."),
                          (lambda p: RoundBadge(gfx.paint_fullscreen, p), "Fullscreen",
                           "Play in fullscreen – also with the F11 key. Esc leaves fullscreen."),
                      ], "During a game you can also save it, take back moves and look at earlier moves."),
                      self._ready_page()]
        self.btn_back = self.button("◀  Back", Pal.btn, 36, H - 70, 150, 46)
        self.btn_back.clicked.connect(lambda: self.go(self.page - 1))
        self.btn_next = self.button("Continue  ▶", Pal.green, W - 36 - 190, H - 70, 190, 46)
        self.btn_next.setDefault(True)
        self.btn_next.clicked.connect(lambda: self.accept() if self.page == len(self.pages) - 1 else self.go(self.page + 1))

        def paint_dots(g, _r):
            n = len(self.pages)
            for i in range(n):
                g.setPen(Qt.NoPen)
                g.setBrush(Pal.text if i == self.page else Pal.text_faint)
                g.drawEllipse(QRectF(60 - n * 12 + i * 24 + 6, 5, 11, 11))
        self.dots = PaintBox(self, paint_dots, QRect(W // 2 - 60, H - 56, 120, 20))
        self.go(0)

    def go(self, p: int) -> None:
        self.page = max(0, min(len(self.pages) - 1, p))
        for i, pg in enumerate(self.pages):
            pg.setVisible(i == self.page)
        self.btn_back.setVisible(self.page > 0)
        set_text(self.btn_next, "Let's play!" if self.page == len(self.pages) - 1 else "Continue  ▶")
        self.dots.update()

    def _new_page(self) -> QWidget:
        p = QWidget(self)
        p.setGeometry(0, 0, W, H - 86)
        return p

    def _welcome_page(self) -> QWidget:
        p = self._new_page()
        icon = gfx.icon_image(150)
        PaintBox(p, lambda g, r: g.drawImage(r, icon), QRect((W - 150) // 2, 70, 150, 150))
        center = Qt.AlignHCenter | Qt.AlignVCenter
        make_label(p, "Welcome to Chess Offline", 0, 250, W, 70, 30, True, color=Pal.text, align=center)
        make_label(p, "Play chess on your computer – no internet, no account, no ads.", 40, 330, W - 80, 34, 14,
                   color=Pal.text_soft, align=center)
        make_label(p, "Click Continue for a short tour: it shows you everything the game can do.", 40, 380, W - 80, 60,
                   12, color=Pal.text_dim, align=Qt.AlignHCenter | Qt.AlignTop)
        make_label(p, "Free and open source – the whole code is on GitHub.", 40, 440, W - 80, 28, 11.5, True,
                   color=Pal.accent_green, align=center)
        self._credits(p, 476)
        return p

    def _credits(self, p: QWidget, y: int) -> None:
        """ "Created by @MiuIglu", made with Claude, and the GitHub link."""
        center = Qt.AlignHCenter | Qt.AlignVCenter
        make_label(p, "Created by @MiuIglu", 40, y, W - 80, 30, 13, True, color=Pal.text, align=center)
        make_label(p, "Made with the help of Claude (AI by Anthropic)", 40, y + 30, W - 80, 26, 10.5,
                   color=Pal.text_dim, align=center)
        _link(p, y + 60, 11.5)

    def _list_page(self, title: str, rows, footer) -> QWidget:
        p = self._new_page()
        make_label(p, title, 36, 22, W - 72, 50, 22, True, color=Pal.text, align=Qt.AlignLeft | Qt.AlignVCenter)
        y = 88
        step = min(76, (H - 86 - y - (40 if footer else 0)) // len(rows))
        for make_icon, head, text in rows:
            icon = make_icon(p)
            icon.move(40, y + 4)
            icon.setCursor(Qt.ArrowCursor)
            icon.setEnabled(False)   # only a picture here, not a button
            make_label(p, head, 104, y, W - 150, 26, 13, True, color=Pal.text)
            make_label(p, text, 104, y + 27, W - 150, 44, 10.5, color=Pal.text_soft)
            y += step
        if footer:
            make_label(p, footer, 40, y + 4, W - 80, 30, 11, italic=True, color=Pal.text_dim)
        return p

    def _ready_page(self) -> QWidget:
        p = self._new_page()
        make_label(p, "Ready to play?", 0, 60, W, 60, 28, True, color=Pal.text, align=Qt.AlignCenter)
        make_label(p, "New to chess? No problem: learn how every piece moves and try it out with exercises.",
                   80, 140, W - 160, 60, 13, color=Pal.text_soft, align=Qt.AlignHCenter | Qt.AlignTop)
        learn = FlatButton("♞  I don't know how to play chess", C(214, 128, 30), p)
        learn.set_colors(C(214, 128, 30), C(255, 255, 255))
        learn.setFont(gfx.font(14, True))
        learn.setGeometry((W - 460) // 2, 220, 460, 64)
        learn.clicked.connect(self._learn)
        self.learn_button = learn
        make_label(p, "You can open this any time with the round knight button at the top right.",
                   80, 300, W - 160, 50, 11, color=Pal.text_dim, align=Qt.AlignHCenter | Qt.AlignTop)
        make_label(p, "Source code, updates and help on GitHub:", 80, 390, W - 160, 28, 11, color=Pal.text_dim,
                   align=Qt.AlignHCenter | Qt.AlignTop)
        _link(p, 420, 12)
        return p

    def _learn(self) -> None:
        from . import learn
        learn.LearnForm(self).exec()
