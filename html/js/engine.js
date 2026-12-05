/* Simple built-in chess engine: alpha-beta search with quiescence search and piece-square tables.
   Port of windows/src/Engine.cs. Runs inside a Web Worker (engine-worker.js) so the page never
   freezes; used below 1320 Elo and whenever Stockfish can't be loaded. */
(function (root) {
  'use strict';
  var Rules = typeof require !== 'undefined' ? require('./rules.js') : root.Rules;
  var MATE = 100000, INF = 1000000;
  var VAL = [0, 100, 320, 330, 500, 900, 0];

  // Tables from White's point of view, first row = 8th rank
  var PAWN_T = [0, 0, 0, 0, 0, 0, 0, 0, 50, 50, 50, 50, 50, 50, 50, 50, 10, 10, 20, 30, 30, 20, 10, 10,
    5, 5, 10, 25, 25, 10, 5, 5, 0, 0, 0, 20, 20, 0, 0, 0, 5, -5, -10, 0, 0, -10, -5, 5,
    5, 10, 10, -20, -20, 10, 10, 5, 0, 0, 0, 0, 0, 0, 0, 0];
  var KNIGHT_T = [-50, -40, -30, -30, -30, -30, -40, -50, -40, -20, 0, 0, 0, 0, -20, -40,
    -30, 0, 10, 15, 15, 10, 0, -30, -30, 5, 15, 20, 20, 15, 5, -30, -30, 0, 15, 20, 20, 15, 0, -30,
    -30, 5, 10, 15, 15, 10, 5, -30, -40, -20, 0, 5, 5, 0, -20, -40, -50, -40, -30, -30, -30, -30, -40, -50];
  var BISHOP_T = [-20, -10, -10, -10, -10, -10, -10, -20, -10, 0, 0, 0, 0, 0, 0, -10,
    -10, 0, 5, 10, 10, 5, 0, -10, -10, 5, 5, 10, 10, 5, 5, -10, -10, 0, 10, 10, 10, 10, 0, -10,
    -10, 10, 10, 10, 10, 10, 10, -10, -10, 5, 0, 0, 0, 0, 5, -10, -20, -10, -10, -10, -10, -10, -10, -20];
  var ROOK_T = [0, 0, 0, 0, 0, 0, 0, 0, 5, 10, 10, 10, 10, 10, 10, 5, -5, 0, 0, 0, 0, 0, 0, -5,
    -5, 0, 0, 0, 0, 0, 0, -5, -5, 0, 0, 0, 0, 0, 0, -5, -5, 0, 0, 0, 0, 0, 0, -5,
    -5, 0, 0, 0, 0, 0, 0, -5, 0, 0, 0, 5, 5, 0, 0, 0];
  var QUEEN_T = [-20, -10, -10, -5, -5, -10, -10, -20, -10, 0, 0, 0, 0, 0, 0, -10,
    -10, 0, 5, 5, 5, 5, 0, -10, -5, 0, 5, 5, 5, 5, 0, -5, 0, 0, 5, 5, 5, 5, 0, -5,
    -10, 5, 5, 5, 5, 5, 0, -10, -10, 0, 5, 0, 0, 0, 0, -10, -20, -10, -10, -5, -5, -10, -10, -20];
  var KING_MID_T = [-30, -40, -40, -50, -50, -40, -40, -30, -30, -40, -40, -50, -50, -40, -40, -30,
    -30, -40, -40, -50, -50, -40, -40, -30, -30, -40, -40, -50, -50, -40, -40, -30,
    -20, -30, -30, -40, -40, -30, -30, -20, -10, -20, -20, -20, -20, -20, -20, -10,
    20, 20, 0, 0, 0, 0, 20, 20, 20, 30, 10, 0, 0, 10, 30, 20];
  var KING_END_T = [-50, -40, -30, -20, -20, -30, -40, -50, -30, -20, -10, 0, 0, -10, -20, -30,
    -30, -10, 20, 30, 30, 20, -10, -30, -30, -10, 30, 40, 40, 30, -10, -30,
    -30, -10, 30, 40, 40, 30, -10, -30, -30, -10, 20, 30, 30, 20, -10, -30,
    -30, -30, 0, 0, 0, 0, -30, -30, -50, -30, -30, -30, -30, -30, -30, -50];
  var TABLES = [null, PAWN_T, KNIGHT_T, BISHOP_T, ROOK_T, QUEEN_T, null];

  /* Evaluation from the point of view of the side to move. */
  function evaluate(p) {
    var phase = 0, i, v, t;
    for (i = 0; i < 64; i++) { t = Math.abs(p.b[i]); if (t >= 2 && t <= 5) phase += VAL[t]; }
    var kingT = phase <= 2600 ? KING_END_T : KING_MID_T, score = 0;
    for (i = 0; i < 64; i++) {
      v = p.b[i];
      if (v === 0) continue;
      t = Math.abs(v);
      var idx = v > 0 ? i : (7 - (i >> 3)) * 8 + (i & 7);
      var s = VAL[t] + (t === 6 ? kingT : TABLES[t])[idx];
      score += v > 0 ? s : -s;
    }
    return p.whiteToMove ? score : -score;
  }

  function Ctx(limitMs, stop, quiescence) {
    this.start = Date.now(); this.limit = limitMs; this.stop = stop || function () { return false; };
    this.quiescence = quiescence; this.aborted = false; this.nodes = 0;
  }
  Ctx.prototype.check = function () {
    this.nodes++;
    if ((this.nodes & 511) === 0 && (Date.now() - this.start > this.limit || this.stop())) this.aborted = true;
    return this.aborted;
  };

  function isCapture(p, m) { return p.b[m.to] !== 0 || m.promo !== 0 || (Math.abs(p.b[m.from]) === Rules.P && m.to === p.ep); }

  function order(p, ms) {
    function key(m) {
      var k = 0, victim = Math.abs(p.b[m.to]);
      if (victim) k += 1000 + victim * 10 - Math.abs(p.b[m.from]);
      if (m.promo === Rules.Q) k += 900;
      return k;
    }
    var keyed = ms.map(function (m, i) { return [key(m), i, m]; });
    keyed.sort(function (a, b) { return b[0] - a[0] || a[1] - b[1]; });   // stable, like Python's sort
    for (var i = 0; i < ms.length; i++) ms[i] = keyed[i][2];
  }

  function search(p, depth, alpha, beta, ply, c) {
    if (c.check()) return 0;
    if (depth <= 0) return c.quiescence ? quiesce(p, alpha, beta, ply, 0, c) : evaluate(p);
    var ms = Rules.legalMoves(p);
    if (!ms.length) return Rules.inCheck(p) ? -MATE + ply : 0;
    if (Rules.insufficientMaterial(p)) return 0;
    order(p, ms);
    for (var i = 0; i < ms.length; i++) {
      var s = -search(Rules.apply(p, ms[i]), depth - 1, -beta, -alpha, ply + 1, c);
      if (c.aborted) return 0;
      if (s >= beta) return s;
      if (s > alpha) alpha = s;
    }
    return alpha;
  }

  function quiesce(p, alpha, beta, ply, qd, c) {
    if (c.check()) return 0;
    var ms = Rules.legalMoves(p);
    if (!ms.length) return Rules.inCheck(p) ? -MATE + ply : 0;
    var stand = evaluate(p);
    if (stand >= beta) return stand;
    if (stand > alpha) alpha = stand;
    if (qd >= 6) return alpha;
    var caps = ms.filter(function (m) { return isCapture(p, m); });
    order(p, caps);
    for (var i = 0; i < caps.length; i++) {
      var s = -quiesce(Rules.apply(p, caps[i]), -beta, -alpha, ply + 1, qd + 1, c);
      if (c.aborted) return 0;
      if (s >= beta) return s;
      if (s > alpha) alpha = s;
    }
    return alpha;
  }

  // Random evaluation noise (in centipawns) by Elo; linear between these points
  var NOISE_ELO = [400, 600, 800, 1000, 1200, 1400], NOISE_CP = [400, 200, 80, 45, 20, 0];
  function noiseFor(elo) {
    if (elo <= NOISE_ELO[0]) return NOISE_CP[0];
    for (var i = 1; i < NOISE_ELO.length; i++) {
      if (elo <= NOISE_ELO[i]) {
        var t = (elo - NOISE_ELO[i - 1]) / (NOISE_ELO[i] - NOISE_ELO[i - 1]);
        return Math.round(NOISE_CP[i - 1] + t * (NOISE_CP[i] - NOISE_CP[i - 1]));
      }
    }
    return 0;
  }

  function randInt(rnd, a, b) { return a + Math.floor(rnd() * (b - a + 1)); }

  /* Best move at the given strength. Below ~1400 Elo the engine is weakened smoothly; above that it
     plays at its full (modest) strength. */
  function bestMove(p, elo, stop, rnd, limitMs) {
    rnd = rnd || Math.random;
    var ms = Rules.legalMoves(p);
    if (!ms.length) return null;
    var noise = noiseFor(elo), maxDepth, q;
    if (elo < 850) { maxDepth = 1; q = false; }
    else if (elo < 1100) { maxDepth = 2; q = true; }
    else if (elo < 1320) { maxDepth = 3; q = true; }
    else { maxDepth = 6; q = true; }
    var c = new Ctx(limitMs || 2500, stop, q);
    order(p, ms);
    var best = ms[0];
    for (var depth = 1; depth <= maxDepth; depth++) {
      var alpha = -INF, cur = best, first = true;
      ms.splice(ms.indexOf(best), 1);   // search the best move of the previous iteration first
      ms.unshift(best);
      for (var i = 0; i < ms.length; i++) {
        var a = noise > 0 ? -INF : alpha;
        var s = -search(Rules.apply(p, ms[i]), depth - 1, -INF, -a, 1, c);
        if (c.aborted) break;
        if (noise > 0) s += randInt(rnd, -noise, noise);
        if (first || s > alpha) { alpha = s; cur = ms[i]; first = false; }
      }
      if (c.aborted) { if (depth === 1 && !first) best = cur; break; }
      best = cur;
      if (alpha > MATE - 1000) break;   // mate found
    }
    return best;
  }

  /* Score (centipawns, side to move) of the best move, or of only the given move. */
  function analyze(p, only, depth) {
    var c = new Ctx(3000, null, true), ms = Rules.legalMoves(p);
    if (!ms.length) return Rules.inCheck(p) ? -MATE : 0;
    var best = -INF;
    for (var i = 0; i < ms.length; i++) {
      if (only && !Rules.sameMove(ms[i], only)) continue;
      var s = -search(Rules.apply(p, ms[i]), depth - 1, -INF, -best, 1, c);
      if (s > best) best = s;
    }
    return best === -INF ? 0 : best;
  }

  var Engine = { MATE: MATE, evaluate: evaluate, noiseFor: noiseFor, bestMove: bestMove, analyze: analyze };
  if (typeof module !== 'undefined' && module.exports) module.exports = Engine; else root.Engine = Engine;
})(typeof self !== 'undefined' ? self : this);
