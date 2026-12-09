/* Web Worker for the built-in engine (engine.js): the search runs here, so the page never freezes.
   Messages: {id, cmd: 'best'|'analyze'|'candidates', fen, elo, move, depth, limitMs} -> {id, result} */
// In the page this file is started from a Blob (js/data/worker-src.js) with rules.js and engine.js
// in front of it, so it also works from file:// (double-clicked index.html).
if (typeof Rules === 'undefined') importScripts('rules.js', 'engine.js');

self.onmessage = function (e) {
  var d = e.data, result = null;
  try {
    var p = Rules.Position.fromFen(d.fen);
    if (d.cmd === 'best') {
      result = Engine.bestMove(p, d.elo, null, null, d.limitMs || 2500);
    } else if (d.cmd === 'analyze') {
      result = Engine.analyze(p, d.move || null, d.depth || 2);
    } else if (d.cmd === 'candidates') {   // all moves with their scores, best first (training without Stockfish)
      result = Rules.legalMoves(p).map(function (m) { return [m, Engine.analyze(p, m, 2)]; });
      result.sort(function (a, b) { return b[1] - a[1]; });
      result = result.slice(0, 6);
    }
    self.postMessage({ id: d.id, result: result });
  } catch (err) {
    self.postMessage({ id: d.id, error: String(err) });
  }
};
