/* Tests of the web version without a browser:   node html/tests/run.js
   Rules (perft), built-in engine, Personal Trainer rules, translations, openings, saved games, stats
   and training positions. Player data stays in memory (nothing is written anywhere). */
'use strict';
var path = require('path');
var js = function (f) { return require(path.join(__dirname, '..', 'js', f)); };
var Rules = js('rules.js'), Engine = js('engine.js'), Store = js('storage.js'), Lang = js('lang.js');
var Trainer = js('trainer.js'), Openings = js('openings.js'), Games = js('games.js'), Training = js('training.js');
var Judge = js('judge.js');
var P = Rules.Position;

var tests = [], failed = 0, passed = 0;
function test(name, fn) { tests.push([name, fn]); }
function eq(a, b, msg) { if (a !== b) throw new Error((msg || '') + ' expected ' + JSON.stringify(b) + ' but got ' + JSON.stringify(a)); }
function ok(c, msg) { if (!c) throw new Error(msg || 'assertion failed'); }
function mv(p, a, b) {
  var m = Rules.legalMoves(p).filter(function (x) { return Rules.squareName(x.from) === a && Rules.squareName(x.to) === b; })[0];
  ok(m, 'illegal move ' + a + b);
  return Rules.apply(p, m);
}
/* engine service like Analysis in the page, but without Stockfish and without workers */
var builtinOnly = {
  available: function () { return false; },
  builtinAnalyze: function (p, m, d) { return Promise.resolve(Engine.analyze(p, m, d)); },
  builtinBest: function (p, elo) { return Promise.resolve(Engine.bestMove(p, elo, null, null, 500)); },
  builtinCandidates: function (p) { return Promise.resolve(Rules.legalMoves(p).map(function (m) { return [m, 0]; })); }
};
function seeded(seed) { return function () { seed = (seed * 1103515245 + 12345) & 0x7fffffff; return seed / 0x80000000; }; }

// ---------------------------------------------------------------- rules
test('perft start position 20 / 400 / 8902', function () {
  var p = P.start();
  eq(Rules.perft(p, 1), 20); eq(Rules.perft(p, 2), 400); eq(Rules.perft(p, 3), 8902);
});
test('perft Kiwipete 48 / 2039', function () {
  var p = P.fromFen('r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq -');
  eq(Rules.perft(p, 1), 48); eq(Rules.perft(p, 2), 2039);
});
test('perft position 3 (en passant, checks) 14 / 191 / 2812', function () {
  var p = P.fromFen('8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - -');
  eq(Rules.perft(p, 1), 14); eq(Rules.perft(p, 2), 191); eq(Rules.perft(p, 3), 2812);
});
test('FEN round trip', function () {
  var f = 'r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1';
  eq(P.fromFen(f).toFen(), f);
});
test('checkmate, stalemate, insufficient material', function () {
  var p = P.start();
  p = mv(p, 'f2', 'f3'); p = mv(p, 'e7', 'e5'); p = mv(p, 'g2', 'g4'); p = mv(p, 'd8', 'h4');
  eq(Rules.result(p), Rules.CHECKMATE);
  eq(Rules.result(P.fromFen('7k/5Q2/6K1/8/8/8/8/8 b - -')), Rules.STALEMATE);
  eq(Rules.result(P.fromFen('8/8/4k3/8/8/3BK3/8/8 w - -')), Rules.INSUFFICIENT_MATERIAL);
});
test('threefold repetition', function () {
  var h = [P.start()];
  ['g1f3', 'g8f6', 'f3g1', 'f6g8', 'g1f3', 'g8f6', 'f3g1', 'f6g8'].forEach(function (s) {
    h.push(mv(h[h.length - 1], s.substring(0, 2), s.substring(2)));
  });
  eq(Rules.resultInHistory(h, h.length - 1), Rules.REPETITION);
  eq(Rules.resultInHistory(h, 4), Rules.ONGOING);
});
test('castling, en passant and promotion', function () {
  var p = mv(P.fromFen('r3k2r/8/8/8/8/8/8/R3K2R w KQkq -'), 'e1', 'g1');
  eq(p.b[61], Rules.R); eq(p.b[63], 0); ok(!p.wk && !p.wq);
  p = mv(P.fromFen('4k3/3p4/8/4P3/8/8/8/4K3 b - -'), 'd7', 'd5');
  var before = p.capturedByWhite[Rules.P];
  p = mv(p, 'e5', 'd6');
  eq(p.b[Rules.squareOf('d5')], 0); eq(p.capturedByWhite[Rules.P], before + 1);
  p = mv(P.fromFen('8/4P3/8/8/8/8/k7/4K3 w - -'), 'e7', 'e8');
  eq(p.b[4], Rules.Q);
});
test('short algebraic notation', function () {
  var p = P.start();
  eq(Rules.san(p, Rules.legalMoves(p).filter(function (m) { return Rules.squareName(m.from) === 'g1' && Rules.squareName(m.to) === 'f3'; })[0]), 'Nf3');
  var q = P.fromFen('6k1/5ppp/8/8/8/8/8/R5K1 w - -');
  eq(Rules.san(q, Rules.legalMoves(q).filter(function (m) { return Rules.squareName(m.to) === 'a8'; })[0]), 'Ra8#');
});

// ---------------------------------------------------------------- engine
test('built-in engine finds mate in one', function () {
  var p = P.fromFen('6k1/5ppp/8/8/8/8/8/R5K1 w - -');
  var m = Engine.bestMove(p, 1400, null, null, 3000);
  eq(Rules.squareName(m.from) + Rules.squareName(m.to), 'a1a8');
});
test('built-in engine takes a free queen', function () {
  var p = P.fromFen('4k3/8/8/3q4/8/8/3R4/4K3 w - -');
  var m = Engine.bestMove(p, 1400, null, null, 3000);
  eq(Rules.squareName(m.to), 'd5');
});
test('engine noise by Elo', function () {
  eq(Engine.noiseFor(400), 400); eq(Engine.noiseFor(1400), 0); eq(Engine.noiseFor(700), 140);
});

// ---------------------------------------------------------------- Personal Trainer
test('trainer: Elo change per move +6/+3/-1/-5/-10 and per result +40/-40/+5', function () {
  eq(Trainer.deltaForMove(0), 6); eq(Trainer.deltaForMove(20), 6); eq(Trainer.deltaForMove(21), 3);
  eq(Trainer.deltaForMove(50), 3); eq(Trainer.deltaForMove(51), -1); eq(Trainer.deltaForMove(100), -1);
  eq(Trainer.deltaForMove(101), -5); eq(Trainer.deltaForMove(250), -5); eq(Trainer.deltaForMove(251), -10);
  eq(Trainer.deltaForResult(1), 40); eq(Trainer.deltaForResult(-1), -40); eq(Trainer.deltaForResult(0), 5);
  eq(Trainer.qualityName(10), 'Excellent move!'); eq(Trainer.qualityName(300), 'Blunder');
  eq(Trainer.loss(5000, -5000), 2000); eq(Trainer.loss(10, 40), 0);
  eq(Trainer.clamp(100), 400); eq(Trainer.clamp(5000), 3200);
});
test('trainer: Elo is saved only when a full game is finished', function () {
  Store.clearMemory(); Lang.use('en');
  var g = new Trainer.TrainerGame(Trainer.FULL_GAME);
  g.start();
  eq(g.elo, 800);
  var r = g.moveJudged(10);
  eq(r.delta, 6); eq(g.elo, 806);
  eq(Trainer.TrainerProfile.load().elo, 800, 'not saved during the game');
  g.moveJudged(300);
  eq(g.elo, 796);
  eq(Trainer.TrainerProfile.load().elo, 800);
  var box = g.finish(1, 'Checkmate! You win!');
  eq(Trainer.TrainerProfile.load().elo, 836, 'saved at the end: 800 + 6 - 10 + 40');
  eq(box.eloBefore, 800); eq(box.eloAfter, 836);
  ok(box.reason.indexOf('Your moves: −4') === 0, box.reason);
  var prof = Trainer.TrainerProfile.load();
  eq(prof.games, 1); eq(prof.wins, 1);
  eq(g.finish(1, 'x'), null, 'scored only once');
});
test('trainer: an unfinished game does not change the Elo', function () {
  Store.clearMemory();
  var g = new Trainer.TrainerGame(Trainer.FULL_GAME);
  g.start();
  g.moveJudged(0); g.moveJudged(0);
  eq(g.elo, 812);
  eq(Trainer.TrainerProfile.load().elo, 800);
  eq(Trainer.TrainerProfile.load().games, 0);
});
test('trainer: middlegame / endgame training gives no Elo and no record', function () {
  Store.clearMemory();
  [Trainer.MIDDLEGAME, Trainer.ENDGAME].forEach(function (kind) {
    var g = new Trainer.TrainerGame(kind);
    g.start();
    var r = g.moveJudged(0);
    eq(r.delta, 0); eq(g.elo, 800);
    var box = g.finish(1, 'Checkmate! You win!');
    eq(box.reason, null);
    ok(box.box.indexOf('Your rating stays at 800 Elo') >= 0);
    var prof = Trainer.TrainerProfile.load();
    eq(prof.elo, 800); eq(prof.games, 0); eq(prof.wins, 0);
  });
});
test('trainer: draw +5, loss -40, record', function () {
  Store.clearMemory();
  var g = new Trainer.TrainerGame(); g.start(); g.finish(0, 'Draw');
  eq(Trainer.TrainerProfile.load().elo, 805);
  g = new Trainer.TrainerGame(); g.start(); g.finish(-1, 'Loss');
  var p = Trainer.TrainerProfile.load();
  eq(p.elo, 765); eq(p.draws, 1); eq(p.losses, 1); eq(p.games, 2);
});
test('trainer: color choice white / black / random / alternate', function () {
  Store.clearMemory();
  var p = Trainer.TrainerProfile.load();
  eq(p.colorChoice, 3);
  eq(p.takeNextColor(), true); eq(p.takeNextColor(), false); eq(p.takeNextColor(), true);
  p.colorChoice = 0; eq(p.takeNextColor(), true);
  p.colorChoice = 1; eq(p.takeNextColor(), false);
  p.colorChoice = 2; eq(p.takeNextColor(function () { return 0.2; }), true); eq(p.takeNextColor(function () { return 0.7; }), false);
  p.colorChoice = 3; p.save();
  var g = new Trainer.TrainerGame(); eq(g.start(), false, 'alternating is remembered');
  g = new Trainer.TrainerGame(); eq(g.start(), true);
});
test('trainer: profile is saved in the Windows format', function () {
  Store.clearMemory();
  var p = Trainer.TrainerProfile.load(); p.elo = 1234; p.colorChoice = 1; p.showIntro = false; p.save();
  var text = Store.readText('trainer.txt');
  ok(text.indexOf('Elo: 1234\r\n') >= 0 && text.indexOf('Color: black') >= 0 && text.indexOf('ShowIntro: no') >= 0, text);
  var q = Trainer.TrainerProfile.load();
  eq(q.elo, 1234); eq(q.colorChoice, 1); eq(q.showIntro, false);
});
test('computer win bonus: +40 for every full 400 Elo above your rating', function () {
  eq(Trainer.computerWinBonus(1200, 800), 40); eq(Trainer.computerWinBonus(1100, 800), 0);
  eq(Trainer.computerWinBonus(2000, 800), 120); eq(Trainer.computerWinBonus(400, 800), 0);
});

// ---------------------------------------------------------------- translations
test('all 7 languages load', function () {
  Lang.CODES.slice(1).forEach(function (c) { Lang.use(c); ok(Object.keys(Lang.exact).length > 100, c); });
  Lang.use('en');
});
test('numbers in every column match (placeholders)', function () {
  Lang.lines().forEach(function (line) {
    if (!line || line[0] === '#') return;
    var cols = line.split('¦'), n = Lang.normalize(cols[0])[1].length;
    cols.slice(1).forEach(function (c) { if (c) eq(Lang.normalize(c)[1].length, n, line.substring(0, 60)); });
  });
});
test('every line has all 7 columns', function () {
  Lang.lines().forEach(function (line) {
    if (!line || line[0] === '#') return;
    eq(line.split('¦').length, 7, line.substring(0, 60));
  });
});
test('known texts, numbers as placeholders, unknown stays English', function () {
  Lang.use('de');
  eq(Lang.t('New Game'), 'Neues Spiel');
  var t = Lang.t('Checkmate! You win!');
  ok(t !== 'Checkmate! You win!', 'translated');
  eq(Lang.t('Chess – playing the computer (2400 Elo)'), 'Schach – gegen den Computer (2400 Elo)');
  eq(Lang.t('Personal Trainer\n1234 Elo'), 'Persönlicher Trainer\n1234 Elo');
  var b = Lang.f('Move {0} of {1}', 3, 10);
  ok(b !== 'Move 3 of 10' && b.indexOf('3') >= 0 && b.indexOf('10') >= 0, b);
  eq(Lang.t('zz not a real text zz'), 'zz not a real text zz');
  Lang.use('en');
  eq(Lang.t('New Game'), 'New Game');
});
test('language choice is saved in the browser storage', function () {
  Store.clearMemory();
  ok(!Lang.isChosen());
  Lang.setLanguage('it');
  eq(Store.readText('language.txt'), 'it');
  ok(Lang.isChosen());
  Lang.use('en');
});

// ---------------------------------------------------------------- openings
test('all openings: every line is legal and complete', function () {
  ok(Openings.ALL.length >= 50, 'number of openings ' + Openings.ALL.length);
  Openings.ALL.forEach(function (o) {
    o.lines.forEach(function (line) {
      var p = P.start(), sans = Openings.lineMoves(line).split(/\s+/);
      sans.forEach(function (s) {
        var m = Openings.parseSan(p, s);
        ok(m, o.name + ' / ' + line + ': ' + s);
        p = Rules.apply(p, m);
      });
    });
  });
});
test('opening book and first moves', function () {
  var caro = Openings.BLACK.filter(function (o) { return o.name === 'Caro-Kann Defense'; })[0];
  eq(caro.yourFirstMove(), 'e4');
  var p = mv(P.start(), 'e2', 'e4');
  var bm = caro.bookMove(p, function () { return 0; });
  eq(Rules.squareName(bm[0].to), 'c6');
  ok(caro.planMoves(p).length > 0);
  var white = Openings.WHITE[0];
  ok(white.computerWhite && white.bookMove(P.start(), Math.random));
});

// ---------------------------------------------------------------- saved games and stats
test('saved games: same text format, replay with brilliant marks', function () {
  Store.clearMemory();
  var g = new Games.SavedGame();
  g.name = 'Test'; g.opponent = 'Friend'; g.result = 'unfinished';
  var h = [P.start()];
  h.push(mv(h[0], 'e2', 'e4')); h.push(mv(h[1], 'e7', 'e5'));
  g.moves = h.slice(1).map(function (x) { return Rules.Move(x.lastFrom, x.lastTo, x.lastPromo); });
  g.brilliant = [2];
  Games.save(g);
  var all = Games.allGames();
  eq(all.length, 1); eq(all[0].name, 'Test');
  ok(Games.serialize(all[0]).indexOf('Chess game v1\r\nName: Test\r\n') === 0);
  var r = Games.replay(all[0]);
  eq(r.length, 3); ok(r[2].brilliant && !r[1].brilliant);
  Games.remove(all[0]);
  eq(Games.allGames().length, 0);
});
test('a game file of the Windows version can be read', function () {
  var text = 'Chess game v1\r\nName: Old\r\nOpponent: Computer 1200 (you: White)\r\nDate: 2025-03-01 12:30:00\r\n' +
    'Result: Checkmate – White wins\r\nView: white\r\nMoves: 52-36 12-28 61-34 1-18 59-31 6-21 31-13\r\nBrilliant: \r\n';
  var g = Games.parse(text, 'x');
  eq(g.moves.length, 7);
  var h = Games.replay(g);
  eq(Rules.result(h[h.length - 1]), Rules.CHECKMATE);
});
test('stats: parse and save in the Windows format', function () {
  Store.clearMemory(); Games.PlayerStats.resetCache();
  var s = Games.PlayerStats.current();
  s.addComputerGame(1200, 1); s.addComputerGame(1200, 1); s.addComputerGame(1600, -1); s.addComputerGame(800, 0);
  s.whiteGames = 2; s.brilliant = 3; s.save();
  Games.PlayerStats.resetCache();
  var t = Games.PlayerStats.current();
  eq(t.totalCpuWins(), 2); eq(t.totalCpuLosses(), 1); eq(t.winsAt(1200), 2); eq(t.brilliant, 3);
  eq(t.favoriteColor(), 'White');
  ok(Store.readText('stats.txt').indexOf('CpuWins 1200: 2\r\n') >= 0);
});

// ---------------------------------------------------------------- training positions and brilliance helpers
test('endgame training: balanced material, legal, never the same twice', async function () {
  Store.clearMemory();
  var rnd = seeded(7), keys = {};
  for (var i = 0; i < 6; i++) {
    var p = await Training.endgame(builtinOnly, rnd);
    eq(Rules.result(p), Rules.ONGOING);
    ok(!Rules.inCheck(p));
    ok(Rules.kingSquare(p, true) >= 0 && Rules.kingSquare(p, false) >= 0);
    var k = Rules.repetitionKey(p);
    ok(!keys[k], 'repeated position'); keys[k] = true;
    ok(Training.isRemembered(p));
  }
  eq(Training.rememberedCount(Trainer.ENDGAME), 6);
});
test('middlegame training: 16-28 plies, enough pieces', async function () {
  Store.clearMemory();
  var p = await Training.middlegame(builtinOnly, seeded(3));
  ok(Rules.pieceMaterial(p, true) >= 13 && Rules.pieceMaterial(p, false) >= 13);
  eq(p.lastFrom, -1);
  eq(Training.rememberedCount(Trainer.MIDDLEGAME), 1);
  ok(!Training.isEndgame(P.start()));
  ok(Training.isEndgame(P.fromFen('4k3/pp3ppp/8/8/8/8/PP3PPP/R3K3 w - -')));
});
test('trainer move judging with the built-in engine', async function () {
  var h = [P.fromFen('4k3/8/8/3q4/8/8/3R4/4K3 w - -')];
  h.push(mv(h[0], 'd2', 'd5'));
  eq(await Judge.moveLoss(builtinOnly, h, 0), 0, 'taking the queen is the best move');
  var h2 = [h[0], mv(h[0], 'd2', 'a2')];
  ok(await Judge.moveLoss(builtinOnly, h2, 0) > 250, 'missing the queen is a blunder');
});
test('sacrifice size (static exchange)', function () {
  var before = P.fromFen('4k3/8/5p2/8/8/8/8/3QK3 w - -');
  var after = mv(before, 'd1', 'd8');   // a free queen? no: d8 is next to the king
  ok(Judge.sacrificeSize(before, after) >= 800);
  var quiet = mv(P.start(), 'e2', 'e4');
  eq(Judge.sacrificeSize(P.start(), quiet), 0);
});

// ---------------------------------------------------------------- works from file:// (double-clicked index.html)
var fs = require('fs'), HTML = path.join(__dirname, '..');
function read(f) { return fs.readFileSync(path.join(HTML, f), 'utf8'); }
function pageScripts() {
  return Array.from(read('index.html').matchAll(/<script\s+src="([^"]+)"><\/script>/g)).map(function (m) { return m[1]; });
}
test('file://: index.html uses only classic scripts that exist', function () {
  var html = read('index.html'), scripts = pageScripts();
  ok(!/type="module"/.test(html), 'no ES modules');
  ok(!/rel="manifest"/.test(html), 'manifest only added on http(s) (app.js)');
  ok(scripts.length >= 20, 'scripts found');
  scripts.forEach(function (s) { ok(fs.existsSync(path.join(HTML, s)), s + ' missing'); });
  ['js/data/lang-data.js', 'js/data/worker-src.js', 'js/data/font-data.js'].forEach(function (s) { ok(scripts.indexOf(s) >= 0, s + ' not loaded'); });
});
test('file://: no code path needs fetch, XHR or import', function () {
  pageScripts().forEach(function (s) {
    var code = read(s).replace(/\/\*[\s\S]*?\*\//g, '').replace(/^\s*\/\/.*$/gm, '');
    if (s.indexOf('js/data/') === 0) code = code.replace(/"(?:[^"\\]|\\.)*"/g, '""');   // generated strings (worker source)
    ok(!/\bfetch\s*\(/.test(code), s + ' uses fetch');
    ok(!/XMLHttpRequest/.test(code), s + ' uses XMLHttpRequest');
    ok(!/\bimport\s*\(|^\s*import\s/m.test(code), s + ' uses import');
  });
  var an = read('js/analysis.js'), app = read('js/app.js');
  ok(/FILE \? embeddedStockfish\(\)/.test(an), 'Stockfish from a Blob on file://');
  ok(/ENGINE_WORKER_SRC \? new Worker\(blobUrl/.test(an), 'built-in engine from a Blob');
  ok(/\^https\?:\$\/\.test\(location\.protocol\)/.test(app), 'service worker only on http(s)');
});
test('file://: generated worker, font and Stockfish files are up to date', function () {
  var sandbox = {};
  new Function('self', read('js/data/worker-src.js'))(sandbox);
  ['rules.js', 'engine.js', 'engine-worker.js'].forEach(function (f) { ok(sandbox.ENGINE_WORKER_SRC.indexOf(read('js/' + f)) >= 0, f + ' changed – run tools/build_data.py'); });
  new Function('self', read('js/data/font-data.js'))(sandbox);
  eq(Buffer.from(sandbox.CHESS_FONT_B64, 'base64').length, fs.statSync(path.join(HTML, 'fonts', 'chess-glyphs.ttf')).size);
  new Function('self', read('engine/stockfish-embed.js'))(sandbox);
  eq(sandbox.STOCKFISH_JS, read('engine/stockfish-19-lite-single.js'));
  eq(Buffer.from(sandbox.STOCKFISH_WASM_B64, 'base64').length, fs.statSync(path.join(HTML, 'engine', 'stockfish-19-lite-single.wasm')).size);
});
test('service worker caches every file of the page', function () {
  var sw = read('sw.js'), files = JSON.parse('[' + sw.match(/var FILES = \[([\s\S]*?)\];/)[1].replace(/'/g, '"') + ']');
  files.forEach(function (f) { if (f !== './') ok(fs.existsSync(path.join(HTML, f)), f + ' missing'); });
  pageScripts().forEach(function (s) { ok(files.indexOf(s) >= 0, s + ' not cached'); });
});

// ---------------------------------------------------------------- run
(async function () {
  var t0 = Date.now();
  for (var i = 0; i < tests.length; i++) {
    try { await tests[i][1](); passed++; console.log('  ok    ' + tests[i][0]); }
    catch (e) { failed++; console.log('  FAIL  ' + tests[i][0] + '\n        ' + (e && e.stack || e)); }
  }
  console.log('\n' + passed + ' passed, ' + failed + ' failed  (' + ((Date.now() - t0) / 1000).toFixed(1) + ' s)');
  process.exit(failed ? 1 : 0);
})();
