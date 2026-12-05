"""Main window tests, run without a screen (Qt offscreen platform). Player data goes to a temp folder."""
import os
import sys
import tempfile
import time
import unittest

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
os.environ["CHESS_DATA_DIR"] = tempfile.mkdtemp(prefix="chess-test-")  # never touch real player data
os.environ["CHESS_MUTE"] = "1"
os.environ["CHESS_FAST"] = "1"
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from PySide6.QtCore import QTimer
from PySide6.QtGui import QImage
from PySide6.QtWidgets import QApplication, QDialog

from chess import dialogs, games, lang, msg, rules, stats, storage, theme, trainer, training
from chess.rules import Move, Position
from chess.theme import Pal
from chess.window import COMPUTER, FRIEND, REPLAY, TRAINER, MainWindow, computer_win_bonus, san

app = QApplication.instance() or QApplication([])


def find(p, uci):
    return next(m for m in rules.legal_moves(p)
                if (chr(97 + m.frm % 8) + str(8 - m.frm // 8) + chr(97 + m.to % 8) + str(8 - m.to // 8)) == uci)


def close_dialogs():
    for w in QApplication.topLevelWidgets():
        if isinstance(w, QDialog) and w.isVisible():
            w.reject()


class Base(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.closer = QTimer()
        cls.closer.timeout.connect(close_dialogs)
        cls.closer.start(30)
        from chess.widgets import install_translation
        install_translation()

    def setUp(self):
        lang.use("en")
        msg.auto_answer = lambda text, caption: "no"
        self.elo_popups = []
        self._elo = dialogs.show_elo_change
        dialogs.show_elo_change = lambda p, a, b, r: self.elo_popups.append((a, b, r))
        for f in ("trainer.txt", "stats.txt"):
            if storage.exists(f):
                os.remove(storage.path(f))
        stats.reset_cache()
        self.w = MainWindow()
        self.w.resize(800, 900)

    def tearDown(self):
        dialogs.show_elo_change = self._elo
        msg.auto_answer = None
        self.w.cancel_thinking()
        for th in self.w.threads:
            th.join(5)
        self.w.dirty = False
        self.w.close()

    def wait(self, cond, seconds=20):
        end = time.time() + seconds
        while not cond() and time.time() < end:
            app.processEvents()
            time.sleep(0.01)
        app.processEvents()
        return cond()


class SanTests(unittest.TestCase):
    def test_basic(self):
        p = Position.start()
        self.assertEqual(san(p, find(p, "g1f3")), "Nf3")
        self.assertEqual(san(p, find(p, "e2e4")), "e4")

    def test_castle_and_mate(self):
        p = Position.from_fen("6k1/5ppp/8/8/8/8/8/R3K2R w KQ -")
        self.assertEqual(san(p, find(p, "e1g1")), "O-O")
        self.assertEqual(san(p, find(p, "a1a8")), "Ra8#")

    def test_disambiguation(self):
        p = Position.from_fen("k7/8/8/8/8/8/4K3/R6R w - -")
        self.assertEqual(san(p, find(p, "a1d1")), "Rad1")


class MenuTests(Base):
    def test_menu_like_windows(self):
        w = self.w
        w.show()
        app.processEvents()
        self.assertIs(w.stack.currentWidget(), w.menu_panel)
        self.assertEqual(w.btn_menu_trainer.text(), "Personal Trainer\n800 Elo")
        self.assertEqual(w.btn_menu_middle.text(), "Middlegame\n(locked)")   # locked before the first trainer game
        # trainer row split in three: Middlegame | Personal Trainer | Endgame
        self.assertLess(w.btn_menu_middle.x(), w.btn_menu_trainer.x())
        self.assertLess(w.btn_menu_trainer.x(), w.btn_menu_end.x())
        self.assertEqual(w.btn_menu_middle.y(), w.btn_menu_trainer.y())
        self.assertEqual(w.learn_menu.x(), w.menu_panel.width() - 60)

    def test_locked_training_shows_message(self):
        seen = []
        msg.auto_answer = lambda text, caption: seen.append(text) or "ok"
        self.w.start_trainer(training.MIDDLEGAME)
        self.assertIn("locked", seen[0])
        self.assertIs(self.w.stack.currentWidget(), self.w.menu_panel)

    def test_language_switch(self):
        w = self.w
        w.start_friend()
        lang.set_language("de")
        try:
            self.assertEqual(w.btn_new.text(), "Neues Spiel")
            self.assertEqual(w.status.text(), "Weiß ist am Zug")
        finally:
            lang.set_language("en")
        self.assertEqual(w.btn_new.text(), "New Game")


class FriendTests(Base):
    def test_moves_undo_review_and_save(self):
        w = self.w
        w.start_friend()
        self.assertEqual(w.mode, FRIEND)
        self.assertFalse(w.btn_save.isEnabled())
        w.play(find(w.history[w.idx], "e2e4"))
        w.play(find(w.history[w.idx], "e7e5"))
        self.assertEqual(w.idx, 2)
        self.assertEqual(w.status.text(), "White to move")
        self.assertTrue(w.btn_save.isEnabled())
        w.view_to(1)
        self.assertTrue(w.viewing)
        self.assertEqual(w.status.text(), "Reviewing: move 1 of 2")
        self.assertFalse(w.can_interact)
        w.view_to(2)
        w.undo()
        self.assertEqual(w.idx, 1)
        w.redo()
        self.assertEqual(w.idx, 2)
        # save under a name, then open it from the saved games list as a replay
        orig = dialogs.ask_name
        dialogs.ask_name = lambda p, d: "Test game"
        try:
            self.assertTrue(w.save_game())
        finally:
            dialogs.ask_name = orig
        self.assertFalse(w.dirty)
        w.show_saved_list()
        self.assertEqual(w.list.topLevelItemCount(), len(games.all_games()))
        names = [w.list.topLevelItem(i).text(0) for i in range(w.list.topLevelItemCount())]
        w.list.setCurrentItem(w.list.topLevelItem(names.index("Test game")))
        w.open_selected()
        self.assertEqual(w.mode, REPLAY)
        self.assertEqual(w.view_idx, 0)
        self.assertEqual(w.status.text(), "Move 0 of 2")
        w.view_to(w.idx)
        self.assertEqual(w.cur.last_to, 28)   # e5
        self.assertEqual(w.bar_grid.count(), 6)   # replay bar: Start, Back, Next, End, Back to List, Menu

    def test_checkmate_announced(self):
        w = self.w
        w.start_friend()
        seen = []
        msg.auto_answer = lambda text, caption: seen.append(text) or "ok"
        for u in ("f2f3", "e7e5", "g2g4", "d8h4"):
            w.play(find(w.history[w.idx], u))
        self.assertEqual(w.status.text(), "Checkmate! Black wins.")
        self.assertEqual(seen, ["Checkmate! Black wins."])

    def test_board_paints(self):
        w = self.w
        w.start_friend()
        w.view.resize(480, 480)
        img = QImage(w.view.size(), QImage.Format_ARGB32)
        w.view.render(img)
        lum = []
        for sq in (25, 24):   # b5 light, a5 dark (empty squares)
            r = w.square_rect(sq)
            lum.append(Pal.luminance(img.pixelColor(int(r.center().x()), int(r.center().y()))))
        self.assertGreater(lum[0], lum[1] + 0.1)

    def test_flip_and_hit(self):
        w = self.w
        w.start_friend()
        w.view.resize(480, 480)
        r = w.square_rect(52)
        self.assertEqual(w.hit(r.center()), 52)
        w.flipped = True
        r = w.square_rect(52)
        self.assertEqual(w.hit(r.center()), 52)
        self.assertLess(r.y(), w.view.height() / 2)   # e2 is at the top when Black is at the bottom


class ComputerTests(Base):
    def test_play_against_computer(self):
        w = self.w
        orig = dialogs.ask_computer_setup
        dialogs.ask_computer_setup = lambda p, e, c: (600, 0)   # built-in engine, quick
        try:
            w.start_computer()
        finally:
            dialogs.ask_computer_setup = orig
        self.assertEqual(w.mode, COMPUTER)
        self.assertTrue(w.hint_lamp.isVisibleTo(w.status))
        w.play(find(w.history[w.idx], "e2e4"))
        self.assertTrue(self.wait(lambda: w.idx == 2), "computer did not answer")
        self.assertEqual(w.status.text(), "Your move")
        w.undo()
        self.assertEqual(w.idx, 0)
        self.assertTrue(w.assisted, "a take-back counts as help: no Elo bonus")

    def test_win_bonus(self):
        self.assertEqual(computer_win_bonus(1200, 800), 40)
        self.assertEqual(computer_win_bonus(1600, 800), 80)
        self.assertEqual(computer_win_bonus(1100, 800), 0)
        self.assertEqual(computer_win_bonus(400, 800), 0)

    def test_win_bonus_and_stats_after_mate(self):
        w = self.w
        w.mode, w.elo, w.human_white = COMPUTER, 1600, True
        w.setup_bar()
        w.show_screen(w.game_panel)
        w.new_game(Position.from_fen("6k1/5ppp/8/8/8/8/8/R5K1 w - -"))
        msg.auto_answer = lambda text, caption: "ok"
        w.play(find(w.history[0], "a1a8"))
        self.assertEqual(w.status.text(), "Checkmate! You win!")
        self.assertEqual(trainer.TrainerProfile.load().elo, 880)       # 800 + 2 × 40
        self.assertEqual(self.elo_popups[0][:2], (800, 880))
        s = stats.current()
        self.assertEqual((s.total_cpu_wins, s.white_games), (1, 1))

    def test_openings_mode(self):
        w = self.w
        from chess import openings
        op = next(o for o in openings.ALL if o.computer_white)
        orig = dialogs.ask_opening
        dialogs.ask_opening = lambda p, last: op
        try:
            w.start_openings()
        finally:
            dialogs.ask_opening = orig
        self.assertFalse(w.human_white)
        self.assertTrue(w.flipped)
        self.assertFalse(w.hints_allowed)
        self.assertTrue(self.wait(lambda: w.idx == 1), "computer did not play its opening move")
        self.assertIn(w.history[1].last_to, [m.to for m, _ in op.book[rules.repetition_key(Position.start())]])


class TrainerTests(Base):
    def start(self, kind=training.FULL_GAME):
        p = trainer.TrainerProfile.load()
        p.color_choice = 0   # White
        p.save()
        self.w.mode, self.w.trainer_kind = TRAINER, kind
        self.w.setup_bar()
        self.w.show_screen(self.w.game_panel)
        self.w.new_trainer_game()

    def test_elo_per_move_saved_only_when_finished(self):
        w = self.w
        self.start()
        self.assertTrue(w.human_white)
        self.assertFalse(w.btn_back.isEnabled(), "no take-backs against the trainer")
        gen = w.search_gen
        w.on_computer_move(gen, w.idx, None, 0)      # excellent move: +6
        self.assertEqual(w.elo, 806)
        w.on_computer_move(gen, w.idx, None, 300)    # blunder: −10
        self.assertEqual(w.elo, 796)
        self.assertEqual(trainer.TrainerProfile.load().elo, 800, "Elo is only saved when the game is finished")
        # finishing the game: +40 for a win, saved with the record
        w.history = [Position.from_fen("6k1/5ppp/8/8/8/8/8/R5K1 w - -")]
        w.idx = w.view_idx = 0
        msg.auto_answer = lambda text, caption: "ok"
        w.play(find(w.history[0], "a1a8"))
        p = trainer.TrainerProfile.load()
        self.assertEqual((p.elo, p.games, p.wins), (836, 1, 1))
        self.assertEqual(self.elo_popups[0][:2], (800, 836))
        self.assertEqual(self.elo_popups[0][2], "Your moves: −4   ·   Win: +40")
        self.assertEqual(stats.current().trainer_wins, 1)

    def test_quitting_keeps_old_rating(self):
        w = self.w
        self.start()
        w.on_computer_move(w.search_gen, w.idx, None, 0)
        self.assertEqual(w.elo, 806)
        w.new_trainer_game()
        self.assertEqual(w.elo, 800)

    def test_loss_and_draw(self):
        self.assertEqual(trainer.delta_for_result(-1), -40)
        self.assertEqual(trainer.delta_for_result(0), 5)
        self.assertEqual([trainer.delta_for_move(x) for x in (0, 40, 80, 150, 400)], [6, 3, -1, -5, -10])

    def test_practice_training_changes_nothing(self):
        w = self.w
        p = trainer.TrainerProfile.load()
        p.games = 1   # unlocks the training
        p.save()
        self.start(training.ENDGAME)
        self.assertTrue(w.generating)
        self.assertTrue(self.wait(lambda: not w.generating, 60), "no endgame position")
        self.assertTrue(training.is_endgame(w.history[0]))
        w.on_computer_move(w.search_gen, w.idx, None, 300)
        self.assertEqual(w.elo, 800, "middle/endgame training: no Elo change")
        w.history = [Position.from_fen("6k1/5ppp/8/8/8/8/8/R5K1 w - -")]
        w.idx = w.view_idx = 0
        w.human_white = True
        seen = []
        msg.auto_answer = lambda text, caption: seen.append(text) or "ok"
        w.thinking = False
        w.play(find(w.history[0], "a1a8"))
        p = trainer.TrainerProfile.load()
        self.assertEqual((p.elo, p.games), (800, 1), "no Elo, no record")
        self.assertIn("Your rating stays at 800 Elo", seen[0])
        self.assertEqual(self.elo_popups, [])
        self.assertEqual(stats.current().end_wins, 1)

    def test_color_choice(self):
        import random
        p = trainer.TrainerProfile()
        rnd = random.Random(1)
        p.color_choice = 1
        self.assertFalse(p.take_next_color(rnd))
        p.color_choice = 3   # alternate
        first = p.take_next_color(rnd)
        self.assertNotEqual(first, p.take_next_color(rnd))

    def test_trainer_answers(self):
        w = self.w
        p = trainer.TrainerProfile.load()
        p.color_choice = 1   # you play Black: the trainer moves first
        p.save()
        w.mode, w.trainer_kind = TRAINER, training.FULL_GAME
        w.setup_bar()
        w.show_screen(w.game_panel)
        w.new_trainer_game()
        self.assertTrue(w.flipped)
        self.assertTrue(self.wait(lambda: w.idx == 1), "trainer did not move")


if __name__ == "__main__":
    unittest.main()
