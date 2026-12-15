# Chess Offline – web / phone version

The same game as the Windows and Linux apps, in the browser: Play a Friend, Play the Computer (400–3200 Elo),
Openings, Personal Trainer with Middlegame and Endgame Training, Saved Games, Learn Chess, the welcome tour,
designs (also your own board and piece pictures), settings, stats, sounds and all 7 languages.
It is made of plain files (HTML, CSS, JavaScript) – no build step, no server, no internet needed.

## Two ways to use it

### 1. Online (GitHub Pages) – installable app

1. On GitHub: **Settings → Pages → Build and deployment → Source: Deploy from a branch**, branch `main`, folder `/ (root)`, Save.
2. After a minute the game is at `https://<user>.github.io/<repo>/html/`.
3. On a phone: open the link and choose **Add to Home Screen** (Safari) or **Install app** (Chrome / Edge).
   The service worker keeps every file, so the installed app also works without internet.

### 2. Offline – double-click `index.html`

Download **`Chess-Web.zip`** from the Releases page (next to `Chess.zip` for Windows), unzip it and double-click
`index.html`. Everything works from `file://`: the scripts are classic `<script>` tags, the translations, the font
and the engines are inside JavaScript files, and both engines start as Blob workers (no `fetch`, no modules).

Build the zip yourself (it goes to `release\Chess-Web.zip`, which is not stored in git):

```powershell
powershell -ExecutionPolicy Bypass -File html\make-zip.ps1
```

To try it from a local server instead: `python -m http.server 8123 --directory html` and open http://localhost:8123/.

## Your data

Games, settings, stats and the trainer's rating are stored **only in this browser** (`localStorage`, same text
formats as the desktop apps). Your own board and piece pictures are stored in the browser's IndexedDB.
Nothing is uploaded, and nothing of it is ever part of the repository. Clearing the site data in the browser resets everything.

## Engines

- **Built-in engine** (`js/engine.js`, port of `Engine.cs`) – for computer strengths below 1320 Elo and as a fallback.
- **Stockfish 19** as WebAssembly (`engine/`, GPLv3, see `engine/STOCKFISH-SOURCE.txt`) – for 1320 Elo and more,
  hints, the evaluation bar, the trainer's move judging and brilliant moves. If it can't start, the built-in engine takes over.

Both run in Web Workers, so the page never freezes.

## Files

```
index.html            the page (loads the scripts in a fixed order)
css/style.css         look and phone layout
js/rules.js           chess rules (port of Rules.cs)        js/engine.js     built-in engine
js/trainer.js         Personal Trainer rules                js/openings.js   opening book
js/training.js        middlegame / endgame positions        js/judge.js      move judging, brilliant moves
js/games.js           saved games and stats                 js/storage.js    localStorage
js/lang.js            translations                          js/analysis.js   Stockfish + engine workers
js/theme.js, gfx.js   boards, piece sets, drawing           js/sounds.js     synthesized sounds
js/ui.js, dialogs.js  buttons and dialogs                   js/welcome.js    welcome tour
js/learn.js           Learn Chess                           js/app.js        menu, game screen, saved games
js/data/              generated: translations, openings, engine worker, font (tools/build_data.py)
engine/               Stockfish (WASM) and stockfish-embed.js (generated, for file://)
fonts/                chess piece font (Noto Sans Symbols 2 subset, OFL)  icons/  app icons
sw.js, manifest.json  offline cache and install data (only used online)
tests/run.js          tests
```

After changing a translation in `../lang/*.txt`, an opening, `rules.js`, `engine.js` or `engine-worker.js`, run
`python html/tools/build_data.py` (the zip script does this too).

## Tests

```
node html/tests/run.js
```

Perft (start position 20 / 400 / 8902, Kiwipete 48 / 2039), engine, Personal Trainer rules (+6/+3/−1/−5/−10 per
move, +40/−40/+5 per game, Elo saved only after a finished game), translations (numbers kept in all 7 languages),
openings, saved games, stats, training positions, and that nothing needs `fetch` or modules (file://).

## Done / to do

Done: all screens and modes of the desktop apps, touch and phone layout, offline (PWA and double-click), Stockfish in the browser.

Ideas: an Android APK built from this folder (for example with PWABuilder / Bubblewrap or Capacitor).
