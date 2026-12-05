/* "Learn Chess": how the pieces move, special rules and exercises. Port of src/Learn.cs (same texts). */
(function (root) {
  'use strict';
  var Pal = Theme.Pal, C = Theme.C, css = Theme.css, el = UI.el, t = function (s) { return Lang.t(s); };
  var Position = Rules.Position, P = Rules.P, N = Rules.N, B = Rules.B, R = Rules.R, Q = Rules.Q, K = Rules.K;
  var ORANGE = C(214, 128, 30);

  // ---------------------------------------------------------------- exercise generators
  var KNIGHT_D = [[-2, -1], [-2, 1], [-1, -2], [-1, 2], [1, -2], [1, 2], [2, -1], [2, 1]];
  var ALL_D = [[-1, -1], [-1, 0], [-1, 1], [0, -1], [0, 1], [1, -1], [1, 0], [1, 1]];
  var DIAG_D = [[-1, -1], [-1, 1], [1, -1], [1, 1]], ORTH_D = [[-1, 0], [1, 0], [0, -1], [0, 1]];
  function rr(n) { return Math.floor(Math.random() * n); }
  function range(a, b) { return a + rr(b - a); }

  /* Squares the white piece on sq can go to (empty or black piece). No kings, no check – just movement. */
  function pieceTargets(b, sq) {
    var res = [], tp = Math.abs(b[sq]), r = sq >> 3, c = sq & 7;
    if (tp === P) {
      if (r > 0 && b[sq - 8] === 0) { res.push(sq - 8); if (r === 6 && b[sq - 16] === 0) res.push(sq - 16); }
      [-1, 1].forEach(function (dc) { var cc = c + dc; if (r > 0 && cc >= 0 && cc < 8 && b[(r - 1) * 8 + cc] < 0) res.push((r - 1) * 8 + cc); });
      return res;
    }
    var d = tp === N ? KNIGHT_D : tp === B ? DIAG_D : tp === R ? ORTH_D : ALL_D, slide = tp === B || tp === R || tp === Q;
    d.forEach(function (dir) {
      var rr2 = r + dir[0], cc = c + dir[1];
      while (rr2 >= 0 && rr2 < 8 && cc >= 0 && cc < 8) {
        var s = rr2 * 8 + cc;
        if (b[s] > 0) break;
        res.push(s);
        if (b[s] < 0 || !slide) break;
        rr2 += dir[0]; cc += dir[1];
      }
    });
    return res;
  }
  /* Can the piece on sq capture all black pieces, capturing with every move? */
  function canClear(b, sq) {
    if (!b.some(function (v) { return v < 0; })) return true;
    var tg = pieceTargets(b, sq);
    for (var i = 0; i < tg.length; i++) {
      if (b[tg[i]] >= 0) continue;
      var n = b.slice(); n[tg[i]] = n[sq]; n[sq] = 0;
      if (canClear(n, tg[i])) return true;
    }
    return false;
  }
  /* A white piece and some black pieces; every black piece can be captured in a chain of captures. */
  function capturePuzzle(tp) {
    var kinds = [P, N, B, R, Q];
    for (var attempt = 0; attempt < 5000; attempt++) {
      var n = tp === P ? range(3, 6) : tp === K ? range(5, 9) : range(4, 8);
      var start = tp === P ? 48 + rr(8) : rr(64), chain = [], cur = start;
      for (var k = 0; k < n; k++) {
        var cand;
        if (tp === P) {
          var r = cur >> 3, c = cur & 7;
          cand = [-1, 1].filter(function (dc) { return r - 1 >= 1 && c + dc >= 0 && c + dc < 8; }).map(function (dc) { return (r - 1) * 8 + c + dc; });
        } else { var e = new Array(64).fill(0); e[cur] = tp; cand = pieceTargets(e, cur); }
        cand = cand.filter(function (s) { return s !== start && chain.indexOf(s) < 0; });
        if (!cand.length) break;
        cur = cand[rr(cand.length)];
        chain.push(cur);
      }
      if (chain.length < n) continue;
      var p = new Position();
      p.b[start] = tp;
      chain.forEach(function (s) { var kk = kinds[rr(kinds.length)]; if (kk === P && ((s >> 3) === 0 || (s >> 3) === 7)) kk = N; p.b[s] = -kk; });
      if (!canClear(p.b, start)) continue;
      return p;
    }
    var q = new Position(); q.b[36] = tp; q.b[28] = -P; return q;
  }
  function mirrorFen(fen) {
    var parts = fen.split(' ');
    parts[0] = parts[0].split('/').map(function (r) { return r.split('').reverse().join(''); }).join('/');
    if (parts.length > 3 && parts[3] !== '-') parts[3] = String.fromCharCode(104 - (parts[3].charCodeAt(0) - 97)) + parts[3][1];
    return parts.join(' ');
  }
  function fromPool(pool) {
    var fen = pool[rr(pool.length)], parts = fen.split(' ');
    if ((parts.length < 3 || parts[2] === '-') && rr(2) === 0) fen = mirrorFen(fen);
    return Position.fromFen(fen);
  }
  var MATE_FENS = ['6k1/5ppp/8/8/8/8/8/R5K1 w - -', '7k/8/6K1/8/8/8/8/5Q2 w - -', 'k7/8/1K6/8/8/8/8/7R w - -', '6rk/6pp/8/6N1/8/8/8/6K1 w - -',
    '6k1/8/6K1/8/8/8/8/Q7 w - -', '4k3/8/4K3/8/8/8/8/7R w - -', 'r1bqkbnr/pppp1ppp/2n5/4p3/2B1P3/5Q2/PPPP1PPP/RNB1K1NR w KQkq -'];
  var STALE_FENS = ['7k/5Q2/8/8/8/8/8/6K1 w - -', 'k7/8/2K5/8/8/8/8/1Q6 w - -', '7k/8/8/6Q1/8/8/8/K7 w - -', '8/8/8/8/8/5K2/7p/7k w - -'];
  function sqOf(s) { return Rules.squareOf(s); }
  function mir(sq, m) { return m ? (sq >> 3) * 8 + 7 - (sq & 7) : sq; }
  function tryMove(p, from, to) {
    var m = Rules.legalMoves(p).filter(function (x) { return x.from === from && x.to === to; })[0];
    return m ? Rules.apply(p, m) : null;
  }
  /* Black has lots of extra material, but White can force a draw with checks (Qe8+ Kh7 Qh5+ Kg8 ...). */
  function perpetualPuzzle() {
    var extras = [-Q, -R, -R, -P, -P], base = '6k1/6p1/8/8/8/8/4Q3/7K w - -';
    for (var attempt = 0; attempt < 5000; attempt++) {
      var m = rr(2) === 0, p = Position.fromFen(m ? mirrorFen(base) : base), ok = true;
      for (var i = 0; i < extras.length; i++) {
        var s = rr(64);
        if (p.b[s] !== 0 || (extras[i] === -P && ((s >> 3) === 0 || (s >> 3) === 7))) { ok = false; break; }
        p.b[s] = extras[i];
      }
      if (!ok) continue;
      p.inferCaptured();
      if (Rules.inCheck(p) || Rules.isAttacked(p, Rules.kingSquare(p, false), true)) continue;
      if (verifyPerpetual(p, m)) return p;
    }
    return Position.fromFen(base);
  }
  function verifyPerpetual(p, m) {
    var e2 = mir(sqOf('e2'), m), e8 = mir(sqOf('e8'), m), h5 = mir(sqOf('h5'), m), h7 = mir(sqOf('h7'), m), g8 = mir(sqOf('g8'), m);
    var steps = [[e2, e8, h7], [e8, h5, g8], [h5, e8, h7]];
    for (var i = 0; i < steps.length; i++) {
      p = tryMove(p, steps[i][0], steps[i][1]);
      if (!p || !Rules.inCheck(p)) return false;
      var replies = Rules.legalMoves(p);
      if (replies.length !== 1 || replies[0].to !== steps[i][2]) return false;
      p = Rules.apply(p, replies[0]);
    }
    return true;
  }
  /* [after, before]: before = Black to move, then Black plays a pawn two squares next to the white pawn. */
  function enPassantPuzzle() {
    for (var attempt = 0; attempt < 5000; attempt++) {
      var fl = rr(8), bf = fl + (rr(2) === 0 ? -1 : 1);
      if (bf < 0 || bf > 7) continue;
      var p = new Position();
      p.b[24 + fl] = P; p.b[8 + bf] = -P;
      var wk = 32 + rr(32), bk = rr(24);
      if (p.b[wk] !== 0 || p.b[bk] !== 0) continue;
      p.b[wk] = K; p.b[bk] = -K;
      for (var k = 0; k < 2; k++) {
        var w = 48 + rr(8), bl = 8 + rr(8);
        if (p.b[w] === 0) p.b[w] = P;
        if (p.b[bl] === 0 && bl % 8 !== fl) p.b[bl] = -P;
      }
      p.whiteToMove = false;
      p.inferCaptured();
      if (Rules.inCheck(p) || Rules.isAttacked(p, wk, false)) continue;
      var after = tryMove(p, 8 + bf, 24 + bf);
      if (!after || Rules.inCheck(after) || after.ep !== 16 + bf) continue;
      if (!Rules.legalMoves(after).some(function (x) { return x.from === 24 + fl && x.to === 16 + bf; })) continue;
      return [after, p];
    }
    var before = Position.fromFen('4k3/3p4/8/4P3/8/8/8/4K3 b - -');
    return [tryMove(before, sqOf('d7'), sqOf('d5')), before];
  }
  /* White can castle on exactly one side (the other side passes through an attacked square). */
  function castlePuzzle() {
    var attackers = [-B, -R, -N, -Q];
    for (var attempt = 0; attempt < 5000; attempt++) {
      var p = new Position();
      p.b[60] = K; p.b[56] = R; p.b[63] = R;
      for (var c = 0; c < 8; c++) if (rr(10) < 6) p.b[48 + c] = P;
      var bk = rr(16);
      p.b[bk] = -K;
      for (var k = 0; k < 3; k++) { var s = 8 + rr(8); if (p.b[s] === 0) p.b[s] = -P; }
      var a = rr(40);
      if (p.b[a] !== 0) continue;
      p.b[a] = attackers[rr(attackers.length)];
      p.wk = p.wq = true;
      p.inferCaptured();
      if (Rules.inCheck(p) || Rules.isAttacked(p, bk, true)) continue;
      var castles = Rules.legalMoves(p).filter(function (m) { return m.from === 60 && (m.to === 62 || m.to === 58); }).length;
      if (castles === 1) return p;
    }
    return Position.fromFen('4k3/8/8/8/8/8/PPPPPPPP/R3K2R w KQ -');
  }
  function knightHits(a, b) {
    var dr = Math.abs((a >> 3) - (b >> 3)), dc = Math.abs((a & 7) - (b & 7));
    return (dr === 1 && dc === 2) || (dr === 2 && dc === 1);
  }
  /* White king + knight against black king + queen/rook; one knight jump forks king and piece. */
  function forkPuzzle() {
    for (var attempt = 0; attempt < 20000; attempt++) {
      var wk = rr(64), wn = rr(64), bk = rr(64), tg = rr(64);
      if (new Set([wk, wn, bk, tg]).size < 4) continue;
      var p = new Position();
      p.b[wk] = K; p.b[wn] = N; p.b[bk] = -K;
      p.b[tg] = rr(10) < 6 ? -Q : -R;
      p.inferCaptured();
      if (Rules.inCheck(p) || Rules.isAttacked(p, bk, true)) continue;
      if (Rules.isAttacked(p, wn, false) || Rules.isAttacked(p, tg, true)) continue;
      var ms = Rules.legalMoves(p);
      for (var i = 0; i < ms.length; i++) {
        var m = ms[i];
        if (m.from !== wn || !knightHits(m.to, tg)) continue;
        var a = Rules.apply(p, m);
        if (Rules.inCheck(a) && !Rules.isAttacked(a, m.to, false)) return [p, tg];
      }
    }
    return [Position.fromFen('4q3/8/8/2k5/8/8/3N4/K7 w - -'), sqOf('e8')];
  }

  // ---------------------------------------------------------------- texts
  var EXPLORE = 'explore', CAPTURE = 'capture', RULE = 'rule';
  var EN_PASSANT = 'ep', CASTLE = 'castle', MATE = 'mate', STALEMATE = 'stalemate', PERPETUAL = 'perpetual', FORK = 'fork';
  var PIECE_NAMES = ['', 'Pawn', 'Knight', 'Bishop', 'Rook', 'Queen', 'King'];
  function pieceInfo(tp) {
    if (tp === K) return 'The king moves one square in any direction: forward, backward, sideways or diagonally.\n\n' +
      'He is the most important piece: if your king is attacked ("check") you must get him out of danger at once. ' +
      'The king may never move to a square that is attacked. If he cannot escape, it is checkmate and the game is lost.\n\n' +
      'Special move: castling, together with a rook.';
    if (tp === Q) return 'The queen moves any number of squares in a straight line: forward, backward, sideways or diagonally.\n\n' +
      'She combines the rook and the bishop and is the strongest piece (worth about 9 pawns). She cannot jump over other pieces.';
    if (tp === R) return 'The rook moves any number of squares in a straight line: forward, backward or sideways – but never diagonally.\n\n' +
      'It is worth about 5 pawns and is very strong on open lines. It cannot jump over other pieces. Together with the king it can castle.';
    if (tp === B) return 'The bishop moves any number of squares diagonally.\n\n' +
      'Because of that it always stays on squares of the same colour – each side has a light-squared and a dark-squared bishop. ' +
      'It is worth about 3 pawns and cannot jump over other pieces.';
    if (tp === N) return 'The knight moves in an "L": two squares in one direction and then one square to the side.\n\n' +
      'It is the only piece that can jump over other pieces. With every move it changes the colour of its square. ' +
      'It is worth about 3 pawns.\n\nKnights are masters of the fork: attacking two pieces at once.';
    return 'The pawn moves one square straight forward. From its starting square it may also move two squares.\n\n' +
      'It captures differently: one square diagonally forward. Pawns never move backward.\n\n' +
      'When a pawn reaches the last row it is promoted – usually to a queen. Special capture: en passant.';
  }
  var RULE_TITLES = {}, RULE_INFO = {};
  RULE_TITLES[EN_PASSANT] = 'En passant'; RULE_TITLES[CASTLE] = 'Castling'; RULE_TITLES[MATE] = 'Checkmate';
  RULE_TITLES[STALEMATE] = 'Stalemate'; RULE_TITLES[PERPETUAL] = 'Perpetual check'; RULE_TITLES[FORK] = 'Fork';
  RULE_INFO[EN_PASSANT] = 'When a pawn moves two squares from its starting square and lands right next to an enemy pawn, ' +
    'the enemy pawn may capture it as if it had moved only one square.\n\n' +
    'The capturing pawn moves diagonally to the square the other pawn jumped over. This is only allowed immediately on the very next move – later it is too late.';
  RULE_INFO[CASTLE] = 'Castling moves the king two squares towards a rook, and the rook jumps over to the other side of the king.\n\n' +
    'Allowed only if:\n• neither the king nor that rook has moved yet\n• all squares between them are empty\n' +
    '• the king is not in check, and does not pass through or land on an attacked square.';
  RULE_INFO[MATE] = 'Checkmate: the king is attacked (check) and there is no way to save him – he cannot move away, ' +
    'the attacker cannot be captured, and nothing can be put in between.\n\nWhoever is checkmated loses the game.';
  RULE_INFO[STALEMATE] = 'Stalemate: the side to move is NOT in check, but has no legal move at all.\n\n' +
    'Then the game ends immediately in a draw ("Remis"). So be careful when you are winning: always leave the opponent\'s king a move – unless it is checkmate!';
  RULE_INFO[PERPETUAL] = 'If the same position appears three times (with the same player to move), the game is a draw by threefold repetition.\n\n' +
    'Perpetual check uses this: the weaker side keeps giving check again and again, the other king cannot escape, ' +
    'and the positions repeat. A great rescue when you are behind!';
  RULE_INFO[FORK] = 'A fork is one move that attacks two (or more) pieces at the same time. The opponent can only save one of them.\n\n' +
    'The knight is famous for forks, because it attacks in a way the other pieces cannot block.';
  var DRAW_INFO = 'A game of chess ends in a draw ("Remis") when:\n\n' +
    '• Stalemate – the side to move is not in check but has no legal move.\n' +
    '• Threefold repetition – the same position appears three times (for example by perpetual check).\n' +
    '• 50-move rule – for 50 moves in a row by each side no pawn has moved and nothing has been captured. ' +
    'Then either player can claim a draw (in this app the game is drawn automatically).\n' +
    '• Insufficient material – nobody can checkmate any more, e.g. king against king, or king and bishop against king.\n' +
    '• Agreement – both players agree to a draw.';

  function showInfo(title, text) {
    var d = new UI.Dialog(title, 620);
    d.add(UI.label(title, 'h2'));
    d.add(UI.label(text, 'pre soft big'));
    d.button('OK', Pal.green(), null, true);
    return d.show();
  }

  // ---------------------------------------------------------------- the window
  function open() {
    var d = new UI.Dialog('Learn Chess', 1240, { cls: 'learn' });
    var S = { mode: EXPLORE, kind: null, piece: P, pos: new Position(), start: new Position(), hist: [], selected: -1, red: -1, green: -1,
      forkTarget: -1, forkStage: 0, locked: false, taskKey: '', timer: null };
    var home = el('div', { class: 'learn-home' }), lesson = el('div', { class: 'learn-lesson', style: { display: 'none' } });
    d.add(home); d.add(lesson);

    // home
    home.appendChild(UI.label('Learn Chess', 'title center'));
    home.appendChild(UI.label('Click a piece or a rule to start a lesson with exercises.  Click (i) for a short explanation.', 'dim center'));
    home.appendChild(UI.label('The pieces', 'h3 soft'));
    var g1 = el('div', { class: 'learn-tiles' });
    home.appendChild(g1);
    [K, Q, R, B, N, P].forEach(function (tp) {
      g1.appendChild(learnTile(PIECE_NAMES[tp], tp, null, function () { openPiece(tp); }, function () { showInfo(PIECE_NAMES[tp], t(pieceInfo(tp))); }));
    });
    home.appendChild(UI.label('Special rules', 'h3 soft'));
    var g2 = el('div', { class: 'learn-tiles' });
    home.appendChild(g2);
    [[EN_PASSANT, P, null], [CASTLE, R, null], [MATE, -K, null], [STALEMATE, 0, '½'], [PERPETUAL, 0, '+ + +']].forEach(function (e) {
      g2.appendChild(learnTile(RULE_TITLES[e[0]], e[1], e[2], function () { openRule(e[0]); }, function () { showInfo(RULE_TITLES[e[0]], t(RULE_INFO[e[0]])); }));
    });
    var draws = function () { showInfo('Draws & the 50-move rule', t(DRAW_INFO)); };
    g2.appendChild(learnTile('Draws & 50 moves', 0, '50', draws, draws));
    d.button('Close', Pal.btn(), null);

    function learnTile(title, piece, iconText, onOpen, onInfo) {
      var Wt = 180, Ht = 200;
      return UI.paintBox(Wt, Ht, function (g, w, h) {
        Gfx.roundRect(g, 1, 1, w - 3, h - 3, 18);
        g.fillStyle = css(Pal.panel()); g.fill();
        g.strokeStyle = css(Pal.frame()); g.lineWidth = 2; g.stroke();
        var size = Math.min(w - 40, h - 64), ix = (w - size) / 2, iy = 14;
        if (piece) {
          Gfx.roundRect(g, ix, iy, size, size, 14); g.fillStyle = css(Theme.board().light); g.fill();
          Gfx.drawPiece(g, piece, ix + size * 0.06, iy + size * 0.06, size * 0.88, size * 0.88, Theme.pieceSet().look === Theme.INVISIBLE);
        } else if (iconText) {
          Gfx.roundRect(g, ix, iy, size, size, 14); g.fillStyle = css(ORANGE); g.fill();
          g.fillStyle = '#fff'; g.font = Gfx.font(size * 0.36, true); g.textAlign = 'center'; g.textBaseline = 'middle';
          g.fillText(iconText, ix + size / 2, iy + size / 2);
        }
        g.fillStyle = css(Pal.text()); g.font = Gfx.font(18, true); g.textAlign = 'center'; g.textBaseline = 'middle';
        wrapText(g, t(title), w / 2, iy + size + (h - iy - size) / 2, w - 12, 21);
        var cx = w - 26, cy = 26;
        g.fillStyle = 'rgb(40,110,205)'; g.beginPath(); g.arc(cx, cy, 18, 0, Math.PI * 2); g.fill();
        g.strokeStyle = '#fff'; g.lineWidth = 2; g.stroke();
        g.fillStyle = '#fff'; g.font = 'italic bold 20px Georgia, serif'; g.fillText('i', cx, cy + 1);
      }, function (x, y) { if (x > Wt - 52 && y < 52) onInfo(); else onOpen(); }, 'learn-tile');
    }
    function wrapText(g, text, x, y, maxW, lh) {
      var words = text.split(' '), lines = [], cur = '';
      words.forEach(function (w) { var test = cur ? cur + ' ' + w : w; if (g.measureText(test).width > maxW && cur) { lines.push(cur); cur = w; } else cur = test; });
      lines.push(cur);
      lines.forEach(function (l, i) { g.fillText(l, x, y + (i - (lines.length - 1) / 2) * lh); });
    }

    // lesson
    var boardWrap = el('div', { class: 'learn-board' }), boardCv = el('canvas'), panel = el('div', { class: 'learn-panel' });
    boardWrap.appendChild(boardCv);
    lesson.appendChild(boardWrap); lesson.appendChild(panel);
    var lTitle = UI.label('', 'title', null, true), lText = UI.label('', 'soft pre', null, true), lTask = UI.label('', 'bold big pre', Pal.accentBlue(), true),
      lFeedback = UI.label('', 'bold big pre', Pal.accentGreen(), true), modeBox = el('div', { class: 'learn-modes' });
    var btnNew = UI.button('New exercise', ORANGE, newExercise, 'wide tall');
    UI.colors(btnNew, ORANGE, C(255, 255, 255));
    var btnBack = UI.button('← All lessons', Pal.btn(), backHome, 'wide tall');
    [lTitle, lText, lTask, lFeedback, el('div', { class: 'grow' }), modeBox, btnNew, btnBack].forEach(function (x) { panel.appendChild(x); });

    function cell() { return boardCv.clientWidth / 8; }
    function drawBoard() {
      var size = Math.floor(boardWrap.clientWidth / 8) * 8;
      if (size <= 0) return;
      var g = Gfx.setup(boardCv, size, size), s = size / 8, force = Theme.pieceSet().look === Theme.INVISIBLE, bt = Theme.board(), p = S.pos;
      var dots = dotsFor();
      g.font = Gfx.font(Math.max(9, s * 0.17), true);
      for (var sq = 0; sq < 64; sq++) {
        var r = sq >> 3, c = sq & 7, x = c * s, y = r * s, light = (r + c) % 2 === 0, over = null;
        g.fillStyle = css(light ? bt.light : bt.dark); g.fillRect(x, y, s, s);
        if (sq === p.lastFrom || sq === p.lastTo) over = 'rgba(255,225,60,0.37)';
        if (sq === S.selected) over = 'rgba(255,215,40,0.51)';
        if (sq === S.green) over = 'rgba(60,200,80,0.55)';
        if (sq === S.red) over = 'rgba(230,50,40,0.59)';
        if (over) { g.fillStyle = over; g.fillRect(x, y, s, s); }
        g.fillStyle = css(light ? bt.dark : bt.light);
        if (c === 0) { g.textAlign = 'left'; g.textBaseline = 'top'; g.fillText(String(8 - r), x + 2, y + 1); }
        if (r === 7) { g.textAlign = 'right'; g.textBaseline = 'bottom'; g.fillText('abcdefgh'[c], x + s - 3, y + s - 2); }
        if (p.b[sq]) Gfx.drawPiece(g, p.b[sq], x + s * 0.04, y + s * 0.04, s * 0.92, s * 0.92, force);
      }
      dots.forEach(function (dq) {
        var x = (dq & 7) * s, y = (dq >> 3) * s;
        if (p.b[dq] === 0) { g.fillStyle = 'rgba(0,0,0,0.31)'; g.beginPath(); g.arc(x + s / 2, y + s / 2, s * 0.16, 0, Math.PI * 2); g.fill(); }
        else { g.strokeStyle = 'rgba(0,0,0,0.43)'; g.lineWidth = s * 0.08; g.beginPath(); g.arc(x + s / 2, y + s / 2, s * 0.44, 0, Math.PI * 2); g.stroke(); }
      });
    }
    var ro = new ResizeObserver(function () { drawBoard(); });
    ro.observe(boardWrap);
    boardCv.addEventListener('click', function (e) {
      var r = boardCv.getBoundingClientRect(), s = r.width / 8;
      var c = Math.floor((e.clientX - r.left) / s), row = Math.floor((e.clientY - r.top) / s);
      if (c >= 0 && c <= 7 && row >= 0 && row <= 7) onSquare(row * 8 + c);
    });

    function after(ms, fn) { cancelTimer(); S.timer = setTimeout(function () { S.timer = null; fn(); }, ms); }
    function cancelTimer() { if (S.timer) clearTimeout(S.timer); S.timer = null; }
    function backHome() { cancelTimer(); lesson.style.display = 'none'; home.style.display = ''; }
    function setTexts(task, feedback, good) {
      S.taskKey = task;
      lTask.textContent = t(task);
      lFeedback.textContent = t(feedback);
      lFeedback.style.color = css(good ? Pal.accentGreen() : Pal.accentRed());
    }
    function setModeButtons(list) {
      modeBox.innerHTML = '';
      list.forEach(function (e) { modeBox.appendChild(UI.button(e[0], Pal.view(), e[1], 'wide tall')); });
    }
    function showLesson(title, text) {
      home.style.display = 'none'; lesson.style.display = '';
      lTitle.textContent = t(title); lText.textContent = t(text);
      d.body.scrollTop = 0;
    }
    function openPiece(tp) {
      S.piece = tp;
      showLesson(PIECE_NAMES[tp], pieceInfo(tp));
      var b = [['Try it out', startExplore], ['Exercise: capture them all', startCapture]];
      if (tp === N) b.push(['Exercise: fork', function () { startRule(FORK); }]);
      setModeButtons(b);
      startExplore();
    }
    function openRule(k) { showLesson(RULE_TITLES[k], RULE_INFO[k]); setModeButtons([]); startRule(k); }
    function newExercise() { if (S.mode === EXPLORE || S.mode === CAPTURE) startCapture(); else startRule(S.kind); }
    function showPos(p) { S.pos = p; drawBoard(); }
    function resetMarks() { S.selected = S.red = S.green = -1; S.locked = false; }
    function remaining(p) { return p.b.filter(function (v) { return v < 0; }).length; }
    function startExplore() {
      cancelTimer(); S.mode = EXPLORE; S.kind = null; resetMarks();
      var p = new Position();
      if (S.piece === P) { p.b[52] = P; p.b[43] = -P; } else p.b[35] = S.piece;
      UI.setText(btnNew, 'Start the exercise');
      setTexts(t('Click the piece and then one of the marked squares. Move it around and see where it can go.') +
        (S.piece === P ? ' ' + t('Try capturing the black pawn!') : ''), '', true);
      showPos(p);
    }
    function startCapture() {
      cancelTimer(); S.mode = CAPTURE; S.kind = null; resetMarks();
      S.start = capturePuzzle(S.piece);
      UI.setText(btnNew, 'New exercise');
      setTexts('Capture ALL the black pieces!\nEvery move must capture a piece – you may not move to an empty square!', t(remaining(S.start) + ' pieces left'), true);
      showPos(S.start.clone());
    }
    function q(queen, rook) { var v = S.forkTarget >= 0 ? Math.abs(S.start.b[S.forkTarget]) : Q; return v === Q ? queen : rook; }
    function startRule(k) {
      cancelTimer(); S.mode = RULE; S.kind = k; resetMarks(); S.hist = []; S.forkStage = 0;
      UI.setText(btnNew, 'New exercise');
      if (k === EN_PASSANT) {
        var pz = enPassantPuzzle();
        S.start = pz[0]; S.locked = true;
        setTexts("Watch Black's next move …", '', true);
        showPos(pz[1]);
        after(1100, function () {
          S.locked = false;
          setTexts("Black's pawn just jumped two squares and landed next to your pawn. Capture it en passant!", '', true);
          showPos(S.start.clone());
        });
        return;
      }
      if (k === CASTLE) {
        S.start = castlePuzzle();
        setTexts('Castle! But careful: on one side the king would pass through an attacked square. Click the king, then the square two steps to the left or right.', '', true);
      } else if (k === MATE) { S.start = fromPool(MATE_FENS); setTexts('Checkmate the black king in one move!', '', true); }
      else if (k === STALEMATE) { S.start = fromPool(STALE_FENS); setTexts('Put Black in stalemate with one move: Black must NOT be in check, but must have no legal move left.', '', true); }
      else if (k === PERPETUAL) {
        S.start = perpetualPuzzle(); S.hist.push(S.start);
        setTexts('Black has much more material and would win. Save the game: give check with EVERY move until the same position has appeared three times!', '', true);
      } else if (k === FORK) {
        var fp = forkPuzzle(); S.start = fp[0]; S.forkTarget = fp[1];
        setTexts(q('Find a knight fork: jump to a square where the knight gives check AND attacks the black queen at the same time.',
          'Find a knight fork: jump to a square where the knight gives check AND attacks the black rook at the same time.'), '', true);
      }
      showPos(S.start.clone());
    }
    function retry() { resetMarks(); S.hist = S.kind === PERPETUAL ? [S.start] : []; S.forkStage = 0; showPos(S.start.clone()); }
    function showDots() { return !(S.mode === RULE && S.kind === CASTLE); }
    function dotsFor() {
      if (S.selected < 0 || !showDots()) return [];
      if (S.mode === RULE) {
        var out = [];
        Rules.legalMoves(S.pos).forEach(function (m) { if (m.from === S.selected && out.indexOf(m.to) < 0) out.push(m.to); });
        return out;
      }
      return pieceTargets(S.pos.b, S.selected);
    }
    function onSquare(sq) {
      if (S.locked) return;
      if (S.mode === RULE && !S.pos.whiteToMove) return;
      if (S.selected < 0 || S.pos.b[sq] > 0) {
        S.selected = sq === S.selected || S.pos.b[sq] <= 0 ? -1 : sq;
        showPos(S.pos);
        return;
      }
      var from = S.selected;
      S.selected = -1;
      if (S.mode === RULE) {
        var ms = Rules.legalMoves(S.pos);
        for (var i = 0; i < ms.length; i++) {
          if (ms[i].from === from && ms[i].to === sq) { ruleMove(Rules.Move(from, sq, ms[i].promo === 0 ? 0 : Q)); return; }
        }
        if (S.kind === CASTLE && S.pos.b[from] === K && (sq === 58 || sq === 62)) setTexts(S.taskKey, 'Not allowed! On this side the king would pass through (or land on) a square attacked by Black.', false);
        else if (!showDots()) setTexts(S.taskKey, 'That move is not possible.', false);
        showPos(S.pos);
        return;
      }
      if (pieceTargets(S.pos.b, from).indexOf(sq) < 0) { showPos(S.pos); return; }
      var n = S.pos.clone(), capture = n.b[sq] < 0;
      n.b[sq] = n.b[from]; n.b[from] = 0; n.lastFrom = from; n.lastTo = sq;
      if (S.mode === EXPLORE) {
        if (n.b[sq] === P && (sq >> 3) === 0) { n.b[sq] = Q; setTexts(S.taskKey, 'Promotion! The pawn reached the last row and became a queen.', true); }
        else if (capture) setTexts(S.taskKey, 'Captured!', true);
        showPos(n);
        return;
      }
      if (!capture) { S.red = sq; showPos(n); fail('Oops – that square was empty. Every move must capture a piece!'); return; }
      Sounds.capture();
      showPos(n);
      var left = remaining(n);
      if (left === 0) { success('Excellent! You captured all the pieces.'); return; }
      if (!pieceTargets(n.b, sq).some(function (x) { return n.b[x] < 0; })) { S.red = sq; fail('No piece can be captured from here any more – try a different order!'); return; }
      setTexts(S.taskKey, left + ' ' + (left === 1 ? 'piece left' : 'pieces left'), true);
    }
    function ruleMove(m) {
      var before = S.pos, aft = Rules.apply(S.pos, m), pawn = Math.abs(before.b[m.from]) === P, k = S.kind, r;
      showPos(aft);
      if (k === EN_PASSANT) {
        if (pawn && m.to === before.ep) success("Perfect – that's en passant! Your pawn captured the black pawn as if it had moved only one square.");
        else { S.red = m.to; fail('That was not the en passant capture. Move your pawn diagonally behind the black pawn.'); }
      } else if (k === CASTLE) {
        if (before.b[m.from] === K && Math.abs(m.to - m.from) === 2) success('Well done! You castled: the king moved two squares and the rook jumped over him.');
        else { S.red = m.to; fail("That's not castling. Click the king and then the square two steps to the side."); }
      } else if (k === MATE) {
        r = Rules.result(aft);
        if (r === Rules.CHECKMATE) { S.green = m.to; success('Checkmate! The black king cannot escape.'); }
        else {
          S.red = m.to;
          fail(Rules.inCheck(aft) ? 'Check – but not mate. The king can still escape or capture.' : r === Rules.STALEMATE ? "Oh no – that's stalemate, which is only a draw!" : "That's not checkmate. Try again!");
        }
      } else if (k === STALEMATE) {
        r = Rules.result(aft);
        if (r === Rules.STALEMATE) { S.green = m.to; success('Stalemate! Black is not in check but cannot move – the game is a draw.'); }
        else {
          S.red = m.to;
          fail(r === Rules.CHECKMATE ? "That's checkmate, not stalemate! In stalemate the king must NOT be in check." :
            Rules.inCheck(aft) ? "That's check. In stalemate the king must NOT be in check." : 'Black can still move. Take away every move without giving check.');
        }
      } else if (k === PERPETUAL) {
        if (!Rules.inCheck(aft)) { S.red = m.to; fail('No check! Now Black would use the extra material and win. Every move must be check.'); return; }
        S.hist.push(aft);
        if (checkRepetition()) return;
        S.locked = true;
        setTexts(S.taskKey, t('Check!') + ' ' + t(repeatText()), true);
        after(650, function () {
          var replies = Rules.legalMoves(S.pos);
          if (!replies.length) { success('Checkmate – even better than a draw!'); return; }
          var n = Rules.apply(S.pos, replies[rr(replies.length)]);
          S.hist.push(n);
          showPos(n);
          if (checkRepetition()) return;
          S.locked = false;
          setTexts(S.taskKey, t('The king escaped.') + ' ' + t(repeatText()) + ' ' + t('Give check again!'), true);
        });
      } else if (k === FORK) {
        if (S.forkStage === 0) {
          var fork = before.b[m.from] === N && Rules.inCheck(aft) && knightHits(m.to, S.forkTarget);
          if (!fork) {
            S.red = m.to;
            fail(q("That's not a fork. Look for a knight jump that checks the king AND attacks the queen.", "That's not a fork. Look for a knight jump that checks the king AND attacks the rook."));
            return;
          }
          S.green = m.to; S.locked = true;
          setTexts(S.taskKey, q('Fork! The knight attacks the king and the queen. Black has to save the king …', 'Fork! The knight attacks the king and the rook. Black has to save the king …'), true);
          drawBoard();
          after(1000, function () {
            var replies = Rules.legalMoves(S.pos);
            if (!replies.length) { success("That's even checkmate!"); return; }
            S.green = -1;
            showPos(Rules.apply(S.pos, replies[rr(replies.length)]));
            S.forkStage = 1; S.locked = false;
            setTexts(q('Now take the queen!', 'Now take the rook!'), '', true);
          });
        } else if (m.to === S.forkTarget) { S.green = m.to; success(q('You won the queen with a fork. Great job!', 'You won the rook with a fork. Great job!')); }
        else { S.red = m.to; fail(q('You missed the queen! Try again.', 'You missed the rook! Try again.')); }
      }
    }
    function repeatCount() { var key = Rules.repetitionKey(S.hist[S.hist.length - 1]); return S.hist.filter(function (p) { return Rules.repetitionKey(p) === key; }).length; }
    function repeatText() { var n = repeatCount(); return n <= 1 ? '' : 'This position has now appeared ' + n + ' times.'; }
    function checkRepetition() {
      if (Rules.resultInHistory(S.hist, S.hist.length - 1) !== Rules.REPETITION) return false;
      success('Draw by threefold repetition! The same position appeared three times – you saved the game with perpetual check.');
      return true;
    }
    function success(text) {
      cancelTimer(); S.locked = true;
      UI.setText(btnNew, 'Next exercise');
      Sounds.check();
      setTexts(S.taskKey, text, true);
      drawBoard();
    }
    function fail(text) {
      S.locked = true;
      setTexts(S.taskKey, t(text) + '\n' + t('The exercise starts again …'), false);
      drawBoard();
      after(1900, retry);
    }
    return d.show().then(function () { cancelTimer(); ro.disconnect(); });
  }

  root.Learn = { open: open, pieceTargets: pieceTargets, canClear: canClear };
})(typeof self !== 'undefined' ? self : this);
