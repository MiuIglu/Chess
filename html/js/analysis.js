/* Engines for the page: Stockfish (WebAssembly, in its own worker) and the built-in engine (engine-worker.js).
   Port of src/Stockfish.cs: the same UCI commands. If Stockfish can't be loaded, everything falls back
   to the built-in engine, exactly like the desktop versions without stockfish.exe. All calls return promises. */
(function (root) {
  'use strict';
  var SF_PATH = 'engine/stockfish-19-lite-single.js';
  var A = { sfAvailable: false, sfFailed: false, ready: null };
  var sf = null, sfListener = null, chain = Promise.resolve();
  var bi = null, biId = 0, biWaiting = {}, blobs = {};
  var FILE = root.location && root.location.protocol === 'file:';

  /* Workers from Blobs: Chrome does not start workers from file:// URLs (double-clicked index.html). */
  function blobUrl(parts) { return URL.createObjectURL(new Blob(parts, { type: 'text/javascript' })); }
  /* Loads a script with a <script> tag (works from file:// too, unlike fetch). */
  function loadScript(src) {
    return new Promise(function (resolve, reject) {
      var s = document.createElement('script');
      s.src = src; s.onload = resolve; s.onerror = reject;
      document.head.appendChild(s);
    });
  }
  /* Stockfish from engine/stockfish-embed.js: the WASM is handed over through a small fetch hook. */
  var WASM_HOOK = ';(function(){var b=atob(__W),u=new Uint8Array(b.length);for(var i=0;i<b.length;i++)u[i]=b.charCodeAt(i);' +
    '__W=null;var f=self.fetch;self.fetch=function(url){var s=String(url);if(s.indexOf(".wasm")>=0&&s.indexOf(".map")<0)' +
    'return Promise.resolve(new Response(u,{headers:{"Content-Type":"application/wasm"}}));return f.apply(self,arguments);};})();\n';
  function embeddedStockfish() {
    var start = function () {
      var url = blobs.sf || (blobs.sf = blobUrl(['var __W="', root.STOCKFISH_WASM_B64, '";', WASM_HOOK, root.STOCKFISH_JS]));
      return new Worker(url + '#stockfish.wasm');
    };
    return root.STOCKFISH_JS ? Promise.resolve(start()) : loadScript('engine/stockfish-embed.js').then(start);
  }

  // ---------------------------------------------------------------- built-in engine worker
  function builtin(msg) {
    if (!bi) {
      bi = root.ENGINE_WORKER_SRC ? new Worker(blobUrl([root.ENGINE_WORKER_SRC])) : new Worker('js/engine-worker.js');
      bi.onmessage = function (e) {
        var w = biWaiting[e.data.id];
        delete biWaiting[e.data.id];
        if (!w) return;
        if (e.data.error) w.reject(new Error(e.data.error)); else w.resolve(e.data.result);
      };
    }
    return new Promise(function (resolve, reject) {
      msg.id = ++biId;
      biWaiting[msg.id] = { resolve: resolve, reject: reject };
      bi.postMessage(msg);
    });
  }
  A.builtinBest = function (p, elo, limitMs) { return builtin({ cmd: 'best', fen: p.toFen(), elo: elo, limitMs: limitMs || 2500 }); };
  A.builtinAnalyze = function (p, move, depth) { return builtin({ cmd: 'analyze', fen: p.toFen(), move: move || null, depth: depth || 2 }); };
  A.builtinCandidates = function (p) { return builtin({ cmd: 'candidates', fen: p.toFen() }); };
  /* Stops a long built-in search (e.g. when you leave the game): the worker is simply replaced. */
  A.resetBuiltin = function () {
    if (bi) bi.terminate();
    bi = null;
    Object.keys(biWaiting).forEach(function (k) { biWaiting[k].reject(new Error('cancelled')); });
    biWaiting = {};
  };

  // ---------------------------------------------------------------- Stockfish
  function send(cmd) { sf.postMessage(cmd); }

  /* Starts Stockfish once; resolves true/false. */
  A.init = function () {
    if (A.ready) return A.ready;
    A.ready = new Promise(function (resolve) {
      var done = false;
      function finish(ok) {
        if (done) return;
        done = true;
        A.sfAvailable = ok;
        A.sfFailed = !ok;
        if (!ok && sf) { try { sf.terminate(); } catch (e) { /* ignore */ } sf = null; }
        resolve(ok);
      }
      if (typeof WebAssembly !== 'object') { finish(false); return; }
      var make = FILE ? embeddedStockfish() : new Promise(function (ok) { ok(new Worker(SF_PATH)); });
      make.then(function (w) { sf = w; hook(); }, function () { finish(false); });
      setTimeout(function () { finish(false); }, 25000);
      function hook() {
      sf.onmessage = function (e) {
        var line = typeof e.data === 'string' ? e.data : String(e.data);
        if (!done && line.indexOf('uciok') === 0) {
          send('setoption name Hash value 32');
          finish(true);
        }
        if (sfListener) sfListener(line);
      };
      sf.onerror = function () { A.sfAvailable = false; finish(false); if (sfListener) sfListener('__error__'); };
      send('uci');
      }
    });
    return A.ready;
  };
  A.available = function () { return A.sfAvailable; };

  /* Runs one Stockfish job after the previous one: commands are sent, lines go to onLine until it
     returns a value (not undefined). */
  function job(commands, onLine, timeoutMs) {
    var run = function () {
      return new Promise(function (resolve, reject) {
        if (!A.sfAvailable || !sf) { reject(new Error('Stockfish not available')); return; }
        var timer = setTimeout(function () { sfListener = null; reject(new Error('Stockfish timeout')); }, timeoutMs || 60000);
        sfListener = function (line) {
          if (line === '__error__') { clearTimeout(timer); sfListener = null; reject(new Error('Stockfish failed')); return; }
          var r = onLine(line);
          if (r !== undefined) { clearTimeout(timer); sfListener = null; resolve(r); }
        };
        commands.forEach(send);
      });
    };
    var p = chain.then(run, run);
    chain = p.catch(function () { /* keep the queue going */ });
    return p;
  }

  function positionCommand(history, idx) {
    var cmd = 'position fen ' + history[0].toFen();
    if (idx > 0) {
      var mv = [];
      for (var i = 1; i <= idx; i++) mv.push(Rules.moveName(Rules.Move(history[i].lastFrom, history[i].lastTo, history[i].lastPromo)));
      cmd += ' moves ' + mv.join(' ');
    }
    return cmd;
  }
  function find(p, name) {
    var ms = Rules.legalMoves(p);
    for (var i = 0; i < ms.length; i++) if (Rules.moveName(ms[i]) === name) return ms[i];
    throw new Error('Unknown move from Stockfish: ' + name);
  }
  /* Score after tokens[i] == 'score'; mates as +/-(10000 - moves to mate). */
  function score(t, i) {
    var v = parseInt(t[i + 2], 10);
    if (isNaN(v)) return null;
    if (t[i + 1] === 'mate') return v > 0 ? 10000 - v : -10000 - v;
    return v;
  }

  /* elo >= 3200 -> full strength, otherwise UCI_Elo (1320..3190). */
  A.bestMove = function (history, idx, elo, moveTimeMs) {
    var limit = elo < 3200, cmds = ['setoption name UCI_LimitStrength value ' + (limit ? 'true' : 'false')];
    if (limit) cmds.push('setoption name UCI_Elo value ' + Math.max(1320, Math.min(3190, elo)));
    cmds.push(positionCommand(history, idx), 'go movetime ' + moveTimeMs);
    return job(cmds, function (line) {
      if (line.indexOf('bestmove') === 0) return line.split(/\s+/)[1];
    }).then(function (name) { return find(history[idx], name); });
  };

  /* Full-strength evaluation in centipawns from the side to move at history[idx].
     With searchMoves, only those moves are considered (searchmoves). */
  A.evaluate = function (history, idx, searchMoves, depth) {
    var go = 'go depth ' + depth, sc = 0;
    if (searchMoves && searchMoves.length) go += ' searchmoves ' + searchMoves.map(Rules.moveName).join(' ');
    return job(['setoption name UCI_LimitStrength value false', positionCommand(history, idx), go], function (line) {
      if (line.indexOf('bestmove') === 0) return sc;
      var t = line.split(/\s+/), i = t.indexOf('score');
      if (i >= 0) { var s = score(t, i); if (s !== null) sc = s; }
    });
  };

  /* The best few moves with their scores (centipawns, side to move), using MultiPV: [[move, score] …]. */
  A.topMoves = function (history, idx, count, depth) {
    var lines = {};
    return job(['setoption name UCI_LimitStrength value false', 'setoption name MultiPV value ' + count,
      positionCommand(history, idx), 'go depth ' + depth], function (line) {
      if (line.indexOf('bestmove') === 0) { send('setoption name MultiPV value 1'); return lines; }
      if (line.indexOf('info') !== 0 || line.indexOf('bound') >= 0) return;
      var t = line.split(/\s+/), si = t.indexOf('score'), at = t.indexOf('pv');
      if (si < 0 || at < 0) return;
      var s = score(t, si), mi = t.indexOf('multipv'), pv = mi >= 0 ? +t[mi + 1] : 1;
      if (s !== null && at + 1 < t.length) lines[pv] = [t[at + 1], s];
    }).then(function (found) {
      var legal = {};
      Rules.legalMoves(history[idx]).forEach(function (m) { legal[Rules.moveName(m)] = m; });
      var out = [];
      Object.keys(found).forEach(function (k) { var e = found[k]; if (legal[e[0]]) out.push([legal[e[0]], e[1]]); });
      out.sort(function (a, b) { return b[1] - a[1]; });
      return out;
    });
  };

  root.Analysis = A;
})(typeof self !== 'undefined' ? self : this);
