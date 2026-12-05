/* Window colors (Pal), color themes, board themes and piece sets, saved settings and your own uploaded
   designs. Port of src/Theme.cs, the Pal / ColorTheme classes of src/Program.cs and src/CustomArt.cs.
   Uploaded pictures are kept only in this browser (IndexedDB) – never on a server, never in the repo. */
(function (root) {
  'use strict';
  function C(r, g, b, a) { return [r, g, b, a === undefined ? 255 : a]; }
  function css(c) { return c[3] === 255 || c[3] === undefined ? 'rgb(' + c[0] + ',' + c[1] + ',' + c[2] + ')' : 'rgba(' + c[0] + ',' + c[1] + ',' + c[2] + ',' + (c[3] / 255).toFixed(3) + ')'; }
  function withAlpha(c, a) { return [c[0], c[1], c[2], a]; }
  function luminance(c) { return (0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]) / 255; }
  function blend(a, b, t) { return C(Math.trunc(a[0] + (b[0] - a[0]) * t), Math.trunc(a[1] + (b[1] - a[1]) * t), Math.trunc(a[2] + (b[2] - a[2]) * t)); }
  function shift(c, amount) { function f(v) { return Math.max(0, Math.min(255, v + amount)); } return C(f(c[0]), f(c[1]), f(c[2])); }
  function toText(c) { return c ? '#' + c.slice(0, 3).map(function (v) { return (v < 16 ? '0' : '') + v.toString(16).toUpperCase(); }).join('') : 'default'; }
  function fromText(s) {
    s = (s || '').trim();
    if (!/^#[0-9a-fA-F]{6}$/.test(s)) return null;
    return C(parseInt(s.substr(1, 2), 16), parseInt(s.substr(3, 2), 16), parseInt(s.substr(5, 2), 16));
  }
  function same(a, b) { if (!a !== !b) return false; return !a || (a[0] === b[0] && a[1] === b[1] && a[2] === b[2]); }

  // ---------------------------------------------------------------- palette
  var Pal = { dark: true, customBackground: null, customGreen: null, customBlue: null, customPurple: null, customBrown: null, customGray: null };
  function M(r, g, b, lr, lg, lb) { return Pal.dark ? C(r, g, b) : C(lr, lg, lb); }
  function T(r, g, b, lr, lg, lb) { return Pal.darkBackground() ? C(r, g, b) : C(lr, lg, lb); }
  Pal.luminance = luminance; Pal.blend = blend;
  Pal.textOn = function (c) { return luminance(c) > 0.58 ? C(25, 25, 25) : C(255, 255, 255); };
  Pal.background = function () { return Pal.customBackground ? Pal.customBackground.slice() : M(8, 8, 8, 250, 250, 248); };
  Pal.darkBackground = function () { return luminance(Pal.background()) < 0.5; };
  Pal.panel = function () { return Pal.customBackground ? shift(Pal.background(), Pal.darkBackground() ? 24 : -16) : M(30, 30, 30, 236, 236, 233); };
  Pal.frame = function () { return Pal.customBackground ? shift(Pal.background(), Pal.darkBackground() ? 40 : -90) : M(45, 45, 45, 140, 140, 136); };
  Pal.text = function () { return T(255, 255, 255, 25, 25, 25); };
  Pal.textSoft = function () { return T(225, 220, 212, 50, 50, 48); };
  Pal.textDim = function () { return T(175, 170, 162, 95, 95, 92); };
  Pal.textFaint = function () { return T(120, 116, 110, 145, 145, 140); };
  Pal.btn = function () { return Pal.customGray ? Pal.customGray.slice() : M(58, 58, 60, 212, 212, 208); };
  Pal.btnOff = function () { return Pal.customGray ? blend(Pal.btn(), Pal.background(), 0.55) : M(30, 30, 32, 234, 234, 232); };
  Pal.green = function () { return Pal.customGreen ? Pal.customGreen.slice() : M(22, 76, 40, 160, 216, 160); };
  Pal.greenOff = function () { return Pal.customGreen ? blend(Pal.green(), Pal.background(), 0.6) : M(16, 32, 22, 218, 236, 218); };
  Pal.view = function () { return Pal.customBlue ? Pal.customBlue.slice() : M(22, 52, 92, 165, 200, 240); };
  Pal.viewOff = function () { return Pal.customBlue ? blend(Pal.view(), Pal.background(), 0.6) : M(16, 22, 34, 222, 232, 244); };
  Pal.danger = function () { return M(140, 50, 44, 242, 172, 162); };
  Pal.menuBlue = function () { return Pal.customBlue ? Pal.customBlue.slice() : M(22, 56, 106, 162, 202, 246); };
  Pal.menuPurple = function () { return Pal.customPurple ? Pal.customPurple.slice() : M(110, 64, 140, 206, 176, 232); };
  Pal.menuPurpleDim = function () { return Pal.customPurple ? blend(Pal.menuPurple(), Pal.background(), 0.22) : M(84, 52, 110, 222, 202, 240); };
  Pal.menuTeal = function () { return M(20, 98, 94, 150, 220, 210); };
  Pal.menuBrown = function () { return Pal.customBrown ? Pal.customBrown.slice() : M(104, 76, 36, 234, 208, 158); };
  Pal.locked = function () { return Pal.customBackground ? shift(Pal.background(), Pal.darkBackground() ? 28 : -18) : M(36, 32, 42, 230, 226, 234); };
  Pal.lockedText = function () { return T(150, 140, 162, 150, 145, 160); };
  Pal.accentYellow = function () { return T(255, 210, 90, 176, 120, 0); };
  Pal.accentRed = function () { return T(255, 120, 110, 200, 50, 40); };
  Pal.accentBlue = function () { return T(150, 200, 255, 30, 100, 200); };
  Pal.accentGreen = function () { return T(140, 220, 120, 40, 140, 50); };
  Pal.accentPurple = function () { return T(220, 180, 255, 130, 60, 170); };
  Pal.accentOrange = function () { return T(255, 170, 110, 210, 110, 30); };
  Pal.buttonColors = function () { return [Pal.customGreen, Pal.customBlue, Pal.customPurple, Pal.customBrown, Pal.customGray]; };
  Pal.setButtonColors = function (cs) { Pal.customGreen = cs[0]; Pal.customBlue = cs[1]; Pal.customPurple = cs[2]; Pal.customBrown = cs[3]; Pal.customGray = cs[4]; };
  var BRILLIANT = C(27, 173, 166);

  /* Ready-made color palettes (Settings -> Theme). Buttons: green, blue, purple, brown, gray. */
  function ColorTheme(name, dark, bg, buttons) {
    this.name = name; this.dark = dark; this.background = bg ? fromText(bg) : null;
    this.buttons = buttons ? buttons.map(fromText) : [null, null, null, null, null];
  }
  ColorTheme.prototype.backgroundOrDefault = function () { return this.background || (this.dark ? C(8, 8, 8) : C(250, 250, 248)); };
  ColorTheme.prototype.buttonsOrDefault = function () {
    var d = this.dark ? [C(22, 76, 40), C(22, 56, 106), C(110, 64, 140), C(104, 76, 36), C(58, 58, 60)]
      : [C(160, 216, 160), C(162, 202, 246), C(206, 176, 232), C(234, 208, 158), C(212, 212, 208)];
    var self = this;
    return d.map(function (x, i) { return self.buttons[i] || x; });
  };
  var COLOR_THEMES = [
    new ColorTheme('Classic Dark', true, null), new ColorTheme('Classic Light', false, null),
    new ColorTheme('Blue', true, '#0F0F56', ['#CFCFF1', '#FFFFFF', '#F1F1CF', '#878787', '#96B3EC']),
    new ColorTheme('Forest', true, '#0E1F14', ['#2E8B57', '#3A7D6E', '#6B8E23', '#8B6B3D', '#2F4A38']),
    new ColorTheme('Graphite', true, '#1C1C1E', ['#5A5A60', '#6E6E76', '#86868E', '#46464C', '#323236']),
    new ColorTheme('Sunshine', false, '#FFF8DC', ['#F4C430', '#FFD966', '#F0A500', '#E6B85C', '#EDE3C0']),
    new ColorTheme('Ocean', true, '#06263A', ['#1FA39A', '#2E86C1', '#5DADE2', '#148F77', '#1B4F72']),
    new ColorTheme('Rose', false, '#FFF0F3', ['#F4A6B8', '#F7C5D0', '#E58AA8', '#D9A5B3', '#EED9DE']),
    new ColorTheme('Sunset', true, '#2B1331', ['#F28C38', '#E4572E', '#A23B72', '#F2C14E', '#4A2545']),
    new ColorTheme('Mint', false, '#EFFAF4', ['#8FD9B6', '#A8DADC', '#B5C7F0', '#DCC9A3', '#D6E7DE'])
  ];
  ColorTheme.find = function (dark, bg, buttons) {
    for (var i = 0; i < COLOR_THEMES.length; i++) {
      var t = COLOR_THEMES[i];
      if (t.dark !== dark || !same(t.background, bg)) continue;
      var all = true;
      for (var k = 0; k < 5; k++) if (!same(t.buttons[k], buttons[k])) all = false;
      if (all) return t;
    }
    return null;
  };

  // ---------------------------------------------------------------- boards and piece sets
  var NONE = 'none', WOOD = 'wood', MARBLE = 'marble', IMAGE = 'image';
  function BoardTheme(name, light, dark, texture) { this.name = name; this.light = light; this.dark = dark; this.texture = texture || NONE; this.image = null; }
  var CLASSIC = 'classic', FLAT = 'flat', SHADED3D = 'shaded3d', METAL = 'metal', GLASS = 'glass', NEON = 'neon', BOLD = 'bold',
    GLOSSY = 'glossy', REAL3D = 'real3d', INVISIBLE = 'invisible', CUSTOM = 'custom';
  function PieceSet(name, look, w1, w2, wl, b1, b2, bl) {
    this.name = name; this.look = look; this.white1 = w1; this.white2 = w2; this.whiteLine = wl;
    this.black1 = b1; this.black2 = b2; this.blackLine = bl; this.images = null;
  }
  var WHITE = C(255, 255, 255), BLACK = C(0, 0, 0);
  var BASE_BOARDS = [
    new BoardTheme('Brown', C(240, 217, 181), C(181, 136, 99)), new BoardTheme('Green', C(238, 238, 210), C(118, 150, 86)),
    new BoardTheme('Blue', C(222, 227, 230), C(140, 162, 173)), new BoardTheme('Ice', C(236, 244, 250), C(122, 166, 200)),
    new BoardTheme('Gray', C(222, 222, 222), C(140, 140, 140)), new BoardTheme('Purple', C(239, 234, 248), C(137, 118, 184)),
    new BoardTheme('Pink', C(252, 232, 236), C(226, 140, 160)), new BoardTheme('Coral', C(246, 230, 214), C(201, 106, 82)),
    new BoardTheme('Wood', C(226, 190, 140), C(150, 98, 56), WOOD), new BoardTheme('Marble', C(232, 232, 228), C(112, 118, 124), MARBLE),
    new BoardTheme('Night', C(108, 114, 126), C(58, 62, 72)), new BoardTheme('Sand', C(250, 240, 210), C(214, 178, 110))
  ];
  var BASE_PIECES = [
    new PieceSet('Classic', CLASSIC, WHITE, WHITE, C(25, 25, 25), C(25, 25, 25), C(25, 25, 25), C(200, 200, 200)),
    new PieceSet('3D', SHADED3D, C(255, 250, 238), C(196, 182, 156), C(70, 58, 44), C(92, 88, 86), C(18, 16, 16), C(170, 165, 160)),
    new PieceSet('3D Gold & Silver', METAL, C(255, 226, 120), C(168, 116, 24), C(96, 62, 10), C(226, 230, 236), C(92, 98, 110), C(40, 44, 52)),
    new PieceSet('Blue & Red', SHADED3D, C(120, 180, 255), C(30, 90, 200), C(10, 30, 80), C(255, 120, 110), C(176, 28, 28), C(70, 8, 8)),
    new PieceSet('Wood', SHADED3D, C(246, 216, 166), C(196, 148, 92), C(92, 58, 24), C(150, 96, 54), C(74, 42, 18), C(232, 196, 150)),
    new PieceSet('Glass', GLASS, C(220, 240, 255), C(150, 200, 240), C(40, 80, 120), C(80, 90, 110), C(20, 26, 40), C(170, 200, 230)),
    new PieceSet('Neon', NEON, C(60, 240, 255), C(0, 160, 200), C(200, 255, 255), C(255, 70, 220), C(170, 0, 140), C(255, 200, 250)),
    new PieceSet('Stone', SHADED3D, C(236, 236, 230), C(160, 160, 152), C(60, 60, 58), C(120, 124, 128), C(48, 50, 54), C(200, 204, 208)),
    new PieceSet('Green & Cream', FLAT, C(250, 246, 226), C(250, 246, 226), C(40, 60, 30), C(52, 110, 64), C(52, 110, 64), C(220, 240, 200)),
    new PieceSet('Bold', BOLD, WHITE, WHITE, C(0, 0, 0), C(0, 0, 0), C(0, 0, 0), C(255, 255, 255)),
    new PieceSet('3D Glossy', GLOSSY, C(255, 222, 130), C(190, 122, 34), C(110, 66, 10), C(212, 124, 66), C(86, 36, 12), C(50, 20, 6)),
    new PieceSet('3D Real', REAL3D, C(236, 178, 66), C(236, 178, 66), C(0, 0, 0), C(140, 78, 34), C(140, 78, 34), C(0, 0, 0)),
    new PieceSet('Invisible', INVISIBLE, WHITE, WHITE, WHITE, BLACK, BLACK, BLACK)
  ];

  var Theme = {
    C: C, css: css, withAlpha: withAlpha, Pal: Pal, BRILLIANT: BRILLIANT, ColorTheme: ColorTheme, COLOR_THEMES: COLOR_THEMES,
    BoardTheme: BoardTheme, PieceSet: PieceSet, BASE_BOARDS: BASE_BOARDS, BASE_PIECES: BASE_PIECES,
    NONE: NONE, WOOD: WOOD, MARBLE: MARBLE, IMAGE: IMAGE, CLASSIC: CLASSIC, FLAT: FLAT, SHADED3D: SHADED3D, METAL: METAL,
    GLASS: GLASS, NEON: NEON, BOLD: BOLD, GLOSSY: GLOSSY, REAL3D: REAL3D, INVISIBLE: INVISIBLE, CUSTOM: CUSTOM,
    toText: toText, fromText: fromText,
    boards: BASE_BOARDS.slice(), pieces: BASE_PIECES.slice(), boardIndex: 0, pieceIndex: 0,
    soundCheck: true, soundCapture: true, highlightLastMove: true, showInvisibleInfo: true,
    EVAL_MODES: ['Friend', 'Computer', 'Openings', 'Trainer', 'Middlegame', 'Endgame'], evalBarOn: {}
  };
  Theme.evalBar = function (mode) { return !!mode && !!Theme.evalBarOn[mode]; };
  Theme.setEvalBar = function (mode, on) { if (on) Theme.evalBarOn[mode] = true; else delete Theme.evalBarOn[mode]; };
  Theme.board = function () {
    var b = Theme.boards[Theme.boardIndex] || Theme.boards[0];
    return b.texture === IMAGE && !b.image ? Theme.boards[0] : b;
  };
  Theme.pieceSet = function () {
    var s = Theme.pieces[Theme.pieceIndex] || Theme.pieces[0];
    return s.look === CUSTOM && !s.images ? Theme.pieces[0] : s;
  };
  function findIndex(items, name, dflt) {
    if (name === 'Custom') name = 'Custom 1';
    for (var i = 0; i < items.length; i++) if (items[i].name === name) return i;
    return dflt;
  }
  /* Reads settings.txt (same format as the Windows version). */
  Theme.load = function () {
    var s = Store.readSettings('settings.txt');
    Object.keys(s).forEach(function (k) {
      var v = s[k];
      if (k === 'Board') Theme.boardIndex = findIndex(Theme.boards, v, Theme.boardIndex);
      else if (k === 'Pieces') Theme.pieceIndex = findIndex(Theme.pieces, v, Theme.pieceIndex);
      else if (k === 'SoundCheck') Theme.soundCheck = v !== 'off';
      else if (k === 'SoundCapture') Theme.soundCapture = v !== 'off';
      else if (k === 'HighlightLastMove') Theme.highlightLastMove = v !== 'off';
      else if (k === 'Mode') Pal.dark = v !== 'light';
      else if (k === 'InvisibleInfo') Theme.showInvisibleInfo = v !== 'off';
      else if (k.indexOf('EvalBar ') === 0) Theme.setEvalBar(k.substring(8), v === 'on');
      else if (k === 'BackgroundColor') Pal.customBackground = fromText(v);
      else if (k === 'ColorGreen') Pal.customGreen = fromText(v);
      else if (k === 'ColorBlue') Pal.customBlue = fromText(v);
      else if (k === 'ColorPurple') Pal.customPurple = fromText(v);
      else if (k === 'ColorBrown') Pal.customBrown = fromText(v);
      else if (k === 'ColorGray') Pal.customGray = fromText(v);
    });
  };
  Theme.save = function () {
    function onoff(b) { return b ? 'on' : 'off'; }
    var lines = Theme.EVAL_MODES.map(function (m) { return 'EvalBar ' + m + ': ' + onoff(Theme.evalBar(m)); });
    lines.push('Board: ' + Theme.board().name, 'Pieces: ' + Theme.pieceSet().name,
      'SoundCheck: ' + onoff(Theme.soundCheck), 'SoundCapture: ' + onoff(Theme.soundCapture),
      'HighlightLastMove: ' + onoff(Theme.highlightLastMove), 'Mode: ' + (Pal.dark ? 'dark' : 'light'),
      'InvisibleInfo: ' + onoff(Theme.showInvisibleInfo), 'BackgroundColor: ' + toText(Pal.customBackground),
      'ColorGreen: ' + toText(Pal.customGreen), 'ColorBlue: ' + toText(Pal.customBlue), 'ColorPurple: ' + toText(Pal.customPurple),
      'ColorBrown: ' + toText(Pal.customBrown), 'ColorGray: ' + toText(Pal.customGray));
    Store.writeText('settings.txt', lines.map(function (l) { return l + '\r\n'; }).join(''));
  };

  // ---------------------------------------------------------------- your own designs (IndexedDB)
  var PREFIX = 'Custom ', CODES = ['', 'P', 'N', 'B', 'R', 'Q', 'K'], NAMES = ['', 'pawn', 'knight', 'bishop', 'rook', 'queen', 'king'];
  var customBoards = [], customSets = [];
  function db() {
    return new Promise(function (resolve, reject) {
      if (typeof indexedDB === 'undefined') { reject(new Error('no IndexedDB')); return; }
      var rq = indexedDB.open('chess-offline', 1);
      rq.onupgradeneeded = function () { rq.result.createObjectStore('custom', { keyPath: 'key' }); };
      rq.onsuccess = function () { resolve(rq.result); };
      rq.onerror = function () { reject(rq.error); };
    });
  }
  function tx(mode, fn) {
    return db().then(function (d) {
      return new Promise(function (resolve, reject) {
        var t = d.transaction('custom', mode), st = t.objectStore('custom'), out = fn(st);
        t.oncomplete = function () { resolve(out && out.result !== undefined ? out.result : out); };
        t.onerror = function () { reject(t.error); };
      });
    });
  }
  function blobToImage(blob) {
    return new Promise(function (resolve, reject) {
      var url = URL.createObjectURL(blob), img = new Image();
      img.onload = function () { resolve(img); };
      img.onerror = function () { URL.revokeObjectURL(url); reject(new Error('bad image')); };
      img.src = url;
    });
  }
  function number(name) { var r = name.indexOf(PREFIX) === 0 ? name.substring(PREFIX.length) : ''; return /^\d+$/.test(r) ? +r : 0; }
  function averageColor(img, x0, y0, w, h) {
    var c = document.createElement('canvas'); c.width = 12; c.height = 12;
    var g = c.getContext('2d'); g.drawImage(img, x0, y0, w, h, 0, 0, 12, 12);
    var d = g.getImageData(0, 0, 12, 12).data, r = 0, gg = 0, b = 0;
    for (var i = 0; i < d.length; i += 4) { r += d[i]; gg += d[i + 1]; b += d[i + 2]; }
    return C(Math.round(r / 144), Math.round(gg / 144), Math.round(b / 144));
  }
  function makeBoard(n, img) {
    var cw = img.width / 8, ch = img.height / 8;
    var b = new BoardTheme(PREFIX + n, averageColor(img, 0, 0, cw, ch), averageColor(img, cw, 0, cw, ch), IMAGE);
    b.image = img;
    return b;
  }
  function makePieces(n, imgs) {
    var s = new PieceSet(PREFIX + n, CUSTOM, WHITE, WHITE, BLACK, BLACK, BLACK, WHITE);
    s.images = imgs;
    return s;
  }
  function publish() {
    Theme.boards = BASE_BOARDS.concat(customBoards);
    Theme.pieces = BASE_PIECES.concat(customSets);
  }
  /* Loads your uploaded designs (before the settings, so "Custom 2" can be found by name). */
  Theme.loadCustom = function () {
    return tx('readonly', function (st) { return st.getAll(); }).then(function (recs) {
      recs = (recs || []).slice().sort(function (a, b) { return a.n - b.n; });
      var jobs = recs.map(function (r) {
        if (r.kind === 'board') return blobToImage(r.blob).then(function (img) { customBoards.push(makeBoard(r.n, img)); }).catch(function () {});
        var keys = Object.keys(r.blobs || {});
        return Promise.all(keys.map(function (k) { return blobToImage(r.blobs[k]).then(function (img) { return [+k, img]; }); }))
          .then(function (list) {
            var imgs = {};
            list.forEach(function (e) { imgs[e[0]] = e[1]; });
            if (Object.keys(imgs).length === 12) customSets.push(makePieces(r.n, imgs));
          }).catch(function () {});
      });
      return Promise.all(jobs);
    }).catch(function () { /* no IndexedDB: only the built-in designs */ }).then(function () {
      customBoards.sort(function (a, b) { return number(a.name) - number(b.name); });
      customSets.sort(function (a, b) { return number(a.name) - number(b.name); });
      publish();
    });
  };
  Theme.isCustomBoard = function (b) { return b.texture === IMAGE; };
  Theme.isCustomSet = function (s) { return s.look === CUSTOM; };
  function next(items) { return items.reduce(function (m, i) { return Math.max(m, number(i.name)); }, 0) + 1; }
  function fileToImage(file) { return blobToImage(file); }
  function canvasBlob(c) { return new Promise(function (resolve) { c.toBlob(function (b) { resolve(b); }, 'image/png'); }); }

  /* Adds a board from one picture. Resolves [error text or null, the new design]. Not square: the
     square in the middle of the picture is used. */
  Theme.importBoard = function (file) {
    return fileToImage(file).then(function (img) {
      if (img.width < 64 || img.height < 64) {
        return ['The picture is too small (' + img.width + ' × ' + img.height + '). It should be at least 64 × 64 pixels, better 512 × 512 or more.', null];
      }
      var ratio = img.width / img.height, s = Math.min(img.width, img.height), sx = 0, sy = 0, sw = img.width, sh = img.height;
      if (ratio < 0.9 || ratio > 1.1) { sx = (img.width - s) / 2; sy = (img.height - s) / 2; sw = sh = s; }
      var out = Math.min(1024, Math.max(sw, sh)), c = document.createElement('canvas');
      c.width = out; c.height = Math.round(out * sh / sw);
      c.getContext('2d').drawImage(img, sx, sy, sw, sh, 0, 0, c.width, c.height);
      var n = next(customBoards);
      return canvasBlob(c).then(function (blob) {
        return tx('readwrite', function (st) { st.put({ key: 'board/' + n, kind: 'board', n: n, blob: blob }); })
          .then(function () { return blobToImage(blob); })
          .then(function (im) { var b = makeBoard(n, im); customBoards.push(b); publish(); return [null, b]; });
      });
    }, function () { return ['This file could not be read as an image.\nPlease use a PNG, JPG or BMP file.', null]; })
      .catch(function (e) { return ['Could not save the board: ' + (e && e.message || 'write error'), null]; });
  };

  /* Which piece a file name stands for (0 = none): "wK", "bp", "white_king", "Black-Pawn" … */
  Theme.pieceFromName = function (fileName) {
    var n = fileName.replace(/\.[^.]*$/, '').toLowerCase().trim();
    if (n.length === 2 && 'wb'.indexOf(n[0]) >= 0) {
      var t = '?pnbrqk'.indexOf(n[1]);
      if (t > 0) return n[0] === 'w' ? t : -t;
    }
    var white = n.indexOf('white') >= 0, black = n.indexOf('black') >= 0;
    if (white === black) return 0;
    for (var k = 1; k <= 6; k++) if (n.indexOf(NAMES[k]) >= 0) return white ? k : -k;
    return 0;
  };
  Theme.importPieces = function (files) {
    var picked = {};
    Array.prototype.forEach.call(files, function (f) { var v = Theme.pieceFromName(f.name); if (v) picked[v] = f; });
    var missing = [];
    for (var t = 6; t >= 1; t--) [true, false].forEach(function (w) { if (!picked[w ? t : -t]) missing.push((w ? 'w' : 'b') + CODES[t] + '.png'); });
    if (missing.length) {
      return Promise.resolve(['Please select all 12 piece pictures at once (hold Ctrl).\n\nMissing: ' + missing.join(', ') +
        '\n\nThe files must be named wK, wQ, wR, wB, wN, wP, bK, bQ, bR, bB, bN, bP (.png) – or like white_king.png, black_pawn.png.', null]);
    }
    var keys = Object.keys(picked), imgs = {}, blobs = {};
    return Promise.all(keys.map(function (k) {
      return fileToImage(picked[k]).then(function (img) { imgs[k] = img; blobs[k] = picked[k]; },
        function () { throw new Error('"' + picked[k].name + '" could not be read as a PNG image.'); });
    })).then(function () {
      var n = next(customSets);
      return tx('readwrite', function (st) { st.put({ key: 'pieces/' + n, kind: 'pieces', n: n, blobs: blobs }); }).then(function () {
        var s = makePieces(n, imgs); customSets.push(s); publish(); return [null, s];
      });
    }).catch(function (e) { return [e && e.message || 'Could not save the pieces: write error', null]; });
  };
  Theme.deleteBoard = function (b) {
    var current = Theme.board().name;
    return tx('readwrite', function (st) { st.delete('board/' + number(b.name)); }).catch(function () {}).then(function () {
      customBoards = customBoards.filter(function (x) { return x !== b; });
      publish();
      Theme.boardIndex = Math.max(0, findIndex(Theme.boards, current, 0));
    });
  };
  Theme.deletePieces = function (s) {
    var current = Theme.pieceSet().name;
    return tx('readwrite', function (st) { st.delete('pieces/' + number(s.name)); }).catch(function () {}).then(function () {
      customSets = customSets.filter(function (x) { return x !== s; });
      publish();
      Theme.pieceIndex = Math.max(0, findIndex(Theme.pieces, current, 0));
    });
  };
  /* An uploaded picture that is not a chessboard itself (a8 and b8 look alike): the squares are laid
     over it half see-through, so the pattern stays visible. */
  Theme.isPicture = function (b) { return b.texture === IMAGE && Math.abs(luminance(b.light) - luminance(b.dark)) < 0.12; };

  root.Theme = Theme;
})(typeof self !== 'undefined' ? self : this);
