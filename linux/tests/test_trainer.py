"""Personal Trainer tests: rating rules, saving, move judging."""
import os
import random
import sys
import tempfile
import unittest

os.environ["CHESS_DATA_DIR"] = tempfile.mkdtemp(prefix="chess-test-")
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from chess import rules, trainer
from chess.rules import Position


class TrainerTests(unittest.TestCase):
    def test_rating_rules(self):
        self.assertEqual([trainer.delta_for_move(x) for x in (0, 40, 90, 200, 900)], [6, 3, -1, -5, -10])
        self.assertEqual([trainer.delta_for_result(x) for x in (1, 0, -1)], [40, 5, -40])
        self.assertEqual(trainer.clamp(100), 400)

    def test_save_and_load(self):
        t = trainer.TrainerProfile()
        t.elo, t.games, t.wins, t.color_choice, t.show_intro = 1234, 5, 3, 1, False
        t.save()
        u = trainer.TrainerProfile.load()
        self.assertEqual((u.elo, u.games, u.wins, u.color_choice, u.show_intro), (1234, 5, 3, 1, False))

    def test_alternating_colors(self):
        t = trainer.TrainerProfile()
        rnd = random.Random(1)
        self.assertEqual([t.take_next_color(rnd) for _ in range(3)], [True, False, True])

    def test_blunder_is_judged_worse(self):
        # White can take a free queen (exd5) or blunder by ignoring it (Kf1)
        start = Position.from_fen("4k3/8/8/3q4/4P3/8/8/4K3 w - -")
        good = next(m for m in rules.legal_moves(start) if m.to == 27)                 # exd5
        bad = next(m for m in rules.legal_moves(start) if m.frm == 60 and m.to == 61)  # Kf1
        lg = trainer.move_loss([start, rules.apply(start, good)], 0)
        lb = trainer.move_loss([start, rules.apply(start, bad)], 0)
        self.assertLessEqual(lg, 20)
        self.assertGreater(lb, 250)


if __name__ == "__main__":
    unittest.main()
