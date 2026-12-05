"""Engine tests: the built-in engine finds simple mates and captures; Stockfish
(if found) answers over UCI."""
import os
import random
import sys
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from chess import engine, stockfish
from chess.rules import Position, apply


class EngineTests(unittest.TestCase):
    def test_mate_in_one(self):
        # Back-rank mate: Ra1-a8#
        p = Position.from_fen("6k1/5ppp/8/8/8/8/8/R5K1 w - -")
        m = engine.best_move(p, 1500, rnd=random.Random(1))
        self.assertEqual((stockfish.move_name(m)), "a1a8")

    def test_takes_free_queen(self):
        p = Position.from_fen("4k3/8/8/3q4/4P3/8/8/4K3 w - -")
        self.assertEqual(stockfish.move_name(engine.best_move(p, 1500, rnd=random.Random(1))), "e4d5")

    def test_noise(self):
        self.assertEqual(engine.noise_for(400), 400)
        self.assertEqual(engine.noise_for(700), 140)
        self.assertEqual(engine.noise_for(1400), 0)

    def test_evaluate_start_is_even(self):
        self.assertEqual(engine.evaluate(Position.start()), 0)


@unittest.skipUnless(stockfish.available(), "Stockfish not found")
class StockfishTests(unittest.TestCase):
    @classmethod
    def tearDownClass(cls):
        stockfish.shutdown()

    def test_best_move_is_legal(self):
        h = [Position.start()]
        m = stockfish.best_move(h, 0, 1500, 100)
        apply(h[0], m)  # must not raise

    def test_finds_mate(self):
        h = [Position.from_fen("6k1/5ppp/8/8/8/8/8/R5K1 w - -")]
        self.assertEqual(stockfish.move_name(stockfish.best_move(h, 0, 3200, 200)), "a1a8")
        self.assertGreater(stockfish.evaluate(h, 0, None, 8), 9000)

    def test_top_moves(self):
        tops = stockfish.top_moves([Position.start()], 0, 3, 8)
        self.assertEqual(len(tops), 3)
        self.assertGreaterEqual(tops[0][1], tops[2][1])


if __name__ == "__main__":
    unittest.main()
