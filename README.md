# Chess


https://github.com/user-attachments/assets/e149da14-cb75-47d0-9709-2669d0aa0dce



A small, offline chess game for **Windows** and **Linux**. Play against a friend on the same computer or against the computer, from 400 to 3200 Elo (with Stockfish). You can save your games and replay them move by move.

- `windows/` – the Windows app (C#, runs on Windows 10 and 11 without installing anything)
- `linux/` – the Linux version (Python + PySide6), with the same screens, modes and look. It also runs on Windows and macOS.
- `lang/` – the translations (7 languages), shared by both versions

![Game](docs/game.png)

![Design: 3D pieces on the green board](docs/themes.png)

## Features

- **Full chess rules**: castling, en passant, promotion (you pick the piece), check, checkmate, stalemate and draw by insufficient material
- **Play a friend (1 vs 1)** on one computer
- **Play the computer** with 15 strength levels from **400 to 3200 Elo**
  - 400–1200: built-in engine (deliberately weakened)
  - 1400–3000: [Stockfish](https://stockfishchess.org) limited to that Elo (`UCI_LimitStrength`)
  - 3200: Stockfish at full strength
  - Choose White, Black or a random color. If you play Black, the board is flipped.
- **Openings**: practise 57 famous openings – the computer plays their real lines
- **Personal Trainer**: an opponent that adapts to you
  - Starts at 800 Elo. Every move you make is checked by Stockfish: excellent +6, good +3, inaccuracy −1, mistake −5, blunder −10
  - Winning a game raises its rating by 40, losing lowers it by 40, a draw gives +5
  - The rating is only saved when a game is finished. Your record (wins / draws / losses) is saved too, so it keeps adapting from game to game
  - Choose your color: White, Black, random or alternating. There are no take-backs against the trainer.
- **Middlegame and Endgame Training** unlock after your first finished game against the Personal Trainer (they don't change your rating)
- **Middlegame Training**: start in a random middlegame against your Personal Trainer
  - The position comes from an opening played by Stockfish, which picks randomly among its best moves for 16–28 half-moves, so the opening is over and some pieces may already be traded. Only roughly balanced positions are used.
  - Once only a few pieces are left (e.g. just rooks, or a knight each), you can finish the training (with a final evaluation) or play on to the end
- **Endgame Training**: start in a random, roughly balanced endgame against your Personal Trainer, e.g. rook vs rook, knight vs bishop or two rooks each, plus pawns
- Training positions **never repeat**: every position you were given is remembered
- Draws by **stalemate, threefold repetition, the 50-move rule and insufficient material**
- **Learn Chess**: how every piece moves and the special rules, with exercises
- **Design**: click the brush button (top left) to choose from **12 boards** (incl. wood and marble) and **13 piece sets** (incl. **3D Real** – pieces ray-traced in real 3D, seen slightly from above, with light and shine –, 3D, 3D Glossy, 3D Gold & Silver, Blue & Red, Wood, Glass, Neon – and **Invisible**, for playing blindfold). Everything is drawn by the program itself – no image files. You can also upload your own board and pieces.
- **Dark and light mode**: one button in the settings switches the whole app between a black and a white look
- **Color themes**: 10 ready-made palettes (Classic Dark, Classic Light, Blue, Forest, Graphite, Sunshine, Ocean, Rose, Sunset, Mint) – one click in Settings → Colors → Color theme
- **Your own colors**: in Settings → Colors pick any background color and a color for each group of buttons from a large palette (text adapts automatically)
- **Settings** (gear button): sound when a king is in check, sound when a piece is captured, and highlighting the square the last move went to – each can be switched off. Sounds are synthesized by the program, no sound files.
- **Brilliant moves (!!)**: when you play a real sacrifice that Stockfish confirms is the best move (and you weren't already winning anyway), the move gets a "!!" badge on the board, in every mode and in saved games
- **Captured pieces** for each side, plus the material lead (+1, +2, …) using the standard piece values (Q 9, R 5, B/N 3, P 1)
- **Review** earlier moves without changing the game, or **Undo/Redo** moves
- **Save games**, then open them from **Saved Games** and replay them move by move
- Click-to-move or drag & drop, highlighted legal moves, last move and check
- **7 languages**: English, Deutsch, Français, Español, Italiano, Türkçe, Русский

| Start screen | Personal Trainer | Computer settings |
|---|---|---|
| ![Menu](docs/menu.png) | ![Personal Trainer](docs/trainer.png) | ![Computer settings](docs/computer-setup.png) |

## Windows

### Download and play

Download `Chess.zip` from the [Releases](../../releases) page, unzip it and start `Chess.exe`.
It runs on Windows 10 and 11 without installing anything (it uses the .NET Framework that ships with Windows).

### Build it yourself

You don't need Visual Studio. The C# compiler that comes with Windows is enough.

```powershell
git clone https://github.com/MiuIglu/chess.git
cd chess\windows
.\get-stockfish.ps1    # optional: downloads Stockfish into .\engine (about 80 MB)
.\build.ps1            # creates Chess.exe
.\Chess.exe
```

Run the tests (perft move-generation tests, engine and save/load checks):

```powershell
.\build.ps1 -Test
```

If PowerShell refuses to run the scripts, allow local scripts for the current session first:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
```

Without Stockfish the game still works. All levels then use the built-in engine.

### Release files

All release files go into one folder, `release\` in the repository (not stored in git):

| File | Built by |
|---|---|
| `release\Chess.zip` (Windows) | `windows\make-release.ps1` |
| `release\Chess-linux.tar.gz` (Linux) | `linux\build_release.py --test` |
| `release\Chess-Web.zip` (web / phone) | `html\make-zip.ps1` |
| `release\Chess-Android.apk` (Android) | `android\make-apk.ps1` (see [Android app](#android-app)) |

`make-releases.ps1` in the repository folder builds the first three at once (with the tests). Upload them to a GitHub release.

## Linux

Download `Chess-linux.tar.gz` from the [Releases](../../releases) page (Stockfish included), then:

```sh
tar xzf Chess-linux.tar.gz
cd Chess-linux
sh install.sh      # optional: adds Chess with its icon to your application menu
sh run.sh
```

`run.sh` installs PySide6 (and the optional numpy) on the first start. From the source code:
`cd chess/linux` and `sh run.sh`. Build the release yourself with `python3 build_release.py --test`.
More in [linux/README.md](linux/README.md).

## Web / phone version

The same game in the browser – also on phones and tablets (touch, portrait and landscape):

- **Online:** https://miuiglu.github.io/Chess/html/
  In Chrome / Edge / Safari you can install it ("Add to Home Screen" / "Install app"); after the first visit it works offline.
- **Offline without installing:** download `Chess-Web.zip` from the [Releases](../../releases) page, unzip it and
  double-click `index.html`. No server and no internet needed.

Stockfish runs as WebAssembly in the browser. Games and settings stay in the browser (local storage) – nothing is uploaded.
More in [html/README.md](html/README.md).

## Android app

**Chess Offline** as a real Android app (APK, no Play Store), fully offline – Stockfish included.

**Install:** on the phone, open the [Releases](../../releases) page and download `Chess-Android.apk`. Open it;
Android asks to allow "Install unknown apps" for your browser / file manager – allow it once, then tap *Install*.
Updates: install the newer APK over the old one (games and settings are kept).

**Build it yourself** (Windows, no admin rights needed): the web version from `html/` is packed with
[Capacitor](https://capacitorjs.com) (`android/`, native project in `android/native`).

1. Put the tools into `%USERPROFILE%\AndroidDev` (or pass `-ToolsDir`):
   - JDK 21 (Eclipse Temurin zip from adoptium.net) → `AndroidDev\jdk-21…`
   - Node.js LTS (Windows x64 zip from nodejs.org) → `AndroidDev\node-v…-win-x64`
   - Android SDK command-line tools (developer.android.com/studio#command-tools) → `AndroidDev\sdk\cmdline-tools\latest`,
     then `sdkmanager install platform-tools build-tools/37.0.0 platforms/android-37.0`
2. Once: `android\make-apk.ps1 -CreateKeystore` – creates the signing key, after that just `android\make-apk.ps1`.
   Optional: `-VersionName 1.1 -VersionCode 2` (raise the code for every release, otherwise Android won't update).

The script copies `html/` into the app, makes the app icon and splash screen from `html/icons`, builds a signed
release APK, copies it to `release\Chess-Android.apk` and checks it with `apksigner` and `aapt`.

**Signing key – never in the repository:** keystore and passwords are in `%APPDATA%\Chess-signing`
(`chess-release.jks` + `signing.properties`; ignored in `.gitignore`). **Back up this folder.** Without it you
can't publish updates that install over the existing app (users would have to uninstall first and lose their games).

## Keyboard shortcuts

| Key | Action |
|---|---|
| ← / → | Review the previous / next move |
| Home / End (or Esc) | Go to the start / back to the current position |
| Ctrl+Z / Ctrl+Y | Undo / redo a move |
| Ctrl+S | Save the game |
| F11 | Fullscreen on / off |

## Where are games saved?

Your games, settings and trainer rating are stored in `%APPDATA%\Chess` (Windows) or `~/.config/Chess` (Linux) – never in the program folder. Saved games are small text files in the `Games` folder. The Personal Trainer's rating is stored in `trainer.txt`; delete that file to reset the trainer to 800 Elo.

## Project structure

```
lang/                  translations (shared by both versions)
docs/                  screenshots
windows/src/           the Windows app (C#)
  Rules.cs             chess rules and move generation
  Engine.cs            built-in engine (alpha-beta search)
  Stockfish.cs         talks to stockfish.exe via the UCI protocol
  Storage.cs           saving and loading games
  Trainer.cs           Personal Trainer: rating rules and move judging
  MainForm.cs          screens, board and buttons
  Dialogs.cs           promotion, save, design, settings and computer-settings dialogs
  Program.cs           entry point, piece drawing and app icon
  Theme.cs             boards and piece sets (colors, textures, styles)
  Render3D.cs          small ray tracer for the "3D Real" pieces
  Sounds.cs            synthesized check and capture sounds
  Learn.cs, Welcome.cs Learn Chess and the welcome tour
windows/tests/Tests.cs tests
windows/build.ps1      build script
linux/chess_app.py     the Linux version (Python), see linux/README.md
linux/chess/           its modules (same names as the C# files)
linux/tests/           its tests
html/                  the web / phone version (HTML + JavaScript), see html/README.md
android/               Android app (Capacitor wrapper around html/), make-apk.ps1 builds the APK
```

## License

This project is licensed under the [MIT License](LICENSE).

Stockfish is **not** part of the Windows and Linux sources; only the web version contains its WebAssembly build in `html/engine/` (unchanged from the npm package `stockfish@19.0.1`, license and source links in `html/engine/Copying.txt` and `html/engine/STOCKFISH-SOURCE.txt`). Stockfish is free software licensed under the GNU GPL v3 and is developed by the [Stockfish developers](https://github.com/official-stockfish/Stockfish). `windows/get-stockfish.ps1` downloads the official release. When you share a build that includes `stockfish.exe`, include its license (`windows/engine/Copying.txt`) and a link to the Stockfish source code.
