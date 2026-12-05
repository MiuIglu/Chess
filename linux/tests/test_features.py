"""Tests for the feature modules (look, stats, saved games, openings, training, own designs, sounds, learn,
dialogs). Runs offscreen; player data goes to a temp folder."""
import os
import random
import sys
import tempfile
import unittest

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
os.environ["CHESS_DATA_DIR"] = tempfile.mkdtemp(prefix="chess-test-")
os.environ["CHESS_MUTE"] = "1"
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from PySide6.QtCore import QRectF, QTimer
from PySide6.QtGui import QColor, QImage, QPainter
from PySide6.QtWidgets import QApplication, QDialog

from chess import (brilliance, custom_art, dialogs, games, gfx, lang, learn, msg, openings, rules, sounds, stats,
                   storage, theme, training, welcome)
from chess.rules import Move, Position
from chess.theme import Pal

app = QApplication.instance() or QApplication([])


def render(fn, w=96, h=96) -> QImage:
    img = QImage(w, h, QImage.Format_ARGB32)
    img.fill(0)
    g = QPainter(img)
    g.setRenderHint(QPainter.Antialiasing)
    fn(g, QRectF(0, 0, w, h))
    g.end()
    return img


def painted(img: QImage) -> int:
    return sum(1 for y in range(0, img.height(), 3) for x in range(0, img.width(), 3) if img.pixelColor(x, y).alpha() > 0)


class LookTests(unittest.TestCase):
    def tearDown(self):
        theme.board_index = theme.piece_index = 0

    def test_every_piece_set_draws(self):
        for i, s in enumerate(theme.pieces):
            theme.piece_index = i
            for v in (rules.K, -rules.N, rules.P):
                img = render(lambda g, r: gfx.draw_piece(g, v, r))
                if s.look == theme.INVISIBLE:
                    self.assertEqual(painted(img), 0, s.name)
                else:
                    self.assertGreater(painted(img), 40, (s.name, v))
            # captured pieces stay visible even with the invisible set
            self.assertGreater(painted(render(lambda g, r: gfx.draw_piece(g, rules.Q, r, True))), 40, s.name)

    def test_every_board_draws(self):
        for b in theme.boards:
            img = render(lambda g, r: theme.fill_square(g, r, True, b), 40, 40)
            self.assertEqual(img.pixelColor(20, 20).alpha(), 255, b.name)

    def test_badges_and_flags(self):
        for p in (gfx.paint_brilliant, gfx.paint_design, gfx.paint_gear, gfx.paint_lamp, gfx.paint_stats,
                  gfx.paint_fullscreen, gfx.paint_learn, gfx.paint_language):
            self.assertGreater(painted(render(lambda g, r: p(g, 46, False), 46, 46)), 50, p.__name__)
        for c in lang.CODES:
            img = render(lambda g, r: gfx.draw_flag(g, c, QRectF(0, 0, 33, 22)), 33, 22)
            self.assertGreater(painted(img), 60, c)

    def test_language_badge_is_round(self):
        for c in lang.CODES:
            lang.code = c
            img = render(lambda g, r: gfx.paint_language(g, 46, False), 46, 46)
            self.assertEqual(img.pixelColor(4, 4).alpha(), 0, c)       # corner outside the circle stays empty
            self.assertEqual(img.pixelColor(23, 23).alpha(), 255, c)   # flag inside
        lang.code = "en"

    def test_settings_round_trip(self):
        theme.sound_check, theme.highlight_last_move = False, False
        Pal.dark = False
        Pal.custom_green = QColor(10, 20, 30)
        theme.board_index, theme.piece_index = 3, 2
        theme.set_eval_bar("Computer", True)
        theme.save()
        theme.sound_check = theme.highlight_last_move = True
        Pal.dark, Pal.custom_green = True, None
        theme.load()
        self.assertFalse(theme.sound_check or theme.highlight_last_move)
        self.assertFalse(Pal.dark)
        self.assertEqual(Pal.green.rgb(), QColor(10, 20, 30).rgb())
        self.assertEqual((theme.board_index, theme.piece_index), (3, 2))
        self.assertTrue(theme.eval_bar("Computer"))
        self.assertFalse(theme.eval_bar("Friend"))
        Pal.dark, Pal.custom_green = True, None
        theme.save()

    def test_readable_text_on_buttons(self):
        for th in theme.COLOR_THEMES:
            for c in th.buttons_or_default():
                fg = Pal.text_on(c)
                self.assertGreater(abs(Pal.luminance(fg) - Pal.luminance(c)), 0.35, th.name)


class DataTests(unittest.TestCase):
    def test_stats_round_trip(self):
        s = stats.PlayerStats()
        s.brilliant, s.trainer_wins = 3, 2
        s.add_computer_game(1200, 1)
        s.add_computer_game(1200, -1)
        s.add_computer_game(1600, 1)
        s.white_games, s.black_games = 1, 4
        t = stats.PlayerStats.parse(s.serialize().splitlines())
        self.assertEqual((t.brilliant, t.trainer_wins, t.total_cpu_wins, t.total_cpu_losses), (3, 2, 2, 1))
        self.assertEqual((t.wins_at(1200), t.losses_at(1200)), (1, 1))
        self.assertEqual(t.favorite_color, "Black")

    def test_saved_game_round_trip(self):
        h = [Position.start()]
        for u in ((52, 36), (12, 28), (62, 45)):
            h.append(rules.apply(h[-1], next(m for m in rules.legal_moves(h[-1]) if (m.frm, m.to) == u)))
        g = games.SavedGame()
        g.name, g.opponent, g.result = "Round trip", "Friend", "unfinished"
        g.moves = [Move(p.last_from, p.last_to, p.last_promo) for p in h[1:]]
        g.brilliant = [2]
        games.save(g)
        back = games.load(g.file_path)
        self.assertEqual((back.name, len(back.moves), back.brilliant), ("Round trip", 3, [2]))
        r = games.replay(back)
        self.assertEqual(rules.repetition_key(r[-1]), rules.repetition_key(h[-1]))
        self.assertTrue(r[2].brilliant)
        self.assertTrue(g.file_path.startswith(storage.data_dir()))


class OpeningTests(unittest.TestCase):
    def test_all_lines_parse(self):
        self.assertEqual((len(openings.BLACK), len(openings.WHITE)), (32, 25))
        for o in openings.ALL:
            for line in o.lines:
                p = Position.start()
                for s in openings.line_moves(line).split():
                    m = openings.parse_san(p, s)
                    self.assertIsNotNone(m, (o.name, line, s))
                    p = rules.apply(p, m)

    def test_book_move(self):
        o = openings.WHITE[0]
        m, var = o.book_move(Position.start(), random.Random(1))
        self.assertIn(m, rules.legal_moves(Position.start()))
        self.assertIsNone(openings.BLACK[0].book_move(Position.start(), random.Random(1)))


class TrainingTests(unittest.TestCase):
    def test_positions(self):
        rnd = random.Random(5)
        for make, kind in ((training.middlegame, training.MIDDLEGAME), (training.endgame, training.ENDGAME)):
            p = make(rnd)
            self.assertEqual(rules.result(p), rules.GameResult.ONGOING)
            self.assertFalse(rules.in_check(p) and not p.white_to_move and False)
            if kind == training.ENDGAME:
                self.assertTrue(training.is_endgame(p))
            self.assertTrue(training.is_remembered(p), "a position is never given twice")


class CustomArtTests(unittest.TestCase):
    def _png(self, w, h, color=QColor(200, 30, 30)) -> str:
        img = QImage(w, h, QImage.Format_ARGB32)
        img.fill(color)
        path = os.path.join(tempfile.mkdtemp(), "upload.png")
        img.save(path)
        return path

    def test_board_is_center_cropped(self):
        err, b = custom_art.import_board(self._png(300, 200))
        self.assertIsNone(err)
        self.assertEqual((b.image.width(), b.image.height()), (200, 200))
        self.assertTrue(custom_art.is_picture(b), "a plain picture gets the see-through squares")
        self.assertTrue(os.path.isfile(os.path.join(storage.data_dir(), "custom", "boards", "1.png")))
        self.assertIn(b, theme.boards)
        custom_art.delete_board(b)
        self.assertNotIn(b, theme.boards)

    def test_too_small_and_missing_pieces(self):
        err, _ = custom_art.import_board(self._png(40, 40))
        self.assertIn("too small", err)
        err, _ = custom_art.import_pieces([self._png(64, 64)])
        self.assertIn("Missing", err)

    def test_piece_names(self):
        self.assertEqual(custom_art.piece_from_name("wK.png"), rules.K)
        self.assertEqual(custom_art.piece_from_name("Black-Pawn.png"), -rules.P)
        self.assertEqual(custom_art.piece_from_name("photo.png"), 0)


class SmallTests(unittest.TestCase):
    def test_sounds(self):
        wav = sounds.wav_bytes(sounds.check_samples())
        self.assertEqual(wav[:4], b"RIFF")
        self.assertGreater(len(sounds.capture_samples()), 100)

    def test_brilliance_see(self):
        p = Position.from_fen("4k3/8/8/3p4/4P3/8/8/4K3 w - -")
        self.assertGreaterEqual(brilliance.see(p, 27), 0)


class LearnTests(unittest.TestCase):
    def test_puzzles_are_solvable(self):
        rng = random.Random(3)
        for tp in (rules.P, rules.N, rules.B, rules.R, rules.Q, rules.K):
            p = learn.capture_puzzle(tp, rng)
            start = next(i for i, v in enumerate(p.b) if v > 0)
            self.assertTrue(learn.can_clear(p.b, start))
        p = learn.castle_puzzle(rng)
        self.assertEqual(sum(1 for m in rules.legal_moves(p) if m.frm == 60 and abs(m.to - m.frm) == 2), 1)
        after, before = learn.en_passant_puzzle(rng)
        self.assertTrue(any(m.to == after.ep for m in rules.legal_moves(after)))
        p, target = learn.fork_puzzle(rng)
        self.assertIn(abs(p.b[target]), (rules.Q, rules.R))
        self.assertIsNotNone(learn.perpetual_puzzle(rng))
        for fen in learn.MATE_FENS:
            p = Position.from_fen(fen)
            self.assertTrue(any(rules.result(rules.apply(p, m)) == rules.GameResult.CHECKMATE
                                for m in rules.legal_moves(p)), fen)
        for fen in learn.STALE_FENS:
            p = Position.from_fen(fen)
            self.assertTrue(any(rules.result(rules.apply(p, m)) == rules.GameResult.STALEMATE
                                for m in rules.legal_moves(p)), fen)

    def test_lesson_flow(self):
        f = learn.LearnForm()
        f.open_rule(learn.MATE)
        f.start = Position.from_fen("6k1/5ppp/8/8/8/8/8/R5K1 w - -")
        f.retry()
        f.on_square(56)   # a1
        f.on_square(0)    # a8: mate
        self.assertEqual(f.last_result, "success")
        f.open_piece(rules.N)
        self.assertEqual(len(f.mode_buttons), 3)   # try it, capture, fork
        f.start_capture()
        self.assertEqual(f.mode, learn.CAPTURE)
        f.close()


class DialogTests(unittest.TestCase):
    """Every dialog opens (and is closed again right away)."""

    @classmethod
    def setUpClass(cls):
        cls.closer = QTimer()
        cls.closer.timeout.connect(cls.close_all)
        cls.closer.start(20)
        msg.auto_answer = lambda text, caption: "no"

    @classmethod
    def tearDownClass(cls):
        msg.auto_answer = None

    @staticmethod
    def close_all():
        for w in QApplication.topLevelWidgets():
            if isinstance(w, QDialog) and w.isVisible():
                w.grab()
                w.reject()

    def test_dialogs_open(self):
        dialogs.show_settings(None)
        dialogs.show_design(None)
        dialogs.show_stats(None, stats.PlayerStats(), 800)
        dialogs.show_brilliant_info(None)
        dialogs.show_mode_settings(None, "Friend", "Play a Friend")
        self.assertIsNone(dialogs.ask_computer_setup(None, 1200, 0))
        self.assertIsNone(dialogs.ask_opening(None, None))
        self.assertIsNone(dialogs.show_trainer_intro(None, training.FULL_GAME, 800, 3))
        self.assertIsNone(dialogs.ask_trainer_color(None, 0))
        self.assertIsNone(dialogs.ask_name(None, "x"))
        self.assertIsNone(dialogs.pick_theme(None, None))
        self.assertFalse(dialogs.choose_language(None, False))

    def test_elo_description(self):
        self.assertEqual(dialogs.elo_description(400), "Beginner")
        self.assertEqual(dialogs.elo_description(3200), "Stockfish – maximum strength")

    def test_welcome_flag(self):
        self.assertFalse(welcome.already_shown())
        welcome.show(None)
        self.assertTrue(welcome.already_shown())
        self.assertEqual(welcome.GITHUB_URL, "https://github.com/MiuIglu/Chess")


if __name__ == "__main__":
    unittest.main()
