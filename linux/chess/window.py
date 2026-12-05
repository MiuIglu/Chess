"""Main window: start menu, game screen and saved-games list. Port of src/MainForm.cs."""
from __future__ import annotations

import datetime as dt
import math
import os
import random
import threading
import time
from typing import Callable, Dict, List, Optional

from PySide6.QtCore import QObject, QPointF, QRect, QRectF, Qt, QTimer, Signal
from PySide6.QtGui import QBrush, QColor, QIcon, QKeySequence, QPainter, QPainterPath, QPen, QPixmap, QRadialGradient
from PySide6.QtWidgets import (QAbstractItemView, QGridLayout, QHeaderView, QLabel, QMainWindow, QStackedWidget,
                               QTreeWidget, QTreeWidgetItem, QVBoxLayout, QWidget)

from . import (brilliance, custom_art, dialogs, engine, games, gfx, lang, msg, openings, rules, sounds, stats,
               stockfish, theme, trainer, training)
from .lang import t
from .rules import GameResult, Move, Position
from .theme import BRILLIANT, C, Pal
from .widgets import FlatButton, RoundBadge, css, retranslate_all, set_enabled, set_text, set_tip

FRIEND, COMPUTER, TRAINER, REPLAY = "friend", "computer", "trainer", "replay"
OPENING_PHASE_PLIES = 24     # first 12 moves each: stay true to the opening
OPENING_BLUNDER_CP = 250     # only skip an opening move if it simply loses material


def san(p: Position, m: Move) -> str:
    """Short algebraic notation, e.g. Nf3, exd5, O-O, e8=Q+."""
    v = abs(p.b[m.frm])
    if v == rules.K and abs(m.to - m.frm) == 2:
        s = "O-O" if m.to > m.frm else "O-O-O"
    else:
        to = stockfish.square_name(m.to)
        capture = p.b[m.to] != 0 or (v == rules.P and m.to == p.ep)
        if v == rules.P:
            s = (stockfish.square_name(m.frm)[0] + "x" if capture else "") + to
            if m.promo:
                s += "=" + " PNBRQK"[m.promo]
        else:
            s = " PNBRQK"[v]
            others = [o for o in rules.legal_moves(p)
                      if o.to == m.to and o.frm != m.frm and abs(p.b[o.frm]) == v]
            if others:
                f = stockfish.square_name(m.frm)
                if all(o.frm % 8 != m.frm % 8 for o in others):
                    s += f[0]
                elif all(o.frm // 8 != m.frm // 8 for o in others):
                    s += f[1]
                else:
                    s += f
            s += ("x" if capture else "") + to
    n = rules.apply(p, m)
    if rules.in_check(n):
        s += "#" if not rules.legal_moves(n) else "+"
    return s


def computer_win_bonus(computer_elo: int, rating: int) -> int:
    return dialogs.computer_win_bonus(computer_elo, rating)


def opening_style_move(op: openings.Opening, snap: list, at: int, stop: Callable[[], bool]) -> Move:
    """Out of book in the opening: a typical move of the opening unless it throws away material."""
    plan = op.plan_moves(snap[at])
    if stockfish.available():
        try:
            best = stockfish.evaluate(snap, at, None, 10)
            for m in plan[:8]:
                if stockfish.evaluate(snap, at, [m], 10) >= best - OPENING_BLUNDER_CP:
                    return m
            return stockfish.best_move(snap, at, 3200, 600)
        except Exception:
            pass
    best = engine.analyze(snap[at], None, 2)
    for m in plan:
        if engine.analyze(snap[at], m, 2) >= best - OPENING_BLUNDER_CP:
            return m
    return engine.best_move(snap[at], 1400, stop, random.Random())


def move_sound(before: Position, after: Position) -> None:
    """Check chime has priority over the capture sound."""
    if rules.in_check(after):
        sounds.check()
        return
    b = sum(before.captured_by_white[k] + before.captured_by_black[k] for k in range(1, 6))
    a = sum(after.captured_by_white[k] + after.captured_by_black[k] for k in range(1, 6))
    if a > b:
        sounds.capture()


class Invoker(QObject):
    """Runs a function on the GUI thread (BeginInvoke in the Windows version)."""
    call = Signal(object)

    def __init__(self):
        super().__init__()
        self.call.connect(lambda fn: fn())


def run_in_background(work: Callable[[], None]) -> threading.Thread:
    th = threading.Thread(target=work, daemon=True)
    th.start()
    return th


class Canvas(QWidget):
    """Widget painted by a callback with mouse callbacks (BoardView in the Windows version)."""

    def __init__(self, paint, parent=None):
        super().__init__(parent)
        self.paint = paint
        self.on_down = self.on_move = self.on_up = None
        self.setMouseTracking(True)

    def paintEvent(self, _e) -> None:
        g = QPainter(self)
        g.setRenderHint(QPainter.Antialiasing)
        g.setRenderHint(QPainter.TextAntialiasing)
        g.fillRect(self.rect(), Pal.background)
        self.paint(g)
        g.end()

    def mousePressEvent(self, e) -> None:
        if self.on_down:
            self.on_down(e)

    def mouseMoveEvent(self, e) -> None:
        if self.on_move:
            self.on_move(e)

    def mouseReleaseEvent(self, e) -> None:
        if self.on_up:
            self.on_up(e)


class MainWindow(QMainWindow):
    last_elo, last_color = 1200, 0
    last_opening: Optional[openings.Opening] = None

    def __init__(self):
        super().__init__()
        self.inv = Invoker()
        self.setWindowTitle("Chess")
        self.resize(700, 900)
        self.setMinimumSize(540, 680)
        self.setWindowIcon(QIcon(QPixmap.fromImage(gfx.icon_image(64))))
        self.setFont(gfx.font(11))

        # game state
        self.history: List[Position] = [Position.start()]
        self.idx = 0
        self.view_idx = 0
        self.mode = FRIEND
        self.human_white = True
        self.flipped = False
        self.elo = 1200
        self.search_gen = 0
        self.thinking = False
        self.rnd = random.Random()
        self.current_save: Optional[games.SavedGame] = None
        self.dirty = False
        self.replay_game: Optional[games.SavedGame] = None
        self.flash: Optional[str] = None
        self.flash_color = Pal.text
        self.trainer: Optional[trainer.TrainerProfile] = None
        self.trainer_scored = False
        self.stats_scored = False
        self.kept_elo = 0
        self.assisted = False
        self.opening: Optional[openings.Opening] = None
        self.in_book = False
        self.hint_for: Optional[Position] = None
        self.hint_move: Optional[Move] = None
        self.hint_running = False
        self.eval_cache: Dict[int, tuple] = {}   # id(position) -> (position, score from White's view)
        self.eval_gen = 0
        self.eval_running = False
        self.trainer_kind = training.FULL_GAME
        self.generating = False
        self.endgame_prompt_shown = False
        self.training_finished = False
        self.selected = -1
        self.sel_moves: List[Move] = []
        self.dragging = self.drag_moved = False
        self.drag_pt = self.down_pt = QPointF()
        self.fullscreen = False
        self.threads: List[threading.Thread] = []   # tests wait for these

        self.flash_timer = QTimer(self)
        self.flash_timer.setSingleShot(True)
        self.flash_timer.setInterval(3500)
        self.flash_timer.timeout.connect(self._flash_done)

        self.stack = QStackedWidget()
        self.setCentralWidget(self.stack)
        self._build_menu()
        self._build_game()
        self._build_list()
        lang.on_change(self._language_changed)
        self.apply_colors()
        self.show_menu()

    # ------------------------------------------------------------ building

    def _badges(self, parent, x0: int, y: int) -> None:
        """!! / design / settings / stats badges at the top left."""
        b = RoundBadge(gfx.paint_brilliant, parent, tip="Brilliant moves – what does !! mean?")
        b.move(x0, y)
        b.clicked.connect(lambda: dialogs.show_brilliant_info(self))
        d = RoundBadge(gfx.paint_design, parent, tip="Design – change the board and the pieces")
        d.move(x0 + 56, y)
        d.clicked.connect(self._design)
        s = RoundBadge(gfx.paint_gear, parent, tip="Settings")
        s.move(x0 + 112, y)
        s.clicked.connect(lambda: dialogs.show_settings(self) and self.apply_colors())
        st = RoundBadge(gfx.paint_stats, parent, tip="Stats")
        st.move(x0 + 168, y)
        st.clicked.connect(lambda: dialogs.show_stats(self, stats.current(), trainer.TrainerProfile.load().elo))

    def _design(self) -> None:
        if dialogs.show_design(self):
            self.view.update()
            self.caps.update()
            self.menu_panel.update()

    def _learn(self) -> None:
        from . import learn
        learn.LearnForm(self).exec()

    def _lang_badge(self, parent) -> RoundBadge:
        b = RoundBadge(gfx.paint_language, parent, tip="Language")
        b.clicked.connect(lambda: dialogs.choose_language(self, False))
        return b

    def _menu_button(self, text: str, back: QColor) -> FlatButton:
        b = FlatButton(text, back, self.menu_panel)
        b.setFont(gfx.font(16, True))
        b.resize(400, 70)
        return b

    def _bar_button(self, text: str) -> FlatButton:
        b = FlatButton(text, Pal.btn)
        b.setFont(gfx.font(10.5, True))
        b.setFocusPolicy(Qt.NoFocus)
        b.setMinimumHeight(30)
        return b

    def _build_menu(self) -> None:
        self.menu_icon = gfx.icon_image(128)
        self.menu_panel = Canvas(self._paint_menu)
        self.menu_icon_rect = QRect()
        self.menu_title_y = 0
        mb = self._menu_button
        self.btn_menu_friend = mb("Play a Friend  (1 vs 1)", Pal.green)
        self.btn_menu_cpu = mb("Play the Computer", Pal.menu_blue)
        self.btn_menu_openings = mb("Openings", Pal.menu_teal)
        self.btn_menu_trainer = mb("Personal Trainer", Pal.menu_purple)
        self.btn_menu_middle = mb("Middlegame\nTraining", Pal.menu_purple_dim)
        self.btn_menu_end = mb("Endgame\nTraining", Pal.menu_purple_dim)
        self.btn_menu_saved = mb("Saved Games", Pal.menu_brown)
        for b in (self.btn_menu_trainer, self.btn_menu_middle, self.btn_menu_end):
            b.setFont(gfx.font(12.5, True))
        self.btn_menu_trainer.clicked.connect(lambda: self.start_trainer(training.FULL_GAME))
        self.btn_menu_middle.clicked.connect(lambda: self.start_trainer(training.MIDDLEGAME))
        self.btn_menu_end.clicked.connect(lambda: self.start_trainer(training.ENDGAME))
        self.btn_menu_friend.clicked.connect(self.start_friend)
        self.btn_menu_cpu.clicked.connect(self.start_computer)
        self.btn_menu_openings.clicked.connect(self.start_openings)
        self.btn_menu_saved.clicked.connect(self.show_saved_list)
        self._badges(self.menu_panel, 14, 12)
        self.learn_menu = RoundBadge(gfx.paint_learn, self.menu_panel,
                                     tip="Learn Chess – how the pieces move, rules and exercises")
        self.learn_menu.clicked.connect(self._learn)
        self.lang_menu = self._lang_badge(self.menu_panel)
        self.full_menu = RoundBadge(gfx.paint_fullscreen, self.menu_panel, tip="Fullscreen on / off (F11)")
        self.full_menu.clicked.connect(self.toggle_fullscreen)
        self.menu_panel.resizeEvent = lambda e: self.layout_menu()
        self.stack.addWidget(self.menu_panel)

    def _build_game(self) -> None:
        self.game_panel = QWidget()
        lay = QVBoxLayout(self.game_panel)
        lay.setContentsMargins(0, 0, 0, 0)
        lay.setSpacing(0)

        self.status = QLabel()
        self.status.setFixedHeight(56)
        self.status.setAlignment(Qt.AlignCenter)
        self.status.setFont(gfx.font(16, True))
        self.status.setContentsMargins(240, 0, 240, 0)   # keep the text clear of the round buttons
        self.status.setWordWrap(False)
        self._badges(self.status, 14, 5)
        self.mode_gear = RoundBadge(gfx.paint_gear, self.status, 40, "Settings for this mode (evaluation bar)")
        self.mode_gear.clicked.connect(self._mode_settings)
        self.hint_lamp = RoundBadge(gfx.paint_lamp, self.status, 46, "Hint – show the best move (Play the Computer only)")
        self.hint_lamp.clicked.connect(self.request_hint)
        self.learn_game = RoundBadge(gfx.paint_learn, self.status, tip="Learn Chess – how the pieces move, rules and exercises")
        self.learn_game.clicked.connect(self._learn)
        self.lang_game = self._lang_badge(self.status)

        def status_resize(_e):
            w = self.status.width()
            self.learn_game.move(w - 154, 5)
            self.lang_game.move(w - 204, 5)
            self.mode_gear.move(w - 54, 8)
            self.hint_lamp.move(w - 102, 8)
        self.status.resizeEvent = status_resize

        self.caps = Canvas(self._paint_captures)
        self.caps.setFixedHeight(80)
        self.view = Canvas(self._paint_board)
        self.view.on_down, self.view.on_move, self.view.on_up = self._mouse_down, self._mouse_move, self._mouse_up

        self.bar = QWidget()
        self.bar.setFixedHeight(124)
        self.bar_grid = QGridLayout(self.bar)
        self.bar_grid.setContentsMargins(15, 10, 15, 14)
        self.bar_grid.setHorizontalSpacing(10)
        self.bar_grid.setVerticalSpacing(8)
        for i in range(4):
            self.bar_grid.setColumnStretch(i, 1)
        bb = self._bar_button
        self.btn_view_back = bb("◀  Review")
        self.btn_live = bb("Current")
        self.btn_view_fwd = bb("Review  ▶")
        self.btn_save = bb("Save")
        self.btn_back = bb("↶  Undo")
        self.btn_fwd = bb("Redo  ↷")
        self.btn_new = bb("New Game")
        self.btn_menu = bb("Menu")
        self.btn_first = bb("|◀  Start")
        self.btn_last = bb("End  ▶|")
        self.btn_to_list = bb("Back to List")
        self.btn_view_back.clicked.connect(lambda: self.view_to(self.view_idx - 1))
        self.btn_view_fwd.clicked.connect(lambda: self.view_to(self.view_idx + 1))
        self.btn_live.clicked.connect(lambda: self.view_to(self.idx))
        self.btn_first.clicked.connect(lambda: self.view_to(0))
        self.btn_last.clicked.connect(lambda: self.view_to(self.idx))
        self.btn_save.clicked.connect(self.save_game)
        self.btn_back.clicked.connect(self.undo)
        self.btn_fwd.clicked.connect(self.redo)
        self.btn_new.clicked.connect(self.ask_new_game)
        self.btn_menu.clicked.connect(self._menu_clicked)
        self.btn_to_list.clicked.connect(self.show_saved_list)

        lay.addWidget(self.status)
        lay.addWidget(self.caps)
        lay.addWidget(self.view, 1)
        lay.addWidget(self.bar)
        self.stack.addWidget(self.game_panel)

    def _build_list(self) -> None:
        self.list_panel = QWidget()
        lay = QVBoxLayout(self.list_panel)
        lay.setContentsMargins(0, 0, 0, 0)
        lay.setSpacing(0)
        self.list_title = QLabel()
        set_text(self.list_title, "Saved Games")
        self.list_title.setFixedHeight(70)
        self.list_title.setAlignment(Qt.AlignCenter)
        self.list_title.setFont(gfx.font(20, True))
        holder = QWidget()
        hl = QVBoxLayout(holder)
        hl.setContentsMargins(16, 0, 16, 0)
        self.list = QTreeWidget()
        self.list.setRootIsDecorated(False)
        self.list.setSelectionMode(QAbstractItemView.SingleSelection)
        self.list.setFont(gfx.font(11))
        self.list.setColumnCount(5)
        self.list_columns = ("Name", "Opponent", "Date", "Moves", "Result")
        for i, wdt in enumerate((190, 140, 125, 60, 140)):
            self.list.setColumnWidth(i, wdt)
        self.list.header().setSectionsClickable(False)
        self.list.itemDoubleClicked.connect(lambda *_: self.open_selected())
        self.list.itemSelectionChanged.connect(self.update_list_buttons)
        self.list.keyPressEvent = self._list_key
        self.list_empty = QLabel()
        set_text(self.list_empty, "No saved games yet.\n\nStart a game and click \"Save\".")
        self.list_empty.setAlignment(Qt.AlignCenter)
        self.list_empty.setFont(gfx.font(13))
        hl.addWidget(self.list)
        hl.addWidget(self.list_empty)
        list_bar = QWidget()
        list_bar.setFixedHeight(72)
        gl = QGridLayout(list_bar)
        gl.setContentsMargins(15, 14, 15, 14)
        gl.setHorizontalSpacing(10)
        self.btn_open = self._bar_button("Open  ▶")
        self.btn_delete = self._bar_button("Delete")
        self.btn_list_menu = self._bar_button("Menu")
        self.btn_open.clicked.connect(self.open_selected)
        self.btn_delete.clicked.connect(self.delete_selected)
        self.btn_list_menu.clicked.connect(self.show_menu)
        for i, b in enumerate((self.btn_open, self.btn_delete, self.btn_list_menu)):
            gl.addWidget(b, 0, i)
            gl.setColumnStretch(i, 1)
        lay.addWidget(self.list_title)
        lay.addWidget(holder, 1)
        lay.addWidget(list_bar)
        self.stack.addWidget(self.list_panel)

    def _list_key(self, e) -> None:
        if e.key() in (Qt.Key_Return, Qt.Key_Enter):
            self.open_selected()
        elif e.key() == Qt.Key_Delete:
            self.delete_selected()
        else:
            QTreeWidget.keyPressEvent(self.list, e)

    # ------------------------------------------------------------ colors and language

    def apply_colors(self) -> None:
        """Re-colors the whole window after switching dark / light mode or the colors."""
        for w in (self.stack, self.game_panel, self.list_panel, self.bar):
            w.setObjectName("bg")
        self.setStyleSheet(f"QMainWindow, QWidget#bg {{background:{css(Pal.background)};}}")
        self.list_title.setStyleSheet(f"color:{css(Pal.text)};background:transparent;")
        self.list_empty.setStyleSheet(f"color:{css(Pal.text_dim)};background:transparent;")
        self.list.setStyleSheet(
            f"QTreeWidget{{background:{css(Pal.panel)};color:{css(Pal.text)};border:none;}}"
            f"QTreeWidget::item:selected{{background:{css(Pal.view)};color:{css(Pal.text_on(Pal.view))};}}"
            f"QHeaderView::section{{background:{css(Pal.btn)};color:{css(Pal.text)};border:none;padding:4px;}}")
        self.btn_menu_friend.set_colors(Pal.green)
        self.btn_menu_cpu.set_colors(Pal.menu_blue)
        self.btn_menu_openings.set_colors(Pal.menu_teal)
        self.btn_menu_trainer.set_colors(Pal.menu_purple)
        self.btn_menu_saved.set_colors(Pal.menu_brown)
        for b in (self.btn_list_menu,):
            b.set_colors(Pal.btn)
        self.update_list_buttons()
        self.refresh_ui(False)
        self.show_menu_colors()
        for w in self.findChildren(QWidget):
            w.update()

    def _language_changed(self) -> None:
        self.list.setHeaderLabels([t(c) for c in self.list_columns])
        self.update_title()
        self.show_menu_colors()
        if self.stack.currentWidget() is self.game_panel:
            self.refresh_ui(False)
        for w in (self.menu_panel, self.view, self.caps):
            w.update()

    # ------------------------------------------------------------ fullscreen

    def toggle_fullscreen(self) -> None:
        if not self.fullscreen:
            self._state_before = self.windowState()
            self.showFullScreen()
            self.fullscreen = True
        else:
            self.showNormal()
            if self._state_before & Qt.WindowMaximized:
                self.showMaximized()
            self.fullscreen = False
        self.full_menu.is_full = self.fullscreen
        self.full_menu.update()

    # ------------------------------------------------------------ screens

    def show_screen(self, screen: QWidget) -> None:
        self.flash = None
        self.flash_timer.stop()
        self.stack.setCurrentWidget(screen)
        self.update_title()

    @property
    def game_visible(self) -> bool:
        return self.stack.currentWidget() is self.game_panel

    @property
    def trainer_title(self) -> str:
        return {training.MIDDLEGAME: "Middlegame Training", training.ENDGAME: "Endgame Training"}.get(
            self.trainer_kind, "Personal Trainer")

    def update_title(self) -> None:
        if not self.game_visible:
            title = t("Chess")
        elif self.mode == FRIEND:
            title = t("Chess – playing a friend")
        elif self.mode == COMPUTER and self.opening is not None:
            title = t("Chess") + " – " + self.opening.name + f" ({self.elo} Elo)"
        elif self.mode == COMPUTER:
            title = t(f"Chess – playing the computer ({self.elo} Elo)")
        elif self.mode == TRAINER:
            title = t("Chess") + " – " + t(self.trainer_title) + f" ({self.elo} Elo)"
        else:
            title = t("Chess") + " – " + (self.replay_game.name if self.replay_game else t("replay"))
        self.setWindowTitle(title)

    def show_menu(self) -> None:
        self.show_menu_colors()
        self.show_screen(self.menu_panel)
        self.layout_menu()

    def _menu_clicked(self) -> None:
        if self.confirm_leave():
            self.cancel_thinking()
            self.show_menu()

    @staticmethod
    def training_unlocked(p: trainer.TrainerProfile) -> bool:
        return p.games >= 1

    def show_menu_colors(self) -> None:
        """Trainer button text and the locked / unlocked look of the training buttons."""
        profile = trainer.TrainerProfile.load()
        self.btn_menu_trainer.setProperty("tr_key", None)
        self.btn_menu_trainer.setText(t("Personal Trainer") + "\n" + f"{profile.elo} Elo")
        unlocked = self.training_unlocked(profile)
        set_text(self.btn_menu_middle, "Middlegame\nTraining" if unlocked else "Middlegame\n(locked)")
        set_text(self.btn_menu_end, "Endgame\nTraining" if unlocked else "Endgame\n(locked)")
        c = Pal.menu_purple if unlocked else Pal.locked
        for b in (self.btn_menu_middle, self.btn_menu_end):
            b.set_colors(c, Pal.text_on(c) if unlocked else Pal.locked_text)
            b.setToolTip("" if unlocked else t("Finish one game against your Personal Trainer to unlock"))

    def layout_menu(self) -> None:
        w, h = self.menu_panel.width(), self.menu_panel.height()
        bw, gap, small = min(560, w - 40), 18, 10
        bh = max(56, min(86, (h - 266 - 20 - 4 * gap) // 5))
        block = 120 + 16 + 56 + 34 + 40 + 5 * bh + 4 * gap
        top = max(10, (h - block) // 2)
        self.menu_icon_rect = QRect((w - 120) // 2, top, 120, 120)
        self.menu_title_y = top + 136
        y = self.menu_title_y + 56 + 34 + 40
        x0 = (w - bw) // 2
        for b in (self.btn_menu_friend, self.btn_menu_cpu, self.btn_menu_openings):
            b.setGeometry(x0, y, bw, bh)
            y += bh + gap
        third = (bw - 2 * small) // 3
        self.btn_menu_middle.setGeometry(x0, y, third, bh)
        self.btn_menu_trainer.setGeometry(x0 + third + small, y, bw - 2 * third - 2 * small, bh)
        self.btn_menu_end.setGeometry(x0 + bw - third, y, third, bh)
        y += bh + gap
        self.btn_menu_saved.setGeometry(x0, y, bw, bh)
        self.learn_menu.move(w - 60, 12)
        self.lang_menu.move(w - 116, 12)
        self.full_menu.move(w - 172, 12)
        self.menu_panel.update()

    def _paint_menu(self, g: QPainter) -> None:
        g.setRenderHint(QPainter.SmoothPixmapTransform)
        g.drawImage(self.menu_icon_rect, self.menu_icon)
        w = self.menu_panel.width()
        g.setPen(Pal.text)
        g.setFont(gfx.font(34, True))
        g.drawText(QRectF(0, self.menu_title_y, w, 60), Qt.AlignHCenter | Qt.AlignTop, t("Chess"))
        g.setPen(Pal.text_dim)
        g.setFont(gfx.font(13))
        g.drawText(QRectF(0, self.menu_title_y + 60, w, 30), Qt.AlignHCenter | Qt.AlignTop,
                   t("Choose how you want to play"))

    # ------------------------------------------------------------ starting games

    def start_friend(self) -> None:
        self.mode = FRIEND
        self.opening = None
        self.flipped = False
        self.human_white = True
        self.new_game()
        self.setup_bar()
        self.show_screen(self.game_panel)
        self.refresh_ui(False)

    def start_computer(self) -> None:
        r = dialogs.ask_computer_setup(self, MainWindow.last_elo, MainWindow.last_color)
        if r is None:
            return
        e, c = r
        self.opening = None
        MainWindow.last_elo, MainWindow.last_color = e, c
        self.elo = e
        self.human_white = c == 0 or (c == 2 and self.rnd.randrange(2) == 0)
        self.flipped = not self.human_white
        self.mode = COMPUTER
        self.new_game()
        self.setup_bar()
        self.show_screen(self.game_panel)
        self.refresh_ui(False)
        self.maybe_computer_move()

    def start_openings(self) -> None:
        op = dialogs.ask_opening(self, MainWindow.last_opening)
        if op is None:
            return
        MainWindow.last_opening = self.opening = op
        self.in_book = False
        self.elo = trainer.TrainerProfile.load().elo
        self.human_white = not op.computer_white
        self.flipped = not self.human_white
        self.mode = COMPUTER
        self.new_game()
        self.setup_bar()
        self.show_screen(self.game_panel)
        if self.human_white:
            side = lang.f("you play White, start with {0}", op.your_first_move) if op.your_first_move else t("you play White")
        else:
            side = t("you play Black")
        self.show_flash(op.name + " – " + side, Pal.menu_teal)
        self.maybe_computer_move()

    @property
    def is_cpu(self) -> bool:
        return self.mode in (COMPUTER, TRAINER)

    @property
    def cpu_name(self) -> str:
        return "trainer" if self.mode == TRAINER else "computer"

    def start_trainer(self, kind: str) -> None:
        profile = trainer.TrainerProfile.load()
        if kind != training.FULL_GAME and not self.training_unlocked(profile):
            msg.show(self, ("Middlegame" if kind == training.MIDDLEGAME else "Endgame") + " Training is locked.\n\n"
                     "Play at least one full game against your Personal Trainer first – "
                     "to the end (checkmate or a draw). Then Middlegame and Endgame Training are unlocked.",
                     "Locked", "ok", "info")
            return
        show = {training.FULL_GAME: profile.show_intro, training.MIDDLEGAME: profile.show_middle_intro}.get(
            kind, profile.show_end_intro)
        color = profile.color_choice
        if show:
            r = dialogs.show_trainer_intro(self, kind, profile.elo, color)
            if r is None:
                return
            color, dont = r
            if dont:
                if kind == training.FULL_GAME:
                    profile.show_intro = False
                elif kind == training.MIDDLEGAME:
                    profile.show_middle_intro = False
                else:
                    profile.show_end_intro = False
        else:
            r = dialogs.ask_trainer_color(self, color)
            if r is None:
                return
            color = r
        profile.color_choice = color
        profile.save()
        self.mode = TRAINER
        self.opening = None
        self.trainer_kind = kind
        self.setup_bar()
        self.show_screen(self.game_panel)
        self.new_trainer_game()

    def new_trainer_game(self) -> None:
        """Colors per the color choice; the trainer starts at its saved Elo. Middlegame / endgame
        training first creates a fresh random position in the background."""
        self.trainer = trainer.TrainerProfile.load()
        self.human_white = self.trainer.take_next_color(self.rnd)
        self.trainer.save()
        self.kept_elo = self.elo = self.trainer.elo
        self.flipped = not self.human_white
        you_play = t("You play " + ("White" if self.human_white else "Black") + f" – Trainer: {self.elo} Elo")
        self.new_game(None)
        if self.trainer_kind == training.FULL_GAME:
            self.show_flash(you_play, Pal.accent_purple)
            self.maybe_computer_move()
            return
        self.generating = True
        self.search_gen += 1
        gen, kind = self.search_gen, self.trainer_kind
        self.refresh_ui(False)

        def work():
            r = random.Random()
            try:
                pos = training.middlegame(r) if kind == training.MIDDLEGAME else training.endgame(r)
            except Exception:
                pos = None

            def done():
                if gen != self.search_gen or self.mode != TRAINER or self.trainer_kind != kind:
                    return
                self.generating = False
                self.new_game(pos)
                self.show_flash(you_play, Pal.accent_purple)
                self.maybe_computer_move()
            self.inv.call.emit(done)
        self.threads.append(run_in_background(work))

    @property
    def practice_training(self) -> bool:
        return self.mode == TRAINER and self.trainer_kind != training.FULL_GAME

    def change_trainer_elo(self, delta: int, final: bool = False) -> None:
        """The new Elo is only written to disk when a full game is finished (final)."""
        if self.trainer is None:
            return
        self.trainer.elo = trainer.clamp(self.trainer.elo + delta)
        self.save_trainer(final)
        self.elo = self.trainer.elo

    def save_trainer(self, final: bool = False) -> None:
        if final and not self.practice_training:
            self.trainer.save()
            return
        live = self.trainer.elo
        self.trainer.elo = self.kept_elo
        self.trainer.save()
        self.trainer.elo = live

    # ------------------------------------------------------------ saved games

    def show_saved_list(self) -> None:
        self.list.clear()
        self.list.setHeaderLabels([t(c) for c in self.list_columns])
        try:
            found = games.all_games()
        except Exception as ex:   # pragma: no cover
            msg.show(self, t("Could not load saved games:") + "\n" + str(ex), "Error")
            found = []
        for g in found:
            it = QTreeWidgetItem([g.name, g.opponent, g.date.strftime("%Y-%m-%d %H:%M"), str(len(g.moves)), t(g.result)])
            it.setTextAlignment(3, Qt.AlignRight | Qt.AlignVCenter)
            it.setData(0, Qt.UserRole, g)
            self.list.addTopLevelItem(it)
        self.list.setVisible(bool(found))
        self.list_empty.setVisible(not found)
        if found:
            self.list.setCurrentItem(self.list.topLevelItem(0))
        self.update_list_buttons()
        self.show_screen(self.list_panel)
        if found:
            self.list.setFocus()

    @property
    def selected_game(self) -> Optional[games.SavedGame]:
        items = self.list.selectedItems()
        return items[0].data(0, Qt.UserRole) if items else None

    def update_list_buttons(self) -> None:
        sel = self.selected_game is not None
        set_enabled(self.btn_open, sel, Pal.green, Pal.green_off)
        set_enabled(self.btn_delete, sel, Pal.danger, Pal.btn_off)

    def open_selected(self) -> None:
        g = self.selected_game
        if g is None:
            return
        self.mode = REPLAY
        self.replay_game = g
        self.flipped = g.black_at_bottom
        self.cancel_thinking()
        self.history = games.replay(g)
        self.idx = len(self.history) - 1
        self.view_idx = 0
        self.clear_selection()
        self.setup_bar()
        self.show_screen(self.game_panel)
        self.refresh_ui(False)

    def delete_selected(self) -> None:
        g = self.selected_game
        if g is None:
            return
        if msg.show(self, lang.f("Really delete \"{0}\"?\nThis cannot be undone.", g.name), "Delete game",
                    "yesno", "warning", 1) != "yes":
            return
        try:
            os.remove(g.file_path)
        except OSError as ex:
            msg.show(self, t("Could not delete the game:") + "\n" + str(ex), "Error")
        self.show_saved_list()

    def setup_bar(self) -> None:
        while self.bar_grid.count():
            self.bar_grid.takeAt(0).widget().hide()
        if self.mode == REPLAY:
            set_text(self.btn_view_back, "◀  Back")
            set_text(self.btn_view_fwd, "Next  ▶")
            cells = ((self.btn_first, 0, 0), (self.btn_view_back, 0, 1), (self.btn_view_fwd, 0, 2),
                     (self.btn_last, 0, 3), (self.btn_to_list, 1, 0), (self.btn_menu, 1, 3))
        else:
            set_text(self.btn_view_back, "◀  Review")
            set_text(self.btn_view_fwd, "Review  ▶")
            cells = ((self.btn_view_back, 0, 0), (self.btn_live, 0, 1), (self.btn_view_fwd, 0, 2), (self.btn_save, 0, 3),
                     (self.btn_back, 1, 0), (self.btn_fwd, 1, 1), (self.btn_new, 1, 2), (self.btn_menu, 1, 3))
        for b, r, c in cells:
            self.bar_grid.addWidget(b, r, c)
            b.show()

    # ------------------------------------------------------------ game flow

    def new_game(self, start: Optional[Position] = None) -> None:
        self.cancel_thinking()
        self.history = [start or Position.start()]
        self.idx = self.view_idx = 0
        self.dirty = False
        self.current_save = None
        self.trainer_scored = self.stats_scored = self.assisted = self.in_book = False
        self.eval_cache.clear()
        self.eval_gen += 1
        self.generating = False
        self.endgame_prompt_shown = self.training_finished = False
        self.hint_for = None
        self.clear_selection()
        self.refresh_ui(False)

    def result_at(self, i: int) -> GameResult:
        return rules.result_in_history(self.history, i)

    def check_middlegame_over(self) -> bool:
        """Middlegame training: once only a few pieces are left, ask whether to play on.
        True if the player chose to finish here."""
        if self.mode != TRAINER or self.trainer_kind != training.MIDDLEGAME:
            return False
        if self.endgame_prompt_shown or self.training_finished or self.generating:
            return False
        if self.result_at(self.idx) != GameResult.ONGOING or not training.is_endgame(self.history[self.idx]):
            return False
        self.endgame_prompt_shown = True
        self.view.repaint()
        r = msg.show(self, "You've reached the endgame – the middlegame training is complete!\n\n"
                           "Do you want to keep playing until the end?", "Middlegame complete", "yesno", "question")
        if r == "yes":
            return False
        self.finish_training()
        return True

    def finish_training(self) -> None:
        self.cancel_thinking()
        self.training_finished = True
        eval_text = ""
        if stockfish.available():
            try:
                s = stockfish.evaluate(self.history, self.idx, None, 12)
                you = s if self.history[self.idx].white_to_move == self.human_white else -s
                verdict = "you are better" if you > 60 else "the trainer is better" if you < -60 else "about equal"
                eval_text = "\n\n" + t("Final evaluation:") + " " + self.format_eval(you) + "  (" + t(verdict) + ")"
            except Exception:
                pass
        self.refresh_ui(False)
        msg.show(self, t("Training finished.") + eval_text + "\n\n" + lang.f("Trainer rating: {0} Elo", self.elo) +
                 "\n\n" + t("Click \"New Game\" for a fresh middlegame position."), "Middlegame training", "ok", "info")

    @staticmethod
    def format_eval(cp: int) -> str:
        if cp > 9000:
            return t("you have a forced mate")
        if cp < -9000:
            return t("the trainer has a forced mate")
        v = cp / 100.0
        return "0.0" if cp == 0 else f"{v:+.1f}"

    def ask_new_game(self) -> None:
        if not self.confirm_leave():
            return
        if self.mode == TRAINER:
            self.new_trainer_game()
            return
        self.new_game()
        self.maybe_computer_move()

    def confirm_leave(self) -> bool:
        """Offers to save before a game with unsaved moves is left or replaced."""
        if not self.game_visible or self.mode == REPLAY:
            return True
        if self.dirty and self.idx > 0:
            r = msg.show(self, "Do you want to save the game first?", "Save game", "yesnocancel", "question", 1)
            if r == "cancel":
                return False
            if r == "yes":
                return self.save_game()
        return True

    def result_text(self, i: int) -> str:
        p = self.history[i]
        res = self.result_at(i)
        if res == GameResult.CHECKMATE:
            return "Checkmate – " + ("Black" if p.white_to_move else "White") + " wins"
        return {GameResult.STALEMATE: "Draw – stalemate", GameResult.INSUFFICIENT_MATERIAL: "Draw – insufficient material",
                GameResult.FIFTY_MOVES: "Draw – 50-move rule", GameResult.REPETITION: "Draw – threefold repetition"}.get(
            res, "training finished" if self.training_finished and i == self.idx else "unfinished")

    def save_game(self) -> bool:
        if self.mode == REPLAY or self.idx == 0:
            return True
        date = dt.datetime.now().strftime("%Y-%m-%d %H:%M")
        if self.current_save is None:
            if self.mode == COMPUTER and self.opening is not None:
                suggestion = f"{self.opening.name} ({self.elo} Elo), {date}"
            elif self.mode == COMPUTER:
                suggestion = f"vs Computer ({self.elo} Elo), {date}"
            elif self.mode == TRAINER:
                suggestion = f"{self.trainer_title} vs Trainer ({self.elo} Elo), {date}"
            else:
                suggestion = f"Game from {date}"
            name = dialogs.ask_name(self, suggestion)
            if name is None:
                return False
            self.current_save = games.SavedGame()
            self.current_save.name = name
        s = self.current_save
        if self.is_cpu:
            s.opponent = ("Trainer " if self.mode == TRAINER else "Computer ") + str(self.elo) + \
                " (you: " + ("White" if self.human_white else "Black") + ")"
        else:
            s.opponent = "Friend"
        if self.practice_training:
            s.opponent = ("Middlegame: " if self.trainer_kind == training.MIDDLEGAME else "Endgame: ") + s.opponent
        s.black_at_bottom = self.flipped
        s.start_fen = None if rules.repetition_key(self.history[0]) == rules.repetition_key(Position.start()) \
            else self.history[0].to_fen()
        s.date = dt.datetime.now()
        s.moves = [Move(h.last_from, h.last_to, h.last_promo) for h in self.history[1:self.idx + 1]]
        s.result = self.result_text(self.idx)
        s.brilliant = [i for i in range(1, self.idx + 1) if self.history[i].brilliant]
        try:
            games.save(s)
        except OSError as ex:
            msg.show(self, t("Could not save the game:") + "\n" + str(ex), "Error", "ok", "error")
            return False
        self.dirty = False
        self.show_flash("Game saved ✓", Pal.accent_green)
        return True

    def show_flash(self, text: str, color: QColor) -> None:
        self.set_flash(text, color)
        self.refresh_ui(False)

    def set_flash(self, text: str, color: QColor) -> None:
        """Shows a message in the status line for a few seconds."""
        self.flash, self.flash_color = text, color
        self.flash_timer.start()

    def _flash_done(self) -> None:
        self.flash = None
        self.refresh_ui(False)

    def view_to(self, v: int) -> None:
        v = max(0, min(self.idx, v))
        if v == self.view_idx:
            return
        self.view_idx = v
        self.clear_selection()
        self.refresh_ui(False)

    def can_undo(self) -> bool:
        if self.mode in (REPLAY, TRAINER):   # no take-backs against the trainer
            return False
        if self.mode == FRIEND:
            return self.idx > 0
        return any(self.history[j].white_to_move == self.human_white for j in range(self.idx - 1, -1, -1))

    def undo(self) -> None:
        if not self.can_undo():
            return
        if self.mode == COMPUTER:
            self.assisted = True
        self.cancel_thinking()
        self.idx -= 1
        if self.mode == COMPUTER:
            while self.idx > 0 and self.history[self.idx].white_to_move != self.human_white:
                self.idx -= 1
        self.view_idx = self.idx
        self.dirty = True
        self.clear_selection()
        self.refresh_ui(False)
        self.maybe_computer_move()

    def redo(self) -> None:
        if self.mode in (REPLAY, TRAINER) or self.idx >= len(self.history) - 1:
            return
        self.cancel_thinking()
        self.idx += 1
        if self.mode == COMPUTER:
            while self.idx < len(self.history) - 1 and self.history[self.idx].white_to_move != self.human_white:
                self.idx += 1
        self.view_idx = self.idx
        self.dirty = True
        self.clear_selection()
        self.refresh_ui(False)
        self.maybe_computer_move()

    def clear_selection(self) -> None:
        self.selected = -1
        self.sel_moves = []
        self.dragging = False

    @property
    def cur(self) -> Position:
        return self.history[self.view_idx]

    @property
    def viewing(self) -> bool:
        return self.view_idx != self.idx

    @property
    def can_interact(self) -> bool:
        if self.mode == REPLAY or self.viewing or self.thinking or self.generating or self.training_finished:
            return False
        if self.is_cpu and self.cur.white_to_move != self.human_white:
            return False
        return self.result_at(self.view_idx) == GameResult.ONGOING

    def select(self, sq: int) -> None:
        self.selected = sq
        self.sel_moves = [m for m in rules.legal_moves(self.cur) if m.frm == sq]

    def is_target(self, sq: int) -> bool:
        return any(m.to == sq for m in self.sel_moves)

    def push(self, nxt: Position, follow: bool) -> None:
        move_sound(self.history[self.idx], nxt)
        del self.history[self.idx + 1:]
        self.history.append(nxt)
        self.idx += 1
        if follow:
            self.view_idx = self.idx
        self.dirty = True

    def make_move(self, to: int) -> None:
        cands = [m for m in self.sel_moves if m.to == to]
        if not cands:
            return
        mv = cands[0]
        if len(cands) > 1:
            self.dragging = False
            self.view.update()
            promo = dialogs.ask_promotion(self, self.cur.white_to_move)
            mv = next((m for m in cands if m.promo == promo), mv)
        self.push(rules.apply(self.cur, mv), True)
        self.clear_selection()
        self.check_brilliant(self.idx)
        self.refresh_ui(True)
        if self.check_middlegame_over():
            return
        self.maybe_computer_move()

    def play(self, mv: Move) -> None:
        """Plays a move as if the player had clicked it (used by tests)."""
        self.select(mv.frm)
        self.make_move(mv.to)

    def check_brilliant(self, i: int) -> None:
        """Checks a move you played in the background; marks it with !! if Stockfish rates it brilliant."""
        if not stockfish.available() or i < 1:
            return
        target = self.history[i]
        if brilliance.sacrifice_size(self.history[i - 1], target) < 200:
            return
        snap = self.history[:i + 1]

        def work():
            try:
                ok = brilliance.is_brilliant(snap, i)
            except Exception:
                ok = False
            if not ok:
                return

            def done():
                if i >= len(self.history) or self.history[i] is not target:
                    return
                target.brilliant = True
                if self.current_save is not None:
                    self.dirty = True
                if self.is_cpu:
                    st = stats.current()
                    st.brilliant += 1
                    st.save()
                self.set_flash("Brilliant move!!", BRILLIANT)
                self.refresh_ui(False)
            self.inv.call.emit(done)
        self.threads.append(run_in_background(work))

    # ------------------------------------------------------------ computer opponent

    def cancel_thinking(self) -> None:
        self.search_gen += 1
        self.thinking = False

    def maybe_computer_move(self) -> None:
        if not self.is_cpu or self.thinking or self.generating or self.training_finished or not self.game_visible:
            return
        p = self.history[self.idx]
        if p.white_to_move == self.human_white or self.result_at(self.idx) != GameResult.ONGOING:
            return
        self.thinking = True
        self.search_gen += 1
        gen = self.search_gen
        snap = self.history[:self.idx + 1]
        at = self.idx
        e = self.elo
        book = None
        if self.mode == COMPUTER and self.opening is not None:
            book = self.opening.book_move(snap[at], self.rnd)
            if book is not None:
                self.set_flash(self.opening.name + (" – " + book[1] if book[1] else ""), Pal.menu_teal)
            elif self.in_book:
                self.set_flash("Left the known lines – the computer keeps to the ideas of the opening"
                               if at < OPENING_PHASE_PLIES else "End of the known lines – the computer plays on by itself",
                               Pal.accent_orange)
            self.in_book = book is not None
        op = self.opening if self.mode == COMPUTER else None
        opening_phase = op is not None and book is None and at < OPENING_PHASE_PLIES
        judge = self.mode == TRAINER and at > 0 and snap[at - 1].white_to_move == self.human_white
        practice = self.practice_training
        self.refresh_ui(False)

        def work():
            start = time.monotonic()
            stop = lambda: gen != self.search_gen
            loss = -1
            elo = e
            if judge:
                try:
                    loss = trainer.move_loss(snap, at - 1)
                except Exception:
                    loss = -1
                if loss >= 0 and not practice:
                    elo = trainer.clamp(elo + trainer.delta_for_move(loss))
            try:
                if book is not None:
                    m = book[0]
                elif opening_phase:
                    m = opening_style_move(op, snap, at, stop)
                elif elo >= 1320 and stockfish.available():
                    m = stockfish.best_move(snap, at, elo, 1500 if elo >= 3200 else 800)
                else:
                    m = engine.best_move(snap[at], elo, stop, self.rnd)
            except Exception:
                m = engine.best_move(snap[at], 1400, stop, self.rnd)
            wait = 0.6 - (time.monotonic() - start)
            if wait > 0 and not os.environ.get("CHESS_FAST"):
                time.sleep(wait)
            self.inv.call.emit(lambda: self.on_computer_move(gen, at, m, loss))
        self.threads.append(run_in_background(work))

    def on_computer_move(self, gen: int, at: int, m: Optional[Move], loss: int) -> None:
        if gen != self.search_gen or at != self.idx or not self.is_cpu or self.training_finished:
            return
        self.thinking = False
        if loss >= 0 and self.practice_training:
            self.set_flash(t(trainer.quality_name(loss)), Pal.accent_green if loss <= 50 else Pal.accent_orange)
        elif loss >= 0 and self.mode == TRAINER:
            delta = trainer.delta_for_move(loss)
            self.change_trainer_elo(delta)
            self.set_flash(t(trainer.quality_name(loss)) + "   " + t("Trainer") + " " + ("+" if delta > 0 else "") +
                           f"{delta} → {self.elo} Elo", Pal.accent_green if delta > 0 else Pal.accent_orange)
        if m is None or m.frm < 0:
            self.refresh_ui(False)
            return
        nxt = rules.apply(self.history[self.idx], m)
        follow = self.view_idx == self.idx or rules.result(nxt) != GameResult.ONGOING
        self.push(nxt, follow)
        self.refresh_ui(follow)
        self.check_middlegame_over()

    # ------------------------------------------------------------ status and buttons

    def status_message(self):
        p = self.cur
        res = self.result_at(self.view_idx)
        col, blue = Pal.text, Pal.accent_blue
        if self.mode == REPLAY:
            text = lang.f("Move {0} of {1}", self.view_idx, self.idx)
            if self.view_idx == self.idx and res != GameResult.ONGOING:
                text += "  –  " + t(self.result_text(self.view_idx))
            col = blue
        else:
            human_to_move = p.white_to_move == self.human_white
            if res == GameResult.CHECKMATE:
                if self.is_cpu:
                    text = t("Checkmate! The " + self.cpu_name + " wins.") if human_to_move else t("Checkmate! You win!")
                else:
                    text = t("Checkmate! " + ("Black" if p.white_to_move else "White") + " wins.")
                col = Pal.accent_yellow
            elif res != GameResult.ONGOING:
                text = t(self.result_text(self.view_idx) + ".")
                col = blue
            else:
                if self.is_cpu:
                    text = t("Your move" if human_to_move else
                             ("Trainer" if self.mode == TRAINER else "Computer") + " is thinking …")
                else:
                    text = t(("White" if p.white_to_move else "Black") + " to move")
                if self.mode == TRAINER:
                    text += "   ·   " + lang.f("Trainer {0} Elo", self.elo)
                if rules.in_check(p):
                    text += " – " + t("Check!")
                    col = Pal.accent_red
            if self.training_finished and res == GameResult.ONGOING:
                text, col = t("Training finished – click New Game for a new position"), Pal.accent_purple
            if self.viewing:
                text, col = lang.f("Reviewing: move {0} of {1}", self.view_idx, self.idx), blue
        if self.flash is not None:
            text, col = t(self.flash), self.flash_color
        if self.generating:
            text = t("Setting up a new " + ("middlegame" if self.trainer_kind == training.MIDDLEGAME else "endgame") +
                     " position …")
            col = Pal.accent_purple
        return text, col

    def refresh_ui(self, announce: bool) -> None:
        if not self.history:
            return
        p = self.cur
        res = self.result_at(self.view_idx)
        text, col = self.status_message()
        self.status.setText(text)
        self.status.setStyleSheet(f"color:{css(col)};background:{css(Pal.background)};")
        set_enabled(self.btn_view_back, self.view_idx > 0, Pal.view, Pal.view_off)
        set_enabled(self.btn_view_fwd, self.view_idx < self.idx, Pal.view, Pal.view_off)
        set_enabled(self.btn_first, self.view_idx > 0, Pal.view, Pal.view_off)
        set_enabled(self.btn_last, self.view_idx < self.idx, Pal.view, Pal.view_off)
        set_enabled(self.btn_live, self.viewing, Pal.view, Pal.view_off)
        set_enabled(self.btn_back, self.can_undo(), Pal.btn, Pal.btn_off)
        set_enabled(self.btn_fwd, self.mode != REPLAY and self.idx < len(self.history) - 1, Pal.btn, Pal.btn_off)
        set_enabled(self.btn_save, self.mode != REPLAY and self.idx > 0, Pal.green, Pal.green_off)
        for b in (self.btn_new, self.btn_menu, self.btn_to_list):
            set_enabled(b, True, Pal.btn, Pal.btn_off)
        self.update_title()
        self.mode_gear.setVisible(self.mode_key is not None)
        self.hint_lamp.setVisible(self.hints_allowed)
        self.request_eval()
        self.view.update()
        self.caps.update()
        if announce and res != GameResult.ONGOING and self.mode != REPLAY:
            self._announce(p, res, text)

    def _announce(self, p: Position, res: GameResult, text: str) -> None:
        box = text
        elo_before = elo_after = 0
        reason = None
        you = (-1 if p.white_to_move == self.human_white else 1) if res == GameResult.CHECKMATE else 0
        if not self.stats_scored and self.is_cpu:
            self.stats_scored = True
            st = stats.current()
            if self.human_white:
                st.white_games += 1
            else:
                st.black_games += 1
            if self.mode == COMPUTER and self.opening is None:
                st.add_computer_game(self.elo, you)
                tp = trainer.TrainerProfile.load()
                bonus = computer_win_bonus(self.elo, tp.elo) if you > 0 else 0
                if bonus > 0 and self.assisted:
                    box += "\n\n" + t("No Elo bonus this time – you used a hint or took back a move.")
                elif bonus > 0:
                    before = tp.elo
                    tp.elo = trainer.clamp(tp.elo + bonus)
                    tp.save()
                    elo_before, elo_after = before, tp.elo
                    reason = t(f"You beat a computer {self.elo - before} Elo stronger than you!")
            elif self.mode == TRAINER and self.trainer_kind == training.FULL_GAME:
                if you > 0:
                    st.trainer_wins += 1
                elif you < 0:
                    st.trainer_losses += 1
            elif you > 0 and self.trainer_kind == training.MIDDLEGAME:
                st.middle_wins += 1
            elif you > 0 and self.trainer_kind == training.ENDGAME:
                st.end_wins += 1
            st.save()
        if self.mode == TRAINER and not self.trainer_scored and self.trainer is not None:
            self.trainer_scored = True
            before = self.trainer.elo
            head = t("Checkmate! You win!" if you > 0 else "Checkmate! The trainer wins." if you < 0
                     else self.result_text(self.view_idx) + ".")
            if self.practice_training:
                box = head + "\n\n" + lang.f("Your rating stays at {0} Elo – only full games against the Personal "
                                             "Trainer change it.", self.kept_elo)
            else:
                self.trainer.games += 1
                if you > 0:
                    self.trainer.wins += 1
                elif you < 0:
                    self.trainer.losses += 1
                else:
                    self.trainer.draws += 1
                self.change_trainer_elo(trainer.delta_for_result(you), True)
                moves, result = before - self.kept_elo, self.trainer.elo - before
                elo_before, elo_after = self.kept_elo, self.trainer.elo
                self.kept_elo = self.trainer.elo
                sign = lambda v: ("+" if v >= 0 else "−") + str(abs(v))
                reason = t("Your moves: " + sign(moves) + "   ·   " +
                           ("Win" if you > 0 else "Loss" if you < 0 else "Draw") + ": " + sign(result))
                box = head + "\n\n" + lang.f("Trainer rating: {0} → {1} Elo", before, self.trainer.elo) + "\n" + \
                    lang.f("Your record: {0} wins, {1} draws, {2} losses", self.trainer.wins, self.trainer.draws,
                           self.trainer.losses)
            self.update_title()
        self.view.repaint()
        msg.show(self, box, "Game over", "ok", "info")
        if reason is not None:
            dialogs.show_elo_change(self, elo_before, elo_after, reason)

    # ------------------------------------------------------------ keys and closing

    def keyPressEvent(self, e) -> None:
        k, mods = e.key(), e.modifiers()
        if k == Qt.Key_F11 or (k == Qt.Key_Escape and self.fullscreen and (not self.game_visible or self.view_idx == self.idx)):
            self.toggle_fullscreen()
            return
        if self.game_visible:
            ctrl = bool(mods & Qt.ControlModifier)
            if k == Qt.Key_Left:
                self.view_to(self.view_idx - 1)
            elif k == Qt.Key_Right:
                self.view_to(self.view_idx + 1)
            elif k == Qt.Key_Home:
                self.view_to(0)
            elif k in (Qt.Key_End, Qt.Key_Escape):
                self.view_to(self.idx)
            elif ctrl and k == Qt.Key_Z:
                self.undo()
            elif ctrl and k == Qt.Key_Y:
                self.redo()
            elif ctrl and k == Qt.Key_S:
                self.save_game()
            else:
                super().keyPressEvent(e)
            return
        super().keyPressEvent(e)

    def closeEvent(self, e) -> None:
        if self.game_visible and not self.confirm_leave():
            e.ignore()
            return
        self.cancel_thinking()
        stockfish.shutdown()
        e.accept()

    # ------------------------------------------------------------ hints and evaluation bar

    @property
    def hints_allowed(self) -> bool:
        return self.mode == COMPUTER and self.opening is None

    def request_hint(self) -> None:
        if not self.hints_allowed or self.hint_running or self.viewing or self.thinking:
            return
        if self.cur.white_to_move != self.human_white or self.result_at(self.idx) != GameResult.ONGOING:
            return
        if self.hint_for is self.cur:
            return
        self.hint_running = True
        self.show_flash("Looking for the best move …", Pal.accent_yellow)
        snap, at, target = self.history[:self.idx + 1], self.idx, self.history[self.idx]

        def work():
            try:
                m = stockfish.best_move(snap, at, 3200, 1000) if stockfish.available() else \
                    engine.best_move(snap[at], 3200, lambda: False, random.Random())
            except Exception:
                m = None

            def done():
                self.hint_running = False
                if m is None or self.idx >= len(self.history) or self.history[self.idx] is not target:
                    self.refresh_ui(False)
                    return
                self.hint_for, self.hint_move = target, m
                self.assisted = True
                self.show_flash(t("Hint:") + " " + stockfish.square_name(m.frm) + " → " + stockfish.square_name(m.to),
                                Pal.accent_yellow)
            self.inv.call.emit(done)
        self.threads.append(run_in_background(work))

    @property
    def mode_key(self) -> Optional[str]:
        if self.mode == FRIEND:
            return "Friend"
        if self.mode == COMPUTER:
            return "Openings" if self.opening is not None else "Computer"
        if self.mode == TRAINER:
            return {training.MIDDLEGAME: "Middlegame", training.ENDGAME: "Endgame"}.get(self.trainer_kind, "Trainer")
        return None

    @property
    def mode_title(self) -> str:
        return {"Friend": "Play a Friend", "Computer": "Play the Computer", "Openings": "Openings",
                "Trainer": "Personal Trainer", "Middlegame": "Middlegame Training",
                "Endgame": "Endgame Training"}.get(self.mode_key, "Game")

    def _mode_settings(self) -> None:
        if self.mode_key is not None and dialogs.show_mode_settings(self, self.mode_key, self.mode_title):
            self.request_eval()
            self.view.update()

    @property
    def eval_bar_on(self) -> bool:
        return self.game_visible and theme.eval_bar(self.mode_key) and not self.generating

    def _cached_eval(self, p: Position) -> Optional[int]:
        e = self.eval_cache.get(id(p))
        return e[1] if e is not None and e[0] is p else None

    def request_eval(self) -> None:
        """Evaluates the shown position in the background (once per position)."""
        if not self.eval_bar_on or not self.history or self.eval_running:
            return
        p = self.history[self.view_idx]
        if self._cached_eval(p) is not None or self.result_at(self.view_idx) != GameResult.ONGOING:
            return
        self.eval_running = True
        gen, snap, at = self.eval_gen, self.history[:self.view_idx + 1], self.view_idx

        def work():
            ok = True
            try:
                s = stockfish.evaluate(snap, at, None, 13) if stockfish.available() else engine.analyze(snap[at], None, 3)
            except Exception:
                s, ok = 0, False
            if not snap[at].white_to_move:
                s = -s

            def done():
                self.eval_running = False
                if ok and gen == self.eval_gen:
                    self.eval_cache[id(snap[at])] = (snap[at], s)
                self.view.update()
                self.request_eval()
            self.inv.call.emit(done)
        self.threads.append(run_in_background(work))

    # ------------------------------------------------------------ mouse

    def geometry_of_board(self):
        w, h = self.view.width(), self.view.height()
        bar = max(22, min(w, h) // 24) + 10 if self.eval_bar_on else 0
        sz = max(8, (min(w - bar, h) - 16) // 8)
        ox = (w - sz * 8 - bar) // 2 + bar
        oy = (h - sz * 8) // 2
        return sz, ox, oy

    def to_screen(self, sq: int):
        sr, sc = sq // 8, sq % 8
        return (7 - sr, 7 - sc) if self.flipped else (sr, sc)

    def square_rect(self, sq: int) -> QRectF:
        sz, ox, oy = self.geometry_of_board()
        sr, sc = self.to_screen(sq)
        return QRectF(ox + sc * sz, oy + sr * sz, sz, sz)

    def hit(self, pt: QPointF) -> int:
        sz, ox, oy = self.geometry_of_board()
        if pt.x() < ox or pt.y() < oy:
            return -1
        c, r = int((pt.x() - ox) // sz), int((pt.y() - oy) // sz)
        if c > 7 or r > 7:
            return -1
        if self.flipped:
            r, c = 7 - r, 7 - c
        return r * 8 + c

    def own_piece(self, sq: int) -> bool:
        if sq < 0 or not self.can_interact:
            return False
        v = self.cur.b[sq]
        return v > 0 if self.cur.white_to_move else v < 0

    def _mouse_down(self, e) -> None:
        if e.button() != Qt.LeftButton:
            self.clear_selection()
            self.view.update()
            return
        pt = e.position()
        sq = self.hit(pt)
        if self.selected >= 0 and self.is_target(sq):
            self.make_move(sq)
            return
        if self.own_piece(sq):
            self.select(sq)
            self.dragging, self.drag_moved = True, False
            self.down_pt = self.drag_pt = pt
        else:
            self.clear_selection()
        self.view.update()

    def _mouse_move(self, e) -> None:
        pt = e.position()
        sq = self.hit(pt)
        self.view.setCursor(Qt.PointingHandCursor if self.own_piece(sq) or self.is_target(sq) else Qt.ArrowCursor)
        if not self.dragging:
            return
        if abs(pt.x() - self.down_pt.x()) + abs(pt.y() - self.down_pt.y()) > 4:
            self.drag_moved = True
        self.drag_pt = pt
        self.view.update()

    def _mouse_up(self, e) -> None:
        if not self.dragging:
            return
        self.dragging = False
        sq = self.hit(e.position())
        if self.drag_moved and sq != self.selected:
            if self.is_target(sq):
                self.make_move(sq)
                return
            self.clear_selection()
        self.view.update()

    # ------------------------------------------------------------ drawing

    def _paint_captures(self, g: QPainter) -> None:
        if not self.history:
            return
        p = self.cur
        balance = rules.material_balance(p)
        row_h = self.caps.height() / 2
        w_name, b_name = t("White"), t("Black")
        if self.is_cpu:
            cpu = " (" + t("Trainer" if self.mode == TRAINER else "CPU") + ")"
            you = " (" + t("You") + ")"
            w_name += you if self.human_white else cpu
            b_name += cpu if self.human_white else you
        self._capture_row(g, w_name, b_name, p.captured_by_white, False, max(balance, 0), 0, row_h)
        self._capture_row(g, b_name, w_name, p.captured_by_black, True, max(-balance, 0), row_h, row_h)

    def _capture_row(self, g, name, other, captured, pieces_white, lead, y, h) -> None:
        sz, ox, oy = self.geometry_of_board()
        x = max(10, ox)
        f = gfx.pixel_font(h * 0.42, True)
        g.setFont(f)
        fm = g.fontMetrics()
        g.setPen(Pal.text_dim)
        g.drawText(QRectF(x, y, 1000, h), Qt.AlignLeft | Qt.AlignVCenter, name + ":")
        x += max(fm.horizontalAdvance(name + ":"), fm.horizontalAdvance(other + ":")) + 8
        ps = h * 0.9
        py = y + (h - ps) / 2
        items, cx = [], x + 6
        for k in (rules.Q, rules.R, rules.B, rules.N, rules.P):
            n = captured[k]
            if n == 0:
                continue
            for _ in range(n):
                items.append((cx, k))
                cx += ps * 0.5
            cx += ps * 0.3
        if items:
            right = items[-1][0] + ps + 6
            tray = QRectF(x, y + 3, right - x, h - 6)
            g.setPen(Qt.NoPen)
            g.setBrush(theme.board().light)
            rad = min(tray.height(), 14) / 2
            g.drawRoundedRect(tray, rad, rad)
            for ix, k in items:
                gfx.draw_piece(g, k if pieces_white else -k, QRectF(ix, py, ps, ps), True)
            x = right + 4
        else:
            g.setFont(gfx.pixel_font(h * 0.36, italic=True))
            g.setPen(Pal.text_faint)
            s = t("nothing captured yet")
            g.drawText(QRectF(x, y, 1000, h), Qt.AlignLeft | Qt.AlignVCenter, s)
            x += g.fontMetrics().horizontalAdvance(s)
        if lead > 0:
            g.setFont(gfx.pixel_font(h * 0.48, True))
            g.setPen(Pal.accent_green)
            g.drawText(QRectF(x + (4 if items else 10), y, 200, h), Qt.AlignLeft | Qt.AlignVCenter, f"+{lead}")

    def _draw_eval_bar(self, g: QPainter, sz: int, ox: int, oy: int) -> None:
        bw = max(22, min(self.view.width(), self.view.height()) // 24)
        r = QRectF(ox - bw - 10, oy, bw, sz * 8)
        res = self.result_at(self.view_idx)
        p = self.cur
        known = True
        s = self._cached_eval(p)
        if res == GameResult.CHECKMATE:
            white, label = (0.0, "0-1") if p.white_to_move else (1.0, "1-0")
        elif res != GameResult.ONGOING:
            white, label = 0.5, "½"
        elif s is not None:
            if abs(s) > 9000:
                white = 1.0 if s > 0 else 0.0
                label = "M" + str(10000 - abs(s))
            else:
                white = max(0.04, min(0.96, 1 / (1 + math.exp(-s / 250.0))))
                pawns = abs(s) / 100.0
                label = str(int(pawns)) if pawns >= 10 else f"{pawns:.1f}"
                if s != 0:
                    label = ("+" if s > 0 else "−") + label
        else:
            white, label, known = 0.5, "…", False
        wh = round(r.height() * white)
        top = QRectF(r.x(), r.y(), r.width(), r.height() - wh)
        bottom = QRectF(r.x(), r.bottom() - wh, r.width(), wh)
        if self.flipped:
            top = QRectF(r.x(), r.y(), r.width(), wh)
            bottom = QRectF(r.x(), r.y() + wh, r.width(), r.height() - wh)
        white_c, black_c = C(240, 240, 236), C(52, 52, 56)
        g.fillRect(top, white_c if self.flipped else black_c)
        g.fillRect(bottom, black_c if self.flipped else white_c)
        g.setPen(QPen(C(128, 128, 128, 110), 1))
        g.setBrush(Qt.NoBrush)
        g.drawRect(r)
        white_leads = white >= 0.5
        at_bottom = white_leads != self.flipped
        g.setFont(gfx.pixel_font(max(7.0, bw * 0.36), True))
        th = g.fontMetrics().height()
        g.setPen(white_c if known and not white_leads else black_c)
        ty = r.bottom() - th - 3 if at_bottom else r.y() + 3
        g.drawText(QRectF(r.x() - 6, ty, r.width() + 12, th), Qt.AlignHCenter | Qt.AlignTop, label)

    def _draw_hint(self, g: QPainter, sz: int, ox: int, oy: int) -> None:
        if self.hint_for is None or self.hint_for is not self.cur or self.view_idx != self.idx:
            return
        fr, fc = self.to_screen(self.hint_move.frm)
        tr, tc = self.to_screen(self.hint_move.to)
        for r, c in ((fr, fc), (tr, tc)):
            g.fillRect(QRectF(ox + c * sz, oy + r * sz, sz, sz), C(255, 200, 40, 110))
        a = QPointF(ox + fc * sz + sz / 2, oy + fr * sz + sz / 2)
        b = QPointF(ox + tc * sz + sz / 2, oy + tr * sz + sz / 2)
        width = max(3.0, sz * 0.14)
        color = C(240, 160, 20, 200)
        dx, dy = b.x() - a.x(), b.y() - a.y()
        ln = math.hypot(dx, dy) or 1
        ux, uy = dx / ln, dy / ln
        head = width * 3
        base = QPointF(b.x() - ux * head, b.y() - uy * head)
        g.setPen(QPen(color, width, Qt.SolidLine, Qt.RoundCap))
        g.drawLine(a, base)
        g.setPen(Qt.NoPen)
        g.setBrush(color)
        nx, ny = -uy * head / 2, ux * head / 2
        g.drawPolygon([b, QPointF(base.x() + nx, base.y() + ny), QPointF(base.x() - nx, base.y() - ny)])

    def _paint_board(self, g: QPainter) -> None:
        if not self.history:
            return
        sz, ox, oy = self.geometry_of_board()
        p = self.cur
        if self.eval_bar_on:
            self._draw_eval_bar(g, sz, ox, oy)
        check_sq = rules.king_square(p, p.white_to_move) if rules.in_check(p) else -1
        coord = gfx.pixel_font(max(7.0, sz / 6.5), True)
        bt = theme.board()
        for sq in range(64):
            r, c = sq // 8, sq % 8
            sr, sc = self.to_screen(sq)
            rc = QRectF(ox + sc * sz, oy + sr * sz, sz, sz)
            light = (r + c) % 2 == 0
            custom_art.fill_board_square(g, rc, light, sr, sc)
            if theme.highlight_last_move and sq == p.last_to:
                g.fillRect(rc, C(255, 235, 60, 120))
            if sq == self.selected:
                g.fillRect(rc, C(120, 200, 80, 150))
            if sq == check_sq:
                grad = QRadialGradient(rc.center(), sz * 0.65)
                grad.setColorAt(0, C(255, 0, 0, 230))
                grad.setColorAt(1, C(255, 0, 0, 0))
                g.fillRect(rc, QBrush(grad))
            g.setFont(coord)
            g.setPen(bt.dark if light else bt.light)
            if sc == 0:
                g.drawText(QRectF(rc.x() + 2, rc.y() + 1, sz, sz), Qt.AlignLeft | Qt.AlignTop, str(8 - r))
            if sr == 7:
                g.drawText(QRectF(rc.x(), rc.y(), sz - 2, sz - 1), Qt.AlignRight | Qt.AlignBottom, chr(ord("a") + c))
            if not (self.dragging and self.drag_moved and sq == self.selected):
                gfx.draw_piece(g, p.b[sq], rc)
        for m in self.sel_moves:
            if m.promo not in (0, rules.Q):
                continue
            sr, sc = self.to_screen(m.to)
            x, y = ox + sc * sz, oy + sr * sz
            capture = p.b[m.to] != 0 or (abs(p.b[m.frm]) == rules.P and m.to == p.ep)
            if capture:
                g.setPen(QPen(C(20, 60, 20, 110), sz * 0.08))
                g.setBrush(Qt.NoBrush)
                g.drawEllipse(QRectF(x + sz * 0.06, y + sz * 0.06, sz * 0.88, sz * 0.88))
            else:
                d = sz * 0.3
                g.setPen(Qt.NoPen)
                g.setBrush(C(20, 60, 20, 90))
                g.drawEllipse(QRectF(x + (sz - d) / 2, y + (sz - d) / 2, d, d))
        self._draw_hint(g, sz, ox, oy)
        if p.brilliant and p.last_to >= 0:
            sr, sc = self.to_screen(p.last_to)
            d = sz * 0.5
            gfx.draw_brilliant_badge(g, QRectF(ox + (sc + 1) * sz - d * 0.75, oy + sr * sz - d * 0.25, d, d))
        if self.dragging and self.drag_moved and self.selected >= 0:
            gfx.draw_piece(g, p.b[self.selected],
                           QRectF(self.drag_pt.x() - sz * 0.55, self.drag_pt.y() - sz * 0.55, sz * 1.1, sz * 1.1))
        g.setPen(QPen(Pal.frame, 2))
        g.setBrush(Qt.NoBrush)
        g.drawRect(QRectF(ox - 1, oy - 1, sz * 8 + 1, sz * 8 + 1))
