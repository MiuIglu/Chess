"""The Personal Trainer: an opponent whose Elo adapts to how well you play.
Port of src/Trainer.cs. Saved in trainer.txt (same format as the Windows version)."""
from __future__ import annotations

import random

from . import engine, stockfish, storage
from .rules import Move

START_ELO, MIN_ELO, MAX_ELO = 800, 400, 3200
COLOR_KEYS = ("white", "black", "random", "alternate")
FILE = "trainer.txt"


def clamp(elo: int) -> int:
    return max(MIN_ELO, min(MAX_ELO, elo))


class TrainerProfile:
    def __init__(self):
        self.elo = START_ELO
        self.games = self.wins = self.draws = self.losses = 0
        self.next_game_white = True
        self.color_choice = 3  # 0 White, 1 Black, 2 random, 3 alternate
        self.show_intro = True
        self.show_middle_intro = True
        self.show_end_intro = True

    def take_next_color(self, rnd: random.Random) -> bool:
        """Your color for the next game (remembers whose turn it is when alternating)."""
        if self.color_choice == 0:
            return True
        if self.color_choice == 1:
            return False
        if self.color_choice == 2:
            return rnd.random() < 0.5
        white = self.next_game_white
        self.next_game_white = not white
        return white

    @staticmethod
    def load() -> "TrainerProfile":
        t = TrainerProfile()
        for k, v in storage.read_settings(FILE).items():
            if k == "NextColor":
                t.next_game_white = v != "black"
            elif k == "Color" and v in COLOR_KEYS:
                t.color_choice = COLOR_KEYS.index(v)
            elif k == "ShowIntro":
                t.show_intro = v != "no"
            elif k == "ShowMiddlegameIntro":
                t.show_middle_intro = v != "no"
            elif k == "ShowEndgameIntro":
                t.show_end_intro = v != "no"
            elif v.lstrip("-").isdigit():
                n = int(v)
                if k == "Elo":
                    t.elo = clamp(n)
                elif k == "Games":
                    t.games = n
                elif k == "Wins":
                    t.wins = n
                elif k == "Draws":
                    t.draws = n
                elif k == "Losses":
                    t.losses = n
        return t

    def save(self) -> None:
        yn = lambda b: "yes" if b else "no"
        storage.write_settings(FILE, {
            "Elo": self.elo, "Games": self.games, "Wins": self.wins,
            "Draws": self.draws, "Losses": self.losses,
            "NextColor": "white" if self.next_game_white else "black",
            "Color": COLOR_KEYS[self.color_choice],
            "ShowIntro": yn(self.show_intro),
            "ShowMiddlegameIntro": yn(self.show_middle_intro),
            "ShowEndgameIntro": yn(self.show_end_intro),
        })


# ----- Rating rules -----

def delta_for_move(loss: int) -> int:
    """How the trainer's Elo changes after one of your moves (centipawn loss)."""
    if loss <= 20:
        return 6     # excellent / best move
    if loss <= 50:
        return 3     # good
    if loss <= 100:
        return -1    # inaccuracy
    if loss <= 250:
        return -5    # mistake
    return -10       # blunder


def quality_name(loss: int) -> str:
    if loss <= 20:
        return "Excellent move!"
    if loss <= 50:
        return "Good move"
    if loss <= 100:
        return "Inaccuracy"
    if loss <= 250:
        return "Mistake"
    return "Blunder"


def delta_for_result(outcome: int) -> int:
    """Change at the end of a game, from your view: +1 win, 0 draw, -1 loss."""
    return 40 if outcome > 0 else -40 if outcome < 0 else 5


def _loss(best: int, mine: int) -> int:
    # Cap scores so that "winning by a lot" vs "even more" doesn't count as a blunder
    best = max(-1000, min(1000, best))
    mine = max(-1000, min(1000, mine))
    return max(0, best - mine)


def move_loss(history: list, idx: int) -> int:
    """Centipawn loss of the move that led from history[idx] to history[idx + 1]."""
    nxt = history[idx + 1]
    played = Move(nxt.last_from, nxt.last_to, nxt.last_promo)
    if stockfish.available():
        try:
            best = stockfish.evaluate(history, idx, None, 10)
            mine = stockfish.evaluate(history, idx, [played], 10)
            return _loss(best, mine)
        except (IOError, ValueError):
            pass
    best = engine.analyze(history[idx], None, 2)
    mine = engine.analyze(history[idx], played, 2)
    return _loss(best, mine)
