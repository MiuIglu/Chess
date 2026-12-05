/* All dialogs of the game. Port of src/Dialogs.cs and L.Choose (src/Lang.cs). Every function returns a promise. */
(function (root) {
  'use strict';
  var Pal = Theme.Pal, C = Theme.C, css = Theme.css, el = UI.el, t = function (s) { return Lang.t(s); }, f = Lang.f;
  var D = {};

  function pieceCanvas(v, size, back) {
    return UI.paintBox(size, size, function (g, w, h) {
      if (back) { g.fillStyle = css(back); g.fillRect(0, 0, w, h); }
      Gfx.drawPiece(g, v, 0, 0, w, h, true);
    });
  }

  // ---------------------------------------------------------------- promotion and name
  D.askPromotion = function (white) {
    var d = new UI.Dialog('Promotion – choose a piece', 430, { cancelValue: Rules.Q, cls: 'promo' });
    var b = Theme.board(), row = el('div', { class: 'promo-row' });
    [Rules.Q, Rules.R, Rules.B, Rules.N].forEach(function (o, i) {
      var c = pieceCanvas(white ? o : -o, 92, i % 2 === 0 ? b.light : b.dark);
      c.style.cursor = 'pointer';
      c.addEventListener('click', function () { d.close(o); });
      row.appendChild(c);
    });
    d.add(row);
    return d.show();
  };
  /* The entered name, or null if cancelled. */
  D.askName = function (dflt) {
    var d = new UI.Dialog('Save game', 440, { cancelValue: null });
    d.add(UI.label('Name of the game:', 'bold'));
    var tb = el('input', { type: 'text', class: 'text-input', maxlength: '80' });
    tb.value = dflt;
    d.add(tb);
    d.button('Save', Pal.green(), function () { return tb.value.trim() || dflt; }, true);
    d.button('Cancel', Pal.btn(), null);
    tb.addEventListener('keydown', function (e) { if (e.key === 'Enter') { e.preventDefault(); d.close(tb.value.trim() || dflt); } });
    var p = d.show();
    setTimeout(function () { tb.focus(); tb.select(); }, 0);
    return p;
  };

  // ---------------------------------------------------------------- trainer
  var TRAINER_COLORS = ['White', 'Black', 'Random', 'Alternate'];
  function colorChoice(d, current) {
    d.add(UI.label('Your color', 'bold big'));
    var tg = UI.toggles(TRAINER_COLORS, current, 'four');
    d.add(tg.el);
    return tg;
  }
  /* Short color picker before a trainer game when the intro is switched off. */
  D.askTrainerColor = function (color) {
    var d = new UI.Dialog('Personal Trainer', 520, { cancelValue: null });
    var tg = colorChoice(d, color);
    d.button('Start training', Pal.menuPurple(), function () { return tg.value(); }, true);
    d.button('Cancel', Pal.btn(), null);
    return d.show();
  };
  var TRAINER_INTRO = 'The trainer is an opponent that adapts to the way you play.\n\n' +
    '•  It starts at 800 Elo.\n' +
    '•  After each of your moves, Stockfish checks how good it was:\n' +
    '     Excellent +6   ·   Good +3   ·   Inaccuracy −1\n' +
    '     Mistake −5   ·   Blunder −10\n' +
    '•  Win a game: +40   ·   Lose: −40   ·   Draw: +5\n' +
    '•  Its rating is saved, so it keeps adapting game after game.\n' +
    '•  Choose your color below. No take-backs!\n\n' +
    'Play your best moves and the trainer grows with you.';
  var MIDDLE_INTRO = 'Skip the opening and jump straight into the middlegame.\n\n' +
    '•  You start in a random middlegame position – the opening is over, and maybe some pieces have already been traded.\n' +
    '•  Every position is new: none is ever given to you twice.\n' +
    "•  Your opponent is your Personal Trainer at its current Elo. This training doesn't change your rating.\n" +
    '•  When only a few pieces are left (for example just rooks, or a knight each), you can choose to finish the training or play on until the end.';
  var END_INTRO = 'Practise the most important phase for winning games: the endgame.\n\n' +
    '•  You start in a random endgame with little material – for example rook vs rook, knight vs bishop or two rooks each, plus some pawns.\n' +
    '•  Positions are roughly balanced, and none is ever given to you twice.\n' +
    "•  Your opponent is your Personal Trainer at its current Elo. This training doesn't change your rating.\n" +
    '•  Play until checkmate or a draw (stalemate, repetition, 50-move rule).';
  /* Explains the trainer / the training before it starts. Resolves [color, don't show again] or null. */
  D.showTrainerIntro = function (kind, currentElo, color) {
    var title = kind === Training.MIDDLEGAME ? 'Middlegame Training' : kind === Training.ENDGAME ? 'Endgame Training' : 'Personal Trainer';
    var body = kind === Training.MIDDLEGAME ? MIDDLE_INTRO : kind === Training.ENDGAME ? END_INTRO : TRAINER_INTRO;
    var d = new UI.Dialog(title, 520, { cancelValue: null });
    d.add(UI.label(title, 'h2', Pal.accentPurple()));
    d.add(UI.label(body, 'pre soft'));
    d.add(UI.label(t('Current trainer rating:  ' + currentElo + ' Elo'), 'bold big', Pal.accentYellow(), true));
    var tg = colorChoice(d, color);
    var dont = UI.check("Don't show this again", false, 'dim');
    d.add(dont.el);
    d.button('Start training', Pal.menuPurple(), function () { return [tg.value(), dont.input.checked]; }, true);
    d.button('Cancel', Pal.btn(), null);
    return d.show();
  };

  // ---------------------------------------------------------------- design
  var INVISIBLE_INFO = 'Invisible pieces\n\n' +
    'With this set the pieces are NOT shown on the board – the squares stay empty. You have to remember where every piece is, like playing blindfold.\n\n' +
    'You still play normally: click the square of one of your pieces, and its legal moves are shown. Captured pieces and the promotion choice stay visible.\n\n' +
    'Choose another piece set at any time to see the pieces again.';

  function pickFiles(accept, multiple) {
    return new Promise(function (resolve) {
      var inp = el('input', { type: 'file', accept: accept, style: { display: 'none' } });
      if (multiple) inp.multiple = true;
      inp.addEventListener('change', function () { resolve(inp.files && inp.files.length ? inp.files : null); inp.remove(); });
      document.body.appendChild(inp);
      inp.click();
    });
  }
  function tile(draw, selected, deletable, onClick, tip) {
    var T = 84;
    var c = UI.paintBox(T, T, function (g, w, h) {
      g.fillStyle = css(Pal.background()); g.fillRect(0, 0, w, h);
      draw(g, 4, 4, w - 8, h - 8);
      if (deletable) {   // own uploaded design: a red × deletes it
        var dd = Math.max(18, w / 4), x = w - dd - 4, y = h - dd - 4;
        g.fillStyle = 'rgb(210,60,50)'; g.beginPath(); g.arc(x + dd / 2, y + dd / 2, dd / 2, 0, Math.PI * 2); g.fill();
        g.strokeStyle = '#fff'; g.lineWidth = Math.max(2, dd / 8); var m = dd / 3;
        g.beginPath(); g.moveTo(x + m, y + m); g.lineTo(x + dd - m, y + dd - m); g.moveTo(x + dd - m, y + m); g.lineTo(x + m, y + dd - m); g.stroke();
      }
      if (selected) {
        g.strokeStyle = 'rgb(129,182,76)'; g.lineWidth = 4; g.strokeRect(2, 2, w - 4, h - 4);
        var d2 = w * 0.3, cx = w - d2 - 7, cy = 7;
        g.fillStyle = 'rgb(129,182,76)'; g.beginPath(); g.arc(cx + d2 / 2, cy + d2 / 2, d2 / 2, 0, Math.PI * 2); g.fill();
        g.strokeStyle = css(Pal.text()); g.lineWidth = Math.max(2, d2 / 7);
        g.beginPath(); g.moveTo(cx + d2 * 0.25, cy + d2 * 0.52); g.lineTo(cx + d2 * 0.43, cy + d2 * 0.7); g.lineTo(cx + d2 * 0.76, cy + d2 * 0.32); g.stroke();
      }
    }, function (x, y) { onClick(deletable && x > T - Math.max(18, T / 4) - 6 && y > T - Math.max(18, T / 4) - 6); }, 'tile');
    if (tip) c.title = tip;
    return c;
  }
  function uploadTile(onClick, tip) {
    return tile(function (g, x, y, w, h) {
      g.setLineDash([5, 4]); g.strokeStyle = css(Pal.textDim()); g.lineWidth = 2; g.strokeRect(x + 2, y + 2, w - 5, h - 5); g.setLineDash([]);
      g.fillStyle = css(Pal.textDim()); g.textAlign = 'center'; g.textBaseline = 'top';
      g.font = Gfx.font(26, true); g.fillText('+', x + w / 2, y + 6);
      g.font = Gfx.font(12, true); g.fillText(t('Upload'), x + w / 2, y + h * 0.6);
    }, false, false, onClick, t(tip));
  }

  /* Lets the player pick a board and a piece set; resolves true if something was changed and saved. */
  D.showDesign = function () {
    var oldBoard = Theme.board().name, oldPieces = Theme.pieceSet().name, filesChanged = false;
    var d = new UI.Dialog('Design', 900, { cancelValue: false, cls: 'design' });
    var left = el('div', { class: 'design-left' }), right = el('div', { class: 'design-right' });
    d.add(el('div', { class: 'design-wrap' }, [left, right]));
    var demo = [[-4, -2, -6, -5], [-1, -1, 0, -3], [0, 3, 1, 0], [4, 5, 6, 2]];
    var preview = UI.paintBox(280, 280, function (g, w) {
      var sq = w / 4;
      for (var r = 0; r < 4; r++) for (var c = 0; c < 4; c++) {
        Gfx.fillSquare(g, c * sq, r * sq, sq, sq, (r + c) % 2 === 0);
        Gfx.drawPiece(g, demo[r][c], c * sq, r * sq, sq, sq);
      }
    }, null, 'preview');
    var names = UI.label('', 'soft small pre', null, true);
    right.appendChild(preview);
    right.appendChild(names);
    right.appendChild(UI.label('Own designs:\nBoard = 1 square picture of the whole board (PNG, JPG or BMP).\n' +
      'Pieces = 12 PNG files named wK, wQ, wR, wB, wN, wP, bK, bQ, bR, bB, bN, bP.\nClick the red × on your own design to delete it.', 'dim small pre'));

    function uploadBoard() {
      pickFiles('image/png,image/jpeg,image/bmp,image/webp,image/*', false).then(function (files) {
        if (!files) return;
        return Theme.importBoard(files[0]).then(function (r) {
          if (r[0]) return UI.msg(r[0], 'Upload board', 'ok', 'warning');
          filesChanged = true;
          Theme.boardIndex = Theme.boards.indexOf(r[1]);
          build();
        });
      });
    }
    function uploadPieces() {
      pickFiles('image/png', true).then(function (files) {
        if (!files) return;
        return Theme.importPieces(files).then(function (r) {
          if (r[0]) return UI.msg(r[0], 'Upload pieces', 'ok', 'warning');
          filesChanged = true;
          Theme.pieceIndex = Theme.pieces.indexOf(r[1]);
          build();
        });
      });
    }
    function head(text, btnText, onClick, tip) {
      var b = UI.button(btnText, Pal.btn(), onClick, 'small');
      b.title = t(tip);
      return el('div', { class: 'design-head' }, [UI.label(text, 'h3'), b]);
    }
    function build() {
      left.innerHTML = '';
      left.appendChild(head('Board', 'Upload board…', uploadBoard, 'One square picture of the whole 8x8 board (PNG, JPG or BMP), light square top-left'));
      var bg = el('div', { class: 'tiles' });
      Theme.boards.forEach(function (bt, i) {
        var del = Theme.isCustomBoard(bt);
        bg.appendChild(tile(function (g, x, y, w) {
          var h = w / 2;
          for (var q = 0; q < 4; q++) Gfx.fillSquare(g, x + (q % 2) * h, y + Math.floor(q / 2) * h, h, h, q === 0 || q === 3, bt);
        }, i === Theme.boardIndex, del, function (onX) {
          if (onX) {
            UI.msg(f('Delete your board "{0}"?\n\nThe picture is removed from the app. This can\'t be undone.', t(bt.name)), 'Delete board', 'yesno', 'question')
              .then(function (r) { if (r === 'yes') Theme.deleteBoard(bt).then(function () { filesChanged = true; build(); }); });
            return;
          }
          Theme.boardIndex = i;
          build();
        }, t(bt.name) + (del ? '  ' + t('(click × to delete)') : '')));
      });
      bg.appendChild(uploadTile(uploadBoard, 'Upload your own board (one square picture: PNG, JPG or BMP)'));
      left.appendChild(bg);
      left.appendChild(head('Pieces', 'Upload pieces…', uploadPieces, '12 PNG pictures with transparent background, named wK wQ wR wB wN wP bK bQ bR bB bN bP'));
      var pg = el('div', { class: 'tiles' });
      Theme.pieces.forEach(function (ps, i) {
        var del = Theme.isCustomSet(ps);
        pg.appendChild(tile(function (g, x, y, w, h) {
          Gfx.fillSquare(g, x, y, w, h, true);
          if (ps.look === Theme.INVISIBLE) { Gfx.dashedKnight(g, x + 4, y + 2, w - 8, h - 8); return; }
          var hh = w / 2;
          Gfx.drawStyledPiece(g, Rules.N, x - 8, y + hh * 0.2, hh + 18, hh + 18, ps);
          Gfx.drawStyledPiece(g, -Rules.N, x + hh - 10, y + hh * 0.2, hh + 18, hh + 18, ps);
        }, i === Theme.pieceIndex, del, function (onX) {
          if (onX) {
            UI.msg(f('Delete your pieces "{0}"?\n\nThe pictures are removed from the app. This can\'t be undone.', t(ps.name)), 'Delete pieces', 'yesno', 'question')
              .then(function (r) { if (r === 'yes') Theme.deletePieces(ps).then(function () { filesChanged = true; build(); }); });
            return;
          }
          var wasInvisible = Theme.pieceSet().look === Theme.INVISIBLE;
          Theme.pieceIndex = i;
          build();
          if (Theme.pieceSet().look === Theme.INVISIBLE && !wasInvisible && Theme.showInvisibleInfo) {
            UI.msgWithCheck(INVISIBLE_INFO, 'Invisible pieces', 'ok', 'info', 0, "Don't show this again").then(function (r) {
              if (r.checked) { Theme.showInvisibleInfo = false; Theme.save(); }
            });
          }
        }, t(ps.name) + (del ? '  ' + t('(click × to delete)') : '')));
      });
      pg.appendChild(uploadTile(uploadPieces, 'Upload your own pieces (12 PNG files: wK wQ wR wB wN wP bK bQ bR bB bN bP)'));
      left.appendChild(pg);
      names.textContent = t('Board:') + '  ' + t(Theme.board().name) + '\n' + t('Pieces:') + '  ' + t(Theme.pieceSet().name);
      preview.repaint();
    }
    build();
    d.button('Save', Pal.green(), 'ok', true);
    d.button('Cancel', Pal.btn(), false);
    return d.show().then(function (r) {
      if (r === 'ok') { Theme.save(); return true; }
      Theme.boardIndex = Math.max(0, Theme.boards.findIndex(function (b) { return b.name === oldBoard; }));
      Theme.pieceIndex = Math.max(0, Theme.pieces.findIndex(function (s) { return s.name === oldPieces; }));
      if (filesChanged) Theme.save();
      return filesChanged;
    });
  };

  // ---------------------------------------------------------------- colors
  /* All color themes as small previews; resolves the chosen one or null. */
  D.pickTheme = function (current) {
    var d = new UI.Dialog('Color theme', 740, { cancelValue: null });
    d.add(UI.label('Color theme', 'h2'));
    var grid = el('div', { class: 'theme-grid' });
    Theme.COLOR_THEMES.forEach(function (th) {
      grid.appendChild(UI.paintBox(220, 120, function (g, W, H) {
        var back = th.backgroundOrDefault(), cs = th.buttonsOrDefault(), bw = (W - 24 - 4 * 6) / 5;
        g.fillStyle = css(back); g.fillRect(0, 0, W, H);
        for (var k = 0; k < 5; k++) { g.fillStyle = css(cs[k]); g.fillRect(12 + k * (bw + 6), 52, bw, 34); }
        g.fillStyle = css(Pal.textOn(back)); g.font = Gfx.font(16, true); g.textBaseline = 'top'; g.textAlign = 'left';
        g.fillText(t(th.name), 10, 14);
        var sel = current && current.name === th.name;
        g.strokeStyle = sel ? 'rgb(129,182,76)' : 'rgba(128,128,128,0.35)'; g.lineWidth = sel ? 5 : 1;
        var o = sel ? 2.5 : 0.5; g.strokeRect(o, o, W - 2 * o, H - 2 * o);
      }, function () { d.close(th); }, 'theme-tile'));
    });
    d.add(grid);
    d.button('Cancel', Pal.btn(), null);
    return d.show();
  };
  function hsl(h, s, l) {
    var c = (1 - Math.abs(2 * l - 1)) * s, x = c * (1 - Math.abs(h / 60 % 2 - 1)), m = l - c / 2, r = 0, g = 0, b = 0;
    if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
    else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
    return C(Math.trunc((r + m) * 255), Math.trunc((g + m) * 255), Math.trunc((b + m) * 255));
  }
  /* 18 hues x 8 shades, last row 18 grays. */
  function paletteColor(r, c) {
    if (r === 8) { var v = Math.trunc(c * 255 / 17); return C(v, v, v); }
    var l = [0.12, 0.2, 0.3, 0.4, 0.52, 0.64, 0.76, 0.88][r], sat = r === 0 || r === 7 ? 0.55 : 0.7;
    return hsl(c * 360 / 18, sat, l);
  }
  /* Large color palette. Resolves [accepted, color or null for "Default"]. */
  D.pickColor = function (title, current, dflt) {
    var d = new UI.Dialog(title, 640, { cancelValue: [false, current] }), state = current;
    var grid = el('div', { class: 'swatches' }), cells = [];
    for (var r = 0; r < 9; r++) for (var c = 0; c < 18; c++) {
      (function (col) {
        var s = el('button', { class: 'swatch', type: 'button', style: { background: css(col) } });
        s.col = col;
        s.addEventListener('click', function () { state = col; show(); });
        cells.push(s); grid.appendChild(s);
      })(paletteColor(r, c));
    }
    d.add(grid);
    var pv = el('div', { class: 'swatch-preview' }), name = el('span', { class: 'lbl' });
    d.add(el('div', { class: 'swatch-row' }, [pv, name]));
    function show() {
      pv.style.background = css(state || dflt);
      name.textContent = state ? Theme.toText(state) : t('Default');
      cells.forEach(function (s) {
        var on = state && s.col[0] === state[0] && s.col[1] === state[1] && s.col[2] === state[2];
        s.style.outline = on ? '3px solid ' + css(Pal.textOn(s.col)) : 'none';
      });
    }
    d.foot.appendChild(UI.button('Default', Pal.btn(), function () { state = null; show(); }));
    d.button('OK', Pal.green(), function () { return [true, state]; }, true);
    d.button('Cancel', Pal.btn(), [false, current]);
    show();
    return d.show();
  };
  var BUTTON_GROUPS = ['Play a Friend, Save, Open', 'Play the Computer, Review', 'Personal Trainer, Middlegame, Endgame', 'Saved Games', 'All other buttons'];
  function defaultButtonColors() {
    var saved = Pal.buttonColors();
    Pal.setButtonColors([null, null, null, null, null]);
    var out = [Pal.green(), Pal.menuBlue(), Pal.menuPurple(), Pal.menuBrown(), Pal.btn()];
    Pal.setButtonColors(saved);
    return out;
  }
  /* One color per group of buttons; colors = green, blue, purple, brown, gray (null = default). */
  D.showButtonColors = function (colors) {
    var defaults = defaultButtonColors(), work = colors.slice(), btns = [];
    var d = new UI.Dialog('Button colors', 520, { cancelValue: false });
    d.add(UI.label('Button colors', 'h2'));
    d.add(UI.label('Click a button to choose its color.', 'dim small'));
    BUTTON_GROUPS.forEach(function (n, i) {
      var b = UI.button(n, work[i] || defaults[i], function () {
        D.pickColor(BUTTON_GROUPS[i], work[i], defaults[i]).then(function (r) {
          if (r[0]) { work[i] = r[1]; UI.colors(b, r[1] || defaults[i]); }
        });
      }, 'wide tall');
      btns.push(b);
      d.add(b);
    });
    d.foot.appendChild(UI.button('Reset all', Pal.btn(), function () { for (var i = 0; i < 5; i++) { work[i] = null; UI.colors(btns[i], defaults[i]); } }));
    d.button('OK', Pal.green(), true, true);
    d.button('Cancel', Pal.btn(), false);
    return d.show().then(function (ok) { if (ok) for (var i = 0; i < 5; i++) colors[i] = work[i]; });
  };

  /* General settings (gear button). Resolves true if something was saved. */
  D.showSettings = function () {
    var d = new UI.Dialog('Settings', 520, { cancelValue: false });
    var st = { dark: Pal.dark, bg: Pal.customBackground }, btnColors = Pal.buttonColors();
    var mode = UI.button('', Pal.btn(), function () { st.dark = !st.dark; showMode(); showTheme(); }, 'mode');
    mode.title = t('Click to switch between dark and light mode');
    d.add(el('div', { class: 'row-between' }, [UI.label('Settings', 'h2'), mode]));
    function option(title, hint, on, test) {
      var cb = UI.check(title, on, 'strong');
      var row = el('div', { class: 'option' }, [el('div', { class: 'row-between' }, [cb.el, test ? UI.button('▶ Test', Pal.btn(), test, 'small') : null]), UI.label(hint, 'dim small indent')]);
      d.add(row);
      return cb.input;
    }
    var check = option('Sound when a king is in check', 'Plays a short chime after every move that gives check.', Theme.soundCheck, Sounds.previewCheck);
    var capture = option('Sound when a piece is captured', 'Plays a short "clack" when a piece is taken.', Theme.soundCapture, Sounds.previewCapture);
    var last = option('Highlight the last move', "Marks the square the opponent's piece just moved to.", Theme.highlightLastMove, null);
    d.add(UI.label('Colors', 'h3'));
    var sw = el('span', { class: 'mini-swatch' });
    var bgButton = UI.button('Background color', Pal.btn(), function () {
      D.pickColor('Background color', st.bg, st.dark ? C(8, 8, 8) : C(250, 250, 248)).then(function (r) { if (r[0]) st.bg = r[1]; showTheme(); });
    }, 'wide tall');
    bgButton.insertBefore(sw, bgButton.firstChild);
    var colorsButton = UI.button('Button colors…', Pal.btn(), function () { D.showButtonColors(btnColors).then(showTheme); }, 'wide tall');
    var themeButton = UI.button('', Pal.btn(), function () {
      D.pickTheme(Theme.ColorTheme.find(st.dark, st.bg, btnColors)).then(function (picked) {
        if (!picked) return;
        st.dark = picked.dark; st.bg = picked.background;
        for (var i = 0; i < 5; i++) btnColors[i] = picked.buttons[i];
        showMode(); showTheme();
      });
    }, 'wide tall');
    themeButton.title = t('Choose a ready-made color palette');
    d.add(bgButton); d.add(colorsButton); d.add(themeButton);
    d.add(UI.label('"Default" in the color window brings back the normal dark / light colors.', 'dim small'));
    function showMode() {
      UI.setText(mode, st.dark ? '☾  Dark mode' : '☀  Light mode');
      UI.colors(mode, st.dark ? C(28, 28, 34) : C(250, 236, 180), st.dark ? C(255, 255, 255) : C(60, 45, 0));
    }
    function showTheme() {
      var cur = Theme.ColorTheme.find(st.dark, st.bg, btnColors);
      themeButton.textContent = t('Color theme:') + '  ' + t(cur ? cur.name : 'Custom');
      sw.style.background = css(st.bg || (st.dark ? C(8, 8, 8) : C(250, 250, 248)));
    }
    showMode(); showTheme();
    d.button('Save', Pal.green(), true, true);
    d.button('Cancel', Pal.btn(), false);
    return d.show().then(function (ok) {
      if (!ok) return false;
      Theme.soundCheck = check.checked; Theme.soundCapture = capture.checked; Theme.highlightLastMove = last.checked;
      Pal.dark = st.dark; Pal.customBackground = st.bg;
      Pal.setButtonColors(btnColors);
      Theme.save();
      return true;
    });
  };

  // ---------------------------------------------------------------- info, stats, Elo
  D.showBrilliantInfo = function () {
    var d = new UI.Dialog('Brilliant moves', 520);
    var badge = UI.badge('brilliant', '', null, 44);
    badge.disabled = true;
    d.add(el('div', { class: 'row-left' }, [badge, UI.label('Brilliant moves', 'h2', Theme.BRILLIANT)]));
    d.add(UI.label('When you play a move that Stockfish rates as brilliant, it gets this badge on the board and "Brilliant move!!" appears at the top.\n\n' +
      'A move is brilliant when:\n' +
      '•  you sacrifice material (at least about a knight or bishop),\n' +
      '•  Stockfish confirms it is the best move and you are not worse afterwards,\n' +
      "•  and you weren't already winning easily anyway – unless the sacrifice forces mate faster than any other move.\n\n" +
      'It works in every mode: Play a Friend, Play the Computer and Personal Trainer. Only moves played by people are rated, and the badge stays in saved games.', 'pre soft'));
    if (!Analysis.available()) d.add(UI.label("Stockfish was not found, so moves can't be rated right now.", 'italic small', Pal.accentOrange()));
    d.button('Got it', Theme.BRILLIANT, null, true);
    return d.show();
  };
  /* Your statistics. Games against a friend are not counted. */
  D.showStats = function (s, rating) {
    var d = new UI.Dialog('Stats', 460);
    d.add(UI.label('Your stats', 'h2'));
    var names = ['Your rating', 'Brilliant', 'Wins vs Computer', 'Losses vs Computer', 'Wins vs Personal Trainer',
      'Losses vs Personal Trainer', 'Middlegame finished as win', 'Endgame finished as win', 'Favorite color'];
    var values = [rating + ' Elo', s.brilliant, s.totalCpuWins(), s.totalCpuLosses(), s.trainerWins, s.trainerLosses, s.middleWins, s.endWins, t(s.favoriteColor())];
    var colors = [Pal.accentYellow(), Theme.BRILLIANT, Pal.accentGreen(), Pal.accentRed(), Pal.accentGreen(), Pal.accentRed(), Pal.text(), Pal.text(), Pal.accentBlue()];
    names.forEach(function (n, i) {
      var v = UI.label(String(values[i]), 'stat-value', colors[i], true);
      d.add(el('div', { class: 'stat-row' }, [UI.label(t(n) + ':', 'soft', null, true), v]));
    });
    d.add(UI.label(t(s.whiteGames + ' games as White  ·  ' + s.blackGames + ' games as Black'), 'faint small right', null, true));
    d.add(UI.label('Your rating is the Elo of your Personal Trainer – it adapts to how you play. Games against a friend are not counted.', 'faint small italic'));
    d.button('Close', Pal.btn(), null, true);
    return d.show();
  };
  /* Pop-up after a game that changed your rating: "Elo increase +40" in big yellow letters. */
  D.showEloChange = function (before, after, reason) {
    var dl = after - before, d = new UI.Dialog('Your Elo', 420);
    d.add(UI.label(dl > 0 ? 'Elo increase' : dl < 0 ? 'Elo decrease' : 'Elo unchanged', 'h2 center'));
    d.add(UI.label(dl > 0 ? '+' + dl : dl < 0 ? '−' + (-dl) : '±0', 'huge center', dl > 0 ? Pal.accentYellow() : dl < 0 ? Pal.accentRed() : Pal.textSoft(), true));
    d.add(UI.label(before + ' → ' + after + ' Elo', 'bold big center', null, true));
    d.add(UI.label(reason, 'soft center', null, true));
    d.button('OK', dl >= 0 ? Pal.green() : Pal.btn(), null, true);
    return d.show();
  };
  /* Small gear in the game screen: settings that apply only to the current mode. */
  D.showModeSettings = function (modeKey, modeTitle) {
    var d = new UI.Dialog(t(modeTitle) + ' – ' + t('settings'), 460, { cancelValue: false, rawTitle: true });
    d.add(UI.label(modeTitle, 'h2'));
    var bar = UI.check('Show the evaluation bar', Theme.evalBar(modeKey), 'strong');
    d.add(bar.el);
    d.add(UI.label('A bar next to the board shows who is better according to Stockfish, e.g. +1.5 (White is better) or M3 (mate in 3). Only for this mode.', 'dim small indent'));
    if (!Analysis.available()) d.add(UI.label('Stockfish was not found – the built-in engine estimates instead.', 'italic small', Pal.accentOrange()));
    d.button('OK', Pal.green(), true, true);
    d.button('Cancel', Pal.btn(), false);
    return d.show().then(function (ok) {
      if (!ok) return false;
      Theme.setEvalBar(modeKey, bar.input.checked);
      Theme.save();
      return true;
    });
  };

  // ---------------------------------------------------------------- openings and computer setup
  D.askOpening = function (last) {
    var d = new UI.Dialog('Openings', 760, { cancelValue: null, cls: 'openings' });
    d.add(UI.label('Which opening should the computer play?', 'h2'));
    d.add(UI.label(t('The computer always plays the standard lines of the opening and sticks to its ideas for the first 12 moves. ' +
      'After that it plays like your Personal Trainer (' + Trainer.TrainerProfile.load().elo + ' Elo).'), 'soft small', null, true));
    var groups = [Openings.BLACK, Openings.WHITE], heads = ['Computer plays Black – you play White', 'Computer plays White – you play Black'];
    var chosen = null, items = [], info = UI.label('', 'soft small pre', null, true), ok;
    var cols = el('div', { class: 'opening-cols' });
    groups.forEach(function (grp, gi) {
      var list = el('div', { class: 'list' });
      grp.forEach(function (o) {
        var it = el('button', { class: 'list-item', type: 'button', text: o.name });
        it.addEventListener('click', function () { select(o, it); });
        it.addEventListener('dblclick', function () { select(o, it); d.close(o); });
        items.push(it);
        list.appendChild(it);
        if (o === last) setTimeout(function () { select(o, it); it.scrollIntoView({ block: 'nearest' }); }, 0);
      });
      cols.appendChild(el('div', { class: 'opening-col' }, [UI.label(heads[gi], 'bold small'), list]));
    });
    d.add(cols);
    d.add(info);
    function select(o, it) {
      chosen = o;
      items.forEach(function (x) { x.classList.toggle('sel', x === it); });
      var side = o.computerWhite ? t('you play Black') : f('you play White, start with {0}', o.yourFirstMove());
      info.textContent = o.name + ' – ' + side + '\n' + t('Lines:') + ' ' + o.lines.map(Openings.variationName).join(', ');
      ok.disabled = false;
      UI.colors(ok, Pal.menuTeal());
    }
    ok = d.button('Start game', Pal.menuTeal(), function () { return chosen; }, true);
    ok.disabled = true;
    d.button('Cancel', Pal.btn(), null);
    return d.show();
  };
  D.eloDescription = function (elo) {
    if (elo >= 3200) return 'Stockfish – maximum strength';
    if (elo >= 2800) return 'World class';
    if (elo >= 2400) return 'International Master / Grandmaster';
    if (elo >= 2000) return 'Expert / master level';
    if (elo >= 1600) return 'Strong club player';
    if (elo >= 1200) return 'Intermediate';
    if (elo >= 800) return 'Casual player';
    return 'Beginner';
  };
  /* color: 0 White, 1 Black, 2 random. Resolves [elo, color] or null. */
  D.askComputerSetup = function (elo, color) {
    var d = new UI.Dialog('Play the computer', 480, { cancelValue: null });
    d.add(UI.label('Your color', 'bold big'));
    var tg = UI.toggles(['White', 'Black', 'Random'], color, 'three');
    d.add(tg.el);
    d.add(UI.label('Computer strength', 'bold big'));
    var slider = el('input', { type: 'range', min: '0', max: '14', step: '1', class: 'slider' });
    slider.value = String(Math.max(0, Math.min(14, Math.floor((elo - 400) / 200))));
    d.add(slider);
    d.add(el('div', { class: 'row-between faint small' }, [el('span', { text: '400' }), el('span', { text: '3200' })]));
    var eloL = UI.label('', 'elo-big center', Pal.accentYellow(), true), descL = UI.label('', 'soft center pre small', null, true),
      recL = UI.label('', 'bold center', null, true);
    d.add(eloL); d.add(descL); d.add(recL);
    var st = Games.PlayerStats.current(), rating = Trainer.TrainerProfile.load().elo;
    function update() {
      var e = 400 + (+slider.value) * 200, eng;
      eloL.textContent = e + ' Elo';
      if (e <= 1200) eng = 'built-in engine';
      else if (Analysis.available()) eng = e >= 3200 ? 'Stockfish at full strength' : 'Stockfish limited to ' + e + ' Elo';
      else eng = 'Stockfish not found – built-in engine (full strength)';
      var text = t(D.eloDescription(e)) + '\n' + t(eng);
      var w = st.winsAt(e), l = st.lossesAt(e);
      recL.textContent = f('Your record at {0} Elo:', e) + '  ' + t(w + ' ' + (w === 1 ? 'win' : 'wins')) + '  ·  ' + t(l + ' ' + (l === 1 ? 'loss' : 'losses'));
      recL.style.color = css(w > l ? Pal.accentGreen() : l > w ? Pal.accentOrange() : Pal.textSoft());
      var bonus = Trainer.computerWinBonus(e, rating);
      if (bonus > 0) text += '  ·  ' + f('Win: +{0} Elo for you', bonus);
      descL.textContent = text;
    }
    slider.addEventListener('input', update);
    update();
    d.button('Start game', Pal.green(), function () { return [400 + (+slider.value) * 200, tg.value()]; }, true);
    d.button('Cancel', Pal.btn(), null);
    return d.show();
  };

  // ---------------------------------------------------------------- language
  /* List of all languages with flag + name in its own language. The app switches language right away
     as a preview. Resolves true if the language was changed. */
  D.chooseLanguage = function (firstStart, onPreview) {
    var before = Lang.code, picked = Lang.code;
    var d = new UI.Dialog('Language', 440, { cancelValue: false, noClose: firstStart, cls: 'lang-dlg' });
    var title = UI.label('Language', 'h2'), sub = UI.label('Choose the language of the game.', 'dim');
    d.add(title); d.add(sub);
    var list = el('div', { class: 'lang-list' }), rows = [];
    Lang.CODES.forEach(function (c, i) {
      var flag = UI.paintBox(33, 22, function (g, w, h) { Gfx.drawFlag(g, c, 0, 0, w, h); g.strokeStyle = 'rgba(128,128,128,0.35)'; g.strokeRect(0.5, 0.5, w - 1, h - 1); });
      var row = el('button', { class: 'lang-row', type: 'button' }, [flag, el('span', { text: Lang.NAMES[i] })]);
      row.addEventListener('click', function () {
        picked = c;
        rows.forEach(function (r) { r.classList.toggle('sel', r === row); });
        Lang.use(c);
        retranslate();
        if (onPreview) onPreview();
      });
      row.classList.toggle('sel', c === Lang.code);
      rows.push(row);
      list.appendChild(row);
    });
    d.add(list);
    var okB = d.button('OK', Pal.green(), true, true), cancelB = firstStart ? null : d.button('Cancel', Pal.btn(), false);
    function retranslate() {
      title.textContent = t('Language'); sub.textContent = t('Choose the language of the game.');
      d.head.firstChild.textContent = t('Language'); okB.textContent = t('OK');
      if (cancelB) cancelB.textContent = t('Cancel');
    }
    return d.show().then(function (ok) {
      if (ok || firstStart) { Lang.setLanguage(picked); return picked !== before; }
      Lang.use(before);
      if (onPreview) onPreview();
      return false;
    });
  };

  root.Dialogs = D;
})(typeof self !== 'undefined' ? self : this);
