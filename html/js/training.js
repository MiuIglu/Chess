/* Random, roughly balanced middlegame and endgame positions for training. Every position handed
   out is remembered, so none is ever given twice. Port of src/Training.cs.
   `an` is the engine service (Analysis in the page, a stand-in in the Node tests). */
(function (root) {
  'use strict';
  var node = typeof require !== 'undefined';
  var Rules = node ? require('./rules.js') : root.Rules;
  var Store = node ? require('./storage.js') : root.Store;
  var Trainer = node ? require('./trainer.js') : root.Trainer;
  var Position = Rules.Position;

  var FILE = 'training-positions.txt', REMEMBER_PER_TYPE = 1000;
  var MIDDLEGAME = Trainer.MIDDLEGAME, ENDGAME = Trainer.ENDGAME;

  function readLines() { return Store.readText(FILE).split(/\r?\n/); }
  function keyOf(line) { var bar = line.indexOf('|'); return (bar >= 0 ? line.substring(bar + 1) : line).trim(); }
  function loadUsed() {
    var s = {};
    readLines().forEach(function (l) { if (l.trim()) s[keyOf(l)] = true; });
    return s;
  }
  function markUsed(p, kind) {
    var prefix = kind === MIDDLEGAME ? 'M|' : 'E|';
    var lines = readLines().filter(function (l) { return l.trim(); });
    lines.push(prefix + Rules.repetitionKey(p));
    // forget the oldest of this type beyond the limit (old lines without a type count too)
    function mine(l) { return l.indexOf(prefix) === 0 || l.indexOf('|') < 0; }
    var count = lines.filter(mine).length, i = 0;
    while (i < lines.length && count > REMEMBER_PER_TYPE) {
      if (mine(lines[i])) { lines.splice(i, 1); count--; } else i++;
    }
    Store.writeText(FILE, lines.map(function (l) { return l + '\r\n'; }).join(''));
  }
  function rememberedCount(kind) {
    var prefix = kind === MIDDLEGAME ? 'M|' : 'E|';
    return readLines().filter(function (l) { return l.indexOf(prefix) === 0; }).length;
  }
  function isRemembered(p) { return !!loadUsed()[Rules.repetitionKey(p)]; }

  function evalPos(an, p) {
    if (an.available()) return an.evaluate([p], 0, null, 12).catch(function () { return an.builtinAnalyze(p, null, 2); });
    return an.builtinAnalyze(p, null, 2);
  }
  function candidates(an, h) {
    if (an.available()) return an.topMoves(h, h.length - 1, 5, 9).catch(function () { return an.builtinCandidates(h[h.length - 1]); });
    return an.builtinCandidates(h[h.length - 1]);
  }
  function clean(p) {
    var c = p.clone();
    c.lastFrom = c.lastTo = -1; c.lastPromo = 0; c.halfMoves = 0;
    return c;
  }
  function rr(rnd, n) { return Math.floor(rnd() * n); }

  /* An opening played by strong but randomly varied moves, 16-28 half-moves deep. */
  async function middlegame(an, rnd, cancelled) {
    rnd = rnd || Math.random;
    var used = loadUsed(), fallback = null;
    for (var attempt = 0; attempt < 25; attempt++) {
      if (cancelled && cancelled()) return null;
      var h = [Position.start()], plies = 16 + rr(rnd, 13), ok = true;
      for (var i = 0; i < plies; i++) {
        var c = await candidates(an, h);
        if (cancelled && cancelled()) return null;
        if (!c.length) { ok = false; break; }
        var margin = i < 6 ? 70 : 45;   // more variety in the opening
        var good = c.filter(function (e) { return e[1] >= c[0][1] - margin; }).map(function (e) { return e[0]; });
        h.push(Rules.apply(h[h.length - 1], good[rr(rnd, good.length)]));
        if (Rules.resultInHistory(h, h.length - 1) !== Rules.ONGOING) { ok = false; break; }
      }
      if (!ok) continue;
      var p = h[h.length - 1];
      if (Rules.inCheck(p)) continue;
      if (Rules.pieceMaterial(p, true) < 13 || Rules.pieceMaterial(p, false) < 13) continue;
      if (used[Rules.repetitionKey(p)]) continue;
      if (!fallback) fallback = p;
      if (Math.abs(await evalPos(an, p)) > 150) continue;
      markUsed(p, MIDDLEGAME);
      return clean(p);
    }
    if (fallback) { markUsed(fallback, MIDDLEGAME); return clean(fallback); }
    return Position.start();
  }

  // Endgame material sets (white | black), always balanced. Pawns are added separately.
  var ENDGAME_TYPES = [['R', 'R'], ['R', 'R'], ['RR', 'RR'], ['N', 'N'], ['B', 'B'], ['B', 'N'], ['N', 'B'],
    ['RN', 'RB'], ['RB', 'RN'], ['RN', 'RN'], ['RB', 'RB'], ['Q', 'Q'], ['BN', 'BN'],
    ['BB', 'BN'], ['BN', 'BB'], ['', ''], ['NN', 'BN'], ['R', 'BN']];

  async function endgame(an, rnd, cancelled) {
    rnd = rnd || Math.random;
    var used = loadUsed(), fallback = null;
    for (var attempt = 0; attempt < 80; attempt++) {
      if (cancelled && cancelled()) return null;
      var tp = ENDGAME_TYPES[rr(rnd, ENDGAME_TYPES.length)];
      var wp = 2 + rr(rnd, 4), bp = Math.max(1, Math.min(6, wp + rr(rnd, 3) - 1));
      if (tp[0] === '' && wp !== bp) bp = wp;   // pure pawn endings: equal pawns
      var p = place(rnd, tp[0], tp[1], wp, bp);
      if (!p) continue;
      if (Rules.inCheck(p) || Rules.result(p) !== Rules.ONGOING) continue;
      var other = p.clone();
      other.whiteToMove = !p.whiteToMove;
      if (Rules.inCheck(other)) continue;
      if (used[Rules.repetitionKey(p)]) continue;
      if (!fallback) fallback = p;
      if (Math.abs(await evalPos(an, p)) > 150) continue;
      markUsed(p, ENDGAME);
      return clean(p);
    }
    if (fallback) { markUsed(fallback, ENDGAME); return clean(fallback); }
    return Position.fromFen('8/5pk1/6p1/8/8/6P1/5PK1/8 w - -');
  }

  function place(rnd, white, black, wp, bp) {
    var p = new Position();
    p.whiteToMove = rr(rnd, 2) === 0;
    var free = [];
    for (var i = 0; i < 64; i++) free.push(i);
    var wk = take(rnd, free, 0, 7), bk, guard = 0;
    while (true) {
      bk = free[rr(rnd, free.length)];
      guard++;
      if (!(Math.abs((bk >> 3) - (wk >> 3)) <= 1 && Math.abs((bk & 7) - (wk & 7)) <= 1) || guard >= 100) break;
    }
    free.splice(free.indexOf(bk), 1);
    p.b[wk] = Rules.K; p.b[bk] = -Rules.K;
    if (!pawns(rnd, p, free, wp, true) || !pawns(rnd, p, free, bp, false)) return null;
    if (!pieces(rnd, p, free, white, true) || !pieces(rnd, p, free, black, false)) return null;
    p.inferCaptured();
    return p;
  }
  function take(rnd, free, minRow, maxRow) {
    var ok = free.filter(function (s) { return (s >> 3) >= minRow && (s >> 3) <= maxRow; });
    var s = ok[rr(rnd, ok.length)];
    free.splice(free.indexOf(s), 1);
    return s;
  }
  function pawns(rnd, p, free, count, white) {
    var files = [0, 1, 2, 3, 4, 5, 6, 7];
    for (var n = 0; n < count; n++) {
      if (!files.length) return false;
      var f = files[rr(rnd, files.length)];
      files.splice(files.indexOf(f), 1);
      var squares = free.filter(function (s) { var r = s >> 3; return (s & 7) === f && (white ? r >= 2 && r <= 6 : r >= 1 && r <= 5); });
      if (!squares.length) return false;
      var sq = squares[rr(rnd, squares.length)], sq2 = squares[rr(rnd, squares.length)];
      if (white ? (sq2 >> 3) > (sq >> 3) : (sq2 >> 3) < (sq >> 3)) sq = sq2;   // keep the less advanced pawn
      free.splice(free.indexOf(sq), 1);
      p.b[sq] = white ? Rules.P : -Rules.P;
    }
    return true;
  }
  function pieces(rnd, p, free, list, white) {
    var lastBishopColor = -1;
    for (var i = 0; i < list.length; i++) {
      var t = { N: Rules.N, B: Rules.B, R: Rules.R }[list[i]] || Rules.Q, sq = -1;
      for (var k = 0; k < 40; k++) {
        var s = free[rr(rnd, free.length)];
        if (t === Rules.B && lastBishopColor >= 0 && ((s >> 3) + (s & 7)) % 2 === lastBishopColor) continue;   // two bishops on different colors
        sq = s;
        break;
      }
      if (sq < 0) return false;
      if (t === Rules.B) lastBishopColor = ((sq >> 3) + (sq & 7)) % 2;
      free.splice(free.indexOf(sq), 1);
      p.b[sq] = white ? t : -t;
    }
    return true;
  }

  /* Has a middlegame turned into an endgame? (e.g. only rooks, or a knight each, are left) */
  function isEndgame(p) { return Rules.pieceMaterial(p, true) <= 10 && Rules.pieceMaterial(p, false) <= 10; }

  var Training = { FULL_GAME: Trainer.FULL_GAME, MIDDLEGAME: MIDDLEGAME, ENDGAME: ENDGAME, middlegame: middlegame,
    endgame: endgame, isEndgame: isEndgame, markUsed: markUsed, rememberedCount: rememberedCount,
    isRemembered: isRemembered, place: place };
  if (node && typeof module !== 'undefined') module.exports = Training; else root.Training = Training;
})(typeof self !== 'undefined' ? self : this);
