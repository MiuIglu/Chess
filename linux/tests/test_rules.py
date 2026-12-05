"""Rule tests: perft counts from well-known positions and game results.

Run from the linux folder:  python -m unittest discover tests
"""
import os
import sys
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from chess.rules import GameResult, Position, apply, legal_moves, perft, result, result_in_history

KIWIPETE = "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq -"


class PerftTests(unittest.TestCase):
    def test_start(self):
        p = Position.start()
        self.assertEqual([perft(p, d) for d in (1, 2, 3)], [20, 400, 8902])

    def test_kiwipete(self):
        # Castling, en passant, promotions and pins all in one position
        p = Position.from_fen(KIWIPETE)
        self.assertEqual([perft(p, d) for d in (1, 2)], [48, 2039])

    def test_endgame_position(self):
        p = Position.from_fen("8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - -")
        self.assertEqual([perft(p, d) for d in (1, 2, 3)], [14, 191, 2812])


class ResultTests(unittest.TestCase):
    def test_fen_round_trip(self):
        self.assertEqual(Position.from_fen(KIWIPETE).to_fen(), KIWIPETE + " 0 1")

    def test_checkmate(self):
        p = Position.from_fen("rnb1kbnr/pppp1ppp/8/4p3/6Pq/5P2/PPPPP2P/RNBQKBNR w KQkq -")
        self.assertEqual(result(p), GameResult.CHECKMATE)

    def test_stalemate(self):
        self.assertEqual(result(Position.from_fen("7k/5Q2/6K1/8/8/8/8/8 b - -")), GameResult.STALEMATE)

    def test_insufficient(self):
        self.assertEqual(result(Position.from_fen("8/8/4k3/8/8/3NK3/8/8 w - -")),
                         GameResult.INSUFFICIENT_MATERIAL)

    def test_repetition(self):
        h = [Position.start()]
        for _ in range(2):  # knights out and back twice
            for uci in ("g1f3", "g8f6", "f3g1", "f6g8"):
                m = next(m for m in legal_moves(h[-1])
                         if m.frm == sq(uci[:2]) and m.to == sq(uci[2:]))
                h.append(apply(h[-1], m))
        self.assertEqual(result_in_history(h, len(h) - 1), GameResult.REPETITION)


def sq(name: str) -> int:
    return (ord(name[0]) - ord("a")) + (8 - int(name[1])) * 8


if __name__ == "__main__":
    unittest.main()
