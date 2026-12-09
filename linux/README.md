# Chess – Linux version (Python)

A Python port of the Windows app, for Linux. It also runs on Windows and macOS.
It has the same screens, modes, options and look as the Windows version.

## Download and play

Download `Chess-linux.tar.gz` from the [Releases](../../../releases) page, then:

```sh
tar xzf Chess-linux.tar.gz
cd Chess-linux
sh install.sh      # optional: adds Chess with its icon to your application menu
sh run.sh          # start the game
```

`run.sh` installs [PySide6](https://pypi.org/project/PySide6/) (and the optional numpy) on the first start
into a private `.venv` folder next to the game – the system Python is not changed. If that fails it tells
you what to install (e.g. `sudo apt install python3-venv`). `sh install.sh --remove` takes Chess out of
the menu again. The release contains Stockfish for Linux (GPLv3, see `engine/stockfish/`).

On a very minimal system (e.g. WSL or a server install) Qt may need a few extra libraries. On Ubuntu/Debian:
`sudo apt install python3-venv libegl1 libxkbcommon-x11-0 libxcb-cursor0 libva-drm2` (without `libva-drm2`
the game still runs, but without sound).

## Start from the source code

```sh
sh run.sh
```

Or by hand: `pip install PySide6 numpy` and then `python3 chess_app.py`.

## Build the release

```sh
python3 build_release.py --test
```

Runs the tests, then creates `../release/Chess-linux.tar.gz` – the `release` folder of the repository, next to
the Windows and web releases (works on Linux and Windows). Put the Linux Stockfish binary (`stockfish-linux-x86-64-…` from the
[Stockfish releases](https://github.com/official-stockfish/Stockfish/releases)) with its `Copying.txt`
into `engine/stockfish/` first to include it.

Without numpy the app still works; the wood and marble boards are made more simply and the
"Real 3D" pieces fall back to the normal look.

## Stockfish

The app looks for Stockfish in this order:

1. `engine/stockfish/stockfish*` next to the app (on Windows it also uses `..\windows\engine\stockfish.exe`)
2. `stockfish` on the PATH – e.g. `sudo apt install stockfish`
3. otherwise it uses its own built-in engine

## Player data

Saved in `~/.config/Chess` (Windows: `%APPDATA%\Chess`) – never in the program folder, in the same
format as the Windows version: settings, trainer, stats, saved games, training positions and your own
uploaded boards and pieces (`custom/`).

## Tests

```sh
python3 -m unittest discover tests
```

The tests run without a screen (Qt "offscreen") and use a temporary folder (`CHESS_DATA_DIR`),
so they never touch your player data. `CHESS_MUTE=1` silences the sounds.

## Files

| File | Windows version | What |
|---|---|---|
| `chess_app.py` | `Program.cs` | start: settings, language choice on the first start, welcome tour |
| `run.sh`, `install.sh`, `build_release.py` | `build.ps1` | start, menu entry with icon, release package |
| `chess/window.py` | `MainForm.cs` | menu, game screen, saved games list |
| `chess/dialogs.py` | `Dialogs.cs`, `Lang.cs` | all dialogs, language chooser with flags |
| `chess/theme.py`, `gfx.py`, `render3d.py` | `Theme.cs`, `Program.cs`, `Render3D.cs` | colors, boards, piece sets, badges, 3D pieces |
| `chess/widgets.py`, `msg.py` | – , `Msg.cs` | buttons, toggles, translated texts, message boxes |
| `chess/learn.py`, `welcome.py` | `Learn.cs`, `Welcome.cs` | Learn Chess, welcome tour |
| `chess/trainer.py`, `training.py`, `openings.py` | same names | Personal Trainer, middle/endgame training, openings |
| `chess/stats.py`, `games.py`, `sounds.py`, `brilliance.py`, `custom_art.py` | same names | stats, saved games, sounds, !! moves, own designs |

## Done

- Chess rules (castling, en passant, promotion, all draw rules) – checked with perft counts
- Built-in engine and Stockfish (UCI)
- Start menu like Windows: Play a Friend, Play the Computer, Openings, Middlegame | Personal Trainer | Endgame,
  Saved Games; round buttons (!!, design, settings, stats, learn, language, fullscreen)
- Game screen: status line, captured pieces with material lead, board with click and drag, legal-move dots,
  last move, check glow, review / undo / redo / save / new game / menu, keys (← → Home End Esc F11, Ctrl+Z/Y/S)
- Play the Computer (Elo 400–3200, records per Elo, win bonus for beating a stronger computer), hints,
  evaluation bar per mode
- Openings: 57 openings with their real lines, the computer keeps to the opening's ideas for 12 moves
- Personal Trainer exactly like Windows: per move +6 / +3 / −1 / −5 / −10, result +40 / −40 / +5,
  Elo saved only when a game is finished, Elo pop-up after the game, color choice white / black / random / alternate
- Middlegame and Endgame Training (unlocked after the first trainer game): random positions, never twice,
  no Elo change and no record
- Brilliant moves (!!), stats screen, saved games list and replays
- Design: 12 boards, 13 piece sets (also Real 3D and invisible), upload your own board (center-cropped,
  see-through squares on plain pictures) and pieces, delete them again
- Settings: sounds, last-move highlight, dark / light mode, background and button colors, 10 color themes;
  checked toggle buttons always have readable text
- Learn Chess (all pieces and rules with exercises), welcome tour with credits and GitHub link, fullscreen
- All 7 languages (same `lang/*.txt` files as the Windows version)
- Release package (`Chess-linux.tar.gz`) with Stockfish, the chess icon and a menu entry (`install.sh`)

- Tested on Ubuntu 26.04 (WSL2 with WSLg): release unpacked, `run.sh` (first start with `.venv`),
  `install.sh`, all tests, Stockfish, sounds and the app window

## Still to do

- Test on more Linux desktops: fonts (Segoe UI is replaced by the closest font found), fullscreen with
  different window managers, `run.sh` / `install.sh` on other distributions (Fedora, Arch, …)
- AppImage / .deb package (needs a Linux machine to build)
