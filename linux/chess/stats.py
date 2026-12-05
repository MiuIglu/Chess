"""Your personal statistics, saved in stats.txt (same format as the Windows version).
Games against a friend are not counted. Port of src/Stats.cs."""
from __future__ import annotations

from typing import Optional

from . import storage

FILE = "stats.txt"


class PlayerStats:
    def __init__(self):
        self.brilliant = 0
        self.middle_wins = self.end_wins = 0
        self.trainer_wins = self.trainer_losses = 0   # full games against the Personal Trainer
        self.white_games = self.black_games = 0        # finished games vs computer / trainer
        self.cpu_wins: dict = {}
        self.cpu_losses: dict = {}

    @property
    def favorite_color(self) -> str:
        if self.white_games == 0 and self.black_games == 0:
            return "–"
        if self.white_games == self.black_games:
            return "Both equal"
        return "White" if self.white_games > self.black_games else "Black"

    @property
    def total_cpu_wins(self) -> int:
        return sum(self.cpu_wins.values())

    @property
    def total_cpu_losses(self) -> int:
        return sum(self.cpu_losses.values())

    def wins_at(self, elo: int) -> int:
        return self.cpu_wins.get(elo, 0)

    def losses_at(self, elo: int) -> int:
        return self.cpu_losses.get(elo, 0)

    def add_computer_game(self, elo: int, outcome: int) -> None:
        """outcome from your point of view: +1 win, -1 loss (draws are not counted)."""
        d = self.cpu_wins if outcome > 0 else self.cpu_losses if outcome < 0 else None
        if d is not None:
            d[elo] = d.get(elo, 0) + 1

    @staticmethod
    def parse(lines) -> "PlayerStats":
        s = PlayerStats()
        for raw in lines:
            if ":" not in raw:
                continue
            k, v = raw.split(":", 1)
            k, v = k.strip(), v.strip()
            if not v.isdigit():
                continue
            n = int(v)
            simple = {"Brilliant": "brilliant", "MiddlegameWins": "middle_wins", "EndgameWins": "end_wins",
                      "TrainerWins": "trainer_wins", "TrainerLosses": "trainer_losses",
                      "WhiteGames": "white_games", "BlackGames": "black_games"}
            if k in simple:
                setattr(s, simple[k], n)
            elif k.startswith("CpuWins ") and k[8:].lstrip("-").isdigit():
                s.cpu_wins[int(k[8:])] = n
            elif k.startswith("CpuLosses ") and k[10:].lstrip("-").isdigit():
                s.cpu_losses[int(k[10:])] = n
        return s

    def serialize(self) -> str:
        out = [f"Brilliant: {self.brilliant}", f"MiddlegameWins: {self.middle_wins}",
               f"EndgameWins: {self.end_wins}", f"TrainerWins: {self.trainer_wins}",
               f"TrainerLosses: {self.trainer_losses}", f"WhiteGames: {self.white_games}",
               f"BlackGames: {self.black_games}"]
        out += [f"CpuWins {k}: {v}" for k, v in sorted(self.cpu_wins.items())]
        out += [f"CpuLosses {k}: {v}" for k, v in sorted(self.cpu_losses.items())]
        return "".join(l + "\r\n" for l in out)

    def save(self) -> None:
        storage.write_text(FILE, self.serialize())


_current: Optional[PlayerStats] = None


def current() -> PlayerStats:
    global _current
    if _current is None:
        _current = PlayerStats.parse(storage.read_text(FILE).splitlines())
    return _current


def reset_cache() -> None:
    """Tests: read the file again next time."""
    global _current
    _current = None
