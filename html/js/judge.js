/* Judging moves: centipawn loss for the Personal Trainer (Trainer.cs), brilliant moves (Brilliance.cs)
   and the computer's moves in the opening phase (MainForm.cs). `an` = engine service. */
(function (root) {
  'use strict';
  var node = typeof require !== 'undefined';
  var Rules = node ? require('./rules.js') : root.Rules;
  var Trainer = node ? require('./trainer.js') : root.Trainer;

  /* Centipawn loss of the move that led from history[idx] to history[idx + 1]. */
  async function moveLoss(an, history, idx) {
    var nxt = history[idx + 1], played = Rules.Move(nxt.lastFrom, nxt.lastTo, nxt.lastPromo);
    if (an.available()) {
      try {
        var best = await an.evaluate(history, idx, null, 10);
        var mine = await an.evaluate(history, idx, [played], 10);
        return Trainer.loss(best, mine);
      } catch (e) { /* fall back to the built-in engine */ }
    }
    var b = await an.builtinAnalyze(history[idx], null, 2);
    var m = await an.builtinAnalyze(history[idx], played, 2);
    return Trainer.loss(b, m);
  }

  // ----- brilliant moves (!!): a real sacrifice that Stockfish confirms is (one of) the best moves,
  // played in a position that was not already won anyway.
  var VAL = [0, 100, 300, 300, 500, 900, 0];
  var MIN_SACRIFICE = 200, MAX_LOSS = 15, MIN_SCORE_AFTER = 30, MAX_ALTERNATIVE = 500, DEPTH = 14;

  /* Static exchange evaluation: material the side to move wins by capturing on sq (>= 0). */
  function see(p, sq) {
    var target = VAL[Math.abs(p.b[sq])];
    if (target === 0) return 0;
    var best = null, lowest = 1e9;
    Rules.legalMoves(p).forEach(function (m) {
      if (m.to !== sq || (m.promo && m.promo !== Rules.Q)) return;
      var t = Math.abs(p.b[m.from]), v = t === Rules.K ? 10000 : VAL[t];
      if (v < lowest) { lowest = v; best = m; }
    });
    if (!best) return 0;
    return Math.max(0, target - see(Rules.apply(p, best), sq));
  }
  /* Material the mover gives away with the move before -> after (positive = sacrifice). */
  function sacrificeSize(before, after) {
    var to = after.lastTo, captured = VAL[Math.abs(before.b[to])];
    if (captured === 0 && Math.abs(before.b[after.lastFrom]) === Rules.P && to === before.ep) captured = 100;
    return see(after, to) - captured;
  }
  function cap(s) { return Math.max(-1000, Math.min(1000, s)); }

  /* Is the move from history[i - 1] to history[i] brilliant? Needs Stockfish. */
  async function isBrilliant(an, history, i) {
    if (i < 1 || !an.available()) return false;
    var before = history[i - 1], after = history[i];
    if (Rules.resultInHistory(history, i) !== Rules.ONGOING) return false;   // a move that ends the game is no sacrifice
    if (sacrificeSize(before, after) < MIN_SACRIFICE) return false;
    var played = Rules.Move(after.lastFrom, after.lastTo, after.lastPromo);
    var others = Rules.legalMoves(before).filter(function (m) { return !Rules.sameMove(m, played); });
    if (!others.length) return false;   // forced move
    var mineRaw = await an.evaluate(history, i - 1, [played], DEPTH);
    var altRaw = await an.evaluate(history, i - 1, others, DEPTH);
    if (mineRaw > 9000 && mineRaw > altRaw) return true;   // forces mate faster than any other move
    var mine = cap(mineRaw), alt = cap(altRaw);
    return mine >= MIN_SCORE_AFTER && alt - mine <= MAX_LOSS && alt <= MAX_ALTERNATIVE;
  }

  var OPENING_PHASE_PLIES = 24;    // first 12 moves each: stay true to the opening
  var OPENING_BLUNDER_CP = 250;    // only skip an opening move if it simply loses material

  /* Out of book in the opening: a typical move of the opening unless it throws away material. */
  async function openingStyleMove(an, op, snap, at) {
    var plan = op.planMoves(snap[at]), i;
    if (an.available()) {
      try {
        var best = await an.evaluate(snap, at, null, 10);
        for (i = 0; i < Math.min(8, plan.length); i++) {
          if (await an.evaluate(snap, at, [plan[i]], 10) >= best - OPENING_BLUNDER_CP) return plan[i];
        }
        return await an.bestMove(snap, at, 3200, 600);
      } catch (e) { /* built-in engine */ }
    }
    var b = await an.builtinAnalyze(snap[at], null, 2);
    for (i = 0; i < plan.length; i++) {
      if (await an.builtinAnalyze(snap[at], plan[i], 2) >= b - OPENING_BLUNDER_CP) return plan[i];
    }
    return an.builtinBest(snap[at], 1400);
  }

  var Judge = { moveLoss: moveLoss, see: see, sacrificeSize: sacrificeSize, isBrilliant: isBrilliant,
    openingStyleMove: openingStyleMove, OPENING_PHASE_PLIES: OPENING_PHASE_PLIES, MIN_SACRIFICE: MIN_SACRIFICE };
  if (node && typeof module !== 'undefined') module.exports = Judge; else root.Judge = Judge;
})(typeof self !== 'undefined' ? self : this);
