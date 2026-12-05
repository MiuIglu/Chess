/* Chess rules: board, FEN, move generation, game results.
   Port of windows/src/Rules.cs (and linux/chess/rules.py). Board index = row*8 + column,
   row 0 = 8th rank (top), column 0 = a-file. Values: positive = White, negative = Black.
   1 pawn, 2 knight, 3 bishop, 4 rook, 5 queen, 6 king. Runs in the page, in workers and in Node. */
(function (root) {
  'use strict';
  var P = 1, N = 2, B = 3, R = 4, Q = 5, K = 6;
  var KNIGHT_D = [[-2, -1], [-2, 1], [-1, -2], [-1, 2], [1, -2], [1, 2], [2, -1], [2, 1]];
  var KING_D = [[-1, -1], [-1, 0], [-1, 1], [0, -1], [0, 1], [1, -1], [1, 0], [1, 1]];
  var DIAG_D = [[-1, -1], [-1, 1], [1, -1], [1, 1]];
  var ORTH_D = [[-1, 0], [1, 0], [0, -1], [0, 1]];
  var START_FEN = 'rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq -';

  var ONGOING = 0, CHECKMATE = 1, STALEMATE = 2, INSUFFICIENT_MATERIAL = 3, FIFTY_MOVES = 4, REPETITION = 5;

  function Move(from, to, promo) { return { from: from, to: to, promo: promo || 0 }; }
  function sameMove(a, b) { return a.from === b.from && a.to === b.to && (a.promo || 0) === (b.promo || 0); }
  function on(r, c) { return r >= 0 && r < 8 && c >= 0 && c < 8; }

  function Position() {
    this.b = new Array(64).fill(0);
    this.whiteToMove = true;
    this.wk = this.wq = this.bk = this.bq = false;
    this.ep = -1;
    this.lastFrom = -1; this.lastTo = -1; this.lastPromo = 0;
    this.halfMoves = 0;                   // moves since the last capture or pawn move (50-move rule)
    this.capturedByWhite = [0, 0, 0, 0, 0, 0, 0];
    this.capturedByBlack = [0, 0, 0, 0, 0, 0, 0];
    this.brilliant = false;               // the move that led here was rated brilliant (!!)
  }

  Position.prototype.clone = function () {
    var p = new Position();
    p.b = this.b.slice();
    p.whiteToMove = this.whiteToMove;
    p.wk = this.wk; p.wq = this.wq; p.bk = this.bk; p.bq = this.bq;
    p.ep = this.ep;
    p.lastFrom = this.lastFrom; p.lastTo = this.lastTo; p.lastPromo = this.lastPromo;
    p.halfMoves = this.halfMoves;
    p.capturedByWhite = this.capturedByWhite.slice();
    p.capturedByBlack = this.capturedByBlack.slice();
    return p;
  };

  /* For positions set up from FEN: count missing pieces as captured. */
  Position.prototype.inferCaptured = function () {
    var start = [0, 8, 2, 2, 2, 1, 1], w = [0, 0, 0, 0, 0, 0, 0], bl = [0, 0, 0, 0, 0, 0, 0];
    for (var i = 0; i < 64; i++) { var v = this.b[i]; if (v > 0) w[v]++; else if (v < 0) bl[-v]++; }
    for (var t = 1; t <= 5; t++) {
      this.capturedByWhite[t] = Math.max(0, start[t] - bl[t]);
      this.capturedByBlack[t] = Math.max(0, start[t] - w[t]);
    }
  };

  Position.prototype.toFen = function () {
    var rows = [];
    for (var r = 0; r < 8; r++) {
      var s = '', empty = 0;
      for (var c = 0; c < 8; c++) {
        var v = this.b[r * 8 + c];
        if (v === 0) { empty++; continue; }
        if (empty) { s += empty; empty = 0; }
        var ch = ' pnbrqk'[Math.abs(v)];
        s += v > 0 ? ch.toUpperCase() : ch;
      }
      if (empty) s += empty;
      rows.push(s);
    }
    var castle = (this.wk ? 'K' : '') + (this.wq ? 'Q' : '') + (this.bk ? 'k' : '') + (this.bq ? 'q' : '');
    var ep = this.ep >= 0 ? 'abcdefgh'[this.ep % 8] + (8 - (this.ep >> 3)) : '-';
    return rows.join('/') + ' ' + (this.whiteToMove ? 'w' : 'b') + ' ' + (castle || '-') + ' ' + ep + ' ' + this.halfMoves + ' 1';
  };

  Position.fromFen = function (fen) {
    var p = new Position();
    var parts = fen.trim().split(/\s+/), sq = 0;
    for (var i = 0; i < parts[0].length; i++) {
      var ch = parts[0][i];
      if (ch === '/') continue;
      if (ch >= '0' && ch <= '9') { sq += +ch; continue; }
      var v = 'pnbrqk'.indexOf(ch.toLowerCase()) + 1;
      p.b[sq++] = ch === ch.toUpperCase() ? v : -v;
    }
    p.whiteToMove = parts.length < 2 || parts[1] === 'w';
    var c = parts.length > 2 ? parts[2] : '-';
    p.wk = c.indexOf('K') >= 0; p.wq = c.indexOf('Q') >= 0; p.bk = c.indexOf('k') >= 0; p.bq = c.indexOf('q') >= 0;
    if (parts.length > 3 && parts[3] !== '-') p.ep = (parts[3].charCodeAt(0) - 97) + (8 - +parts[3][1]) * 8;
    if (parts.length > 4 && /^\d+$/.test(parts[4])) p.halfMoves = +parts[4];
    p.inferCaptured();
    return p;
  };

  Position.start = function () { return Position.fromFen(START_FEN); };

  // ----- Attacks -----
  function rayHits(p, r, c, dirs, a, b) {
    for (var i = 0; i < dirs.length; i++) {
      var dr = dirs[i][0], dc = dirs[i][1], rr = r + dr, cc = c + dc;
      while (on(rr, cc)) {
        var v = p.b[rr * 8 + cc];
        if (v) { if (v === a || v === b) return true; break; }
        rr += dr; cc += dc;
      }
    }
    return false;
  }

  function isAttacked(p, sq, byWhite) {
    var r = sq >> 3, c = sq & 7, s = byWhite ? 1 : -1, pr = byWhite ? r + 1 : r - 1, i, rr, cc;
    for (var dc = -1; dc <= 1; dc += 2) if (on(pr, c + dc) && p.b[pr * 8 + c + dc] === s * P) return true;
    for (i = 0; i < 8; i++) { rr = r + KNIGHT_D[i][0]; cc = c + KNIGHT_D[i][1]; if (on(rr, cc) && p.b[rr * 8 + cc] === s * N) return true; }
    for (i = 0; i < 8; i++) { rr = r + KING_D[i][0]; cc = c + KING_D[i][1]; if (on(rr, cc) && p.b[rr * 8 + cc] === s * K) return true; }
    return rayHits(p, r, c, DIAG_D, s * B, s * Q) || rayHits(p, r, c, ORTH_D, s * R, s * Q);
  }

  function kingSquare(p, white) { return p.b.indexOf(white ? K : -K); }
  function inCheck(p) { var k = kingSquare(p, p.whiteToMove); return k >= 0 && isAttacked(p, k, !p.whiteToMove); }

  // ----- Move generation -----
  function addPawn(ms, from, to, promo) {
    if (promo) ms.push(Move(from, to, Q), Move(from, to, R), Move(from, to, B), Move(from, to, N));
    else ms.push(Move(from, to));
  }
  function steps(p, ms, sq, s, dirs) {
    var r = sq >> 3, c = sq & 7;
    for (var i = 0; i < dirs.length; i++) {
      var rr = r + dirs[i][0], cc = c + dirs[i][1];
      if (on(rr, cc) && p.b[rr * 8 + cc] * s <= 0) ms.push(Move(sq, rr * 8 + cc));
    }
  }
  function slides(p, ms, sq, s, dirs) {
    var r = sq >> 3, c = sq & 7;
    for (var i = 0; i < dirs.length; i++) {
      var dr = dirs[i][0], dc = dirs[i][1], rr = r + dr, cc = c + dc;
      while (on(rr, cc)) {
        var t = rr * 8 + cc, v = p.b[t] * s;
        if (v > 0) break;
        ms.push(Move(sq, t));
        if (v < 0) break;
        rr += dr; cc += dc;
      }
    }
  }

  function pseudo(p) {
    var ms = [], s = p.whiteToMove ? 1 : -1, b = p.b;
    for (var sq = 0; sq < 64; sq++) {
      var v = b[sq] * s;
      if (v <= 0) continue;
      var r = sq >> 3, c = sq & 7;
      if (v === P) {
        var d = -s, startRow = s === 1 ? 6 : 1, lastRow = s === 1 ? 0 : 7, r1 = r + d;
        if (on(r1, c) && b[r1 * 8 + c] === 0) {
          addPawn(ms, sq, r1 * 8 + c, r1 === lastRow);
          if (r === startRow && b[(r1 + d) * 8 + c] === 0) ms.push(Move(sq, (r1 + d) * 8 + c));
        }
        for (var dc = -1; dc <= 1; dc += 2) {
          var cc = c + dc;
          if (!on(r1, cc)) continue;
          var t = r1 * 8 + cc;
          if (b[t] * s < 0 || t === p.ep) addPawn(ms, sq, t, r1 === lastRow);
        }
      } else if (v === N) steps(p, ms, sq, s, KNIGHT_D);
      else if (v === B) slides(p, ms, sq, s, DIAG_D);
      else if (v === R) slides(p, ms, sq, s, ORTH_D);
      else if (v === Q) { slides(p, ms, sq, s, DIAG_D); slides(p, ms, sq, s, ORTH_D); }
      else if (v === K) {
        steps(p, ms, sq, s, KING_D);
        if (s === 1 && sq === 60) {
          if (p.wk && b[61] === 0 && b[62] === 0 && b[63] === R && !isAttacked(p, 60, false) && !isAttacked(p, 61, false) && !isAttacked(p, 62, false)) ms.push(Move(60, 62));
          if (p.wq && b[59] === 0 && b[58] === 0 && b[57] === 0 && b[56] === R && !isAttacked(p, 60, false) && !isAttacked(p, 59, false) && !isAttacked(p, 58, false)) ms.push(Move(60, 58));
        }
        if (s === -1 && sq === 4) {
          if (p.bk && b[5] === 0 && b[6] === 0 && b[7] === -R && !isAttacked(p, 4, true) && !isAttacked(p, 5, true) && !isAttacked(p, 6, true)) ms.push(Move(4, 6));
          if (p.bq && b[3] === 0 && b[2] === 0 && b[1] === 0 && b[0] === -R && !isAttacked(p, 4, true) && !isAttacked(p, 3, true) && !isAttacked(p, 2, true)) ms.push(Move(4, 2));
        }
      }
    }
    return ms;
  }

  function apply(p, m) {
    var n = p.clone(), pc = n.b[m.from], s = pc > 0 ? 1 : -1, t = Math.abs(pc);
    var captured = n.b[m.to];
    if (t === P && m.to === p.ep && captured === 0) {   // en passant: the captured pawn stands next to the target
      var epSq = m.to + (s === 1 ? 8 : -8);
      captured = n.b[epSq];
      n.b[epSq] = 0;
    }
    if (captured) (s === 1 ? n.capturedByWhite : n.capturedByBlack)[Math.abs(captured)]++;
    n.b[m.to] = pc;
    n.b[m.from] = 0;
    n.lastPromo = 0;
    if (t === P && ((m.to >> 3) === 0 || (m.to >> 3) === 7)) {
      n.lastPromo = m.promo || Q;
      n.b[m.to] = s * n.lastPromo;
    }
    if (t === K && Math.abs(m.to - m.from) === 2) {   // castling: move the rook too
      if (m.to > m.from) { n.b[m.from + 1] = n.b[m.from + 3]; n.b[m.from + 3] = 0; }
      else { n.b[m.from - 1] = n.b[m.from - 4]; n.b[m.from - 4] = 0; }
    }
    if (t === K) { if (s === 1) n.wk = n.wq = false; else n.bk = n.bq = false; }
    if (m.from === 63 || m.to === 63) n.wk = false;
    if (m.from === 56 || m.to === 56) n.wq = false;
    if (m.from === 7 || m.to === 7) n.bk = false;
    if (m.from === 0 || m.to === 0) n.bq = false;
    n.ep = t === P && Math.abs(m.to - m.from) === 16 ? (m.from + m.to) / 2 : -1;
    n.halfMoves = t === P || captured ? 0 : p.halfMoves + 1;
    n.whiteToMove = !p.whiteToMove;
    n.lastFrom = m.from; n.lastTo = m.to;
    return n;
  }

  function legalMoves(p) {
    var out = [], ms = pseudo(p);
    for (var i = 0; i < ms.length; i++) {
      var n = apply(p, ms[i]);
      if (!isAttacked(n, kingSquare(n, p.whiteToMove), n.whiteToMove)) out.push(ms[i]);
    }
    return out;
  }

  // ----- Results and material -----
  function insufficientMaterial(p) {
    var minors = 0;
    for (var i = 0; i < 64; i++) {
      var t = Math.abs(p.b[i]);
      if (t === P || t === R || t === Q) return false;
      if (t === N || t === B) minors++;
    }
    return minors <= 1;
  }

  var VALUE = [0, 1, 3, 3, 5, 9, 0];
  /* Material lead of White (positive) or Black (negative). */
  function materialBalance(p) {
    var s = 0;
    for (var i = 0; i < 64; i++) { var v = p.b[i]; s += v > 0 ? VALUE[v] : -VALUE[-v]; }
    return s;
  }
  /* Non-pawn material of one side in pawn units (N/B 3, R 5, Q 9). */
  function pieceMaterial(p, white) {
    var total = 0;
    for (var i = 0; i < 64; i++) { var v = white ? p.b[i] : -p.b[i]; if (v >= N && v <= Q) total += VALUE[v]; }
    return total;
  }

  function result(p) {
    if (legalMoves(p).length === 0) return inCheck(p) ? CHECKMATE : STALEMATE;
    if (insufficientMaterial(p)) return INSUFFICIENT_MATERIAL;
    if (p.halfMoves >= 100) return FIFTY_MOVES;
    return ONGOING;
  }

  /* Board, side to move, castling rights and en passant square. */
  function repetitionKey(p) { return p.toFen().split(' ').slice(0, 4).join(' '); }

  /* Result including threefold repetition, which needs the game history. */
  function resultInHistory(history, i) {
    var r = result(history[i]);
    if (r !== ONGOING) return r;
    var key = repetitionKey(history[i]), count = 1;
    for (var j = i - 2; j >= 0 && j >= i - history[i].halfMoves; j -= 2) {
      if (repetitionKey(history[j]) === key && ++count >= 3) return REPETITION;
    }
    return ONGOING;
  }

  function perft(p, depth) {
    if (depth === 0) return 1;
    var ms = legalMoves(p);
    if (depth === 1) return ms.length;
    var n = 0;
    for (var i = 0; i < ms.length; i++) n += perft(apply(p, ms[i]), depth - 1);
    return n;
  }

  function squareName(sq) { return 'abcdefgh'[sq & 7] + (8 - (sq >> 3)); }
  function squareOf(name) { return (name.charCodeAt(0) - 97) + (8 - +name[1]) * 8; }
  /* UCI move name, e.g. e2e4, e7e8q */
  function moveName(m) { return squareName(m.from) + squareName(m.to) + (m.promo ? '  nbrq'[m.promo] : ''); }

  /* Short algebraic notation, e.g. Nf3, exd5, O-O, e8=Q+. */
  function san(p, m) {
    var v = Math.abs(p.b[m.from]), s;
    if (v === K && Math.abs(m.to - m.from) === 2) s = m.to > m.from ? 'O-O' : 'O-O-O';
    else {
      var to = squareName(m.to), capture = p.b[m.to] !== 0 || (v === P && m.to === p.ep);
      if (v === P) {
        s = (capture ? squareName(m.from)[0] + 'x' : '') + to;
        if (m.promo) s += '=' + ' PNBRQK'[m.promo];
      } else {
        s = ' PNBRQK'[v];
        var others = legalMoves(p).filter(function (o) { return o.to === m.to && o.from !== m.from && Math.abs(p.b[o.from]) === v; });
        if (others.length) {
          var f = squareName(m.from);
          if (others.every(function (o) { return (o.from & 7) !== (m.from & 7); })) s += f[0];
          else if (others.every(function (o) { return (o.from >> 3) !== (m.from >> 3); })) s += f[1];
          else s += f;
        }
        s += (capture ? 'x' : '') + to;
      }
    }
    var n = apply(p, m);
    if (inCheck(n)) s += legalMoves(n).length === 0 ? '#' : '+';
    return s;
  }

  var Rules = {
    P: P, N: N, B: B, R: R, Q: Q, K: K, START_FEN: START_FEN, VALUE: VALUE,
    ONGOING: ONGOING, CHECKMATE: CHECKMATE, STALEMATE: STALEMATE, INSUFFICIENT_MATERIAL: INSUFFICIENT_MATERIAL,
    FIFTY_MOVES: FIFTY_MOVES, REPETITION: REPETITION,
    Move: Move, sameMove: sameMove, Position: Position, isAttacked: isAttacked, kingSquare: kingSquare,
    inCheck: inCheck, apply: apply, legalMoves: legalMoves, insufficientMaterial: insufficientMaterial,
    materialBalance: materialBalance, pieceMaterial: pieceMaterial, result: result, repetitionKey: repetitionKey,
    resultInHistory: resultInHistory, perft: perft, squareName: squareName, squareOf: squareOf, moveName: moveName,
    san: san
  };
  if (typeof module !== 'undefined' && module.exports) module.exports = Rules; else root.Rules = Rules;
})(typeof self !== 'undefined' ? self : this);
