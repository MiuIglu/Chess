/* Drawing on <canvas>: pieces in all looks, board squares with wood / marble textures, the app icon,
   the round badges and the flags. Port of the Gfx class (src/Program.cs), Theme.DrawStyledPiece
   (src/Theme.cs), the badge controls and L.DrawFlag (src/Lang.cs). Piece glyphs come from the bundled
   font fonts/chess-glyphs.ttf (Noto Sans Symbols 2), so they look the same on every phone and computer. */
(function (root) {
  'use strict';
  var C = Theme.C, css = Theme.css, Pal = Theme.Pal;
  var SOLID = '♚♛♜♝♞♟', OUTLINE = '♔♕♖♗♘♙';   // index 6 - piece type
  // Same piece font as the Windows app (Segoe UI Symbol) where it exists; elsewhere (phones, Linux, Mac)
  // the bundled Noto Sans Symbols 2 subset: its knight looks like Segoe's (DejaVu's looked odd), and its line
  // metrics were set to Segoe's so pieces sit the same. ASC / DESC: only used if the browser can't measure them.
  var FONT = '"Segoe UI Symbol", ChessGlyphs', ASC = 1.079, DESC = 0.251;
  var G = { SOLID: SOLID, OUTLINE: OUTLINE };
  G.dpr = function () { return Math.min(3, Math.max(1, root.devicePixelRatio || 1)); };
  G.uiFont = '"Segoe UI", system-ui, -apple-system, Roboto, "Noto Sans", "Helvetica Neue", Arial, sans-serif';
  G.font = function (px, bold, italic) { return (italic ? 'italic ' : '') + (bold ? 'bold ' : '') + Math.max(1, Math.round(px)) + 'px ' + G.uiFont; };

  function canvas(w, h) { var c = document.createElement('canvas'); c.width = Math.max(1, Math.round(w)); c.height = Math.max(1, Math.round(h)); return c; }
  G.canvas = canvas;

  /* Prepares a canvas element for crisp drawing at the device pixel ratio; returns its context (CSS px). */
  G.setup = function (cv, w, h) {
    var d = G.dpr();
    cv.style.width = w + 'px'; cv.style.height = h + 'px';
    var W = Math.round(w * d), H = Math.round(h * d);
    if (cv.width !== W || cv.height !== H) { cv.width = W; cv.height = H; }
    var g = cv.getContext('2d');
    g.setTransform(d, 0, 0, d, 0, 0);
    g.clearRect(0, 0, w, h);
    return g;
  };

  // ---------------------------------------------------------------- glyphs
  function glyphText(g, ch, w, h, mode, color, lineWidth) {
    var px = Math.max(1, Math.round(h * 0.8));
    g.font = px + 'px ' + FONT;
    g.textAlign = 'center';
    g.textBaseline = 'alphabetic';
    // centered on the font's line box, like StringAlignment.Center in the Windows app
    var m = g.measureText(ch), fa = m.fontBoundingBoxAscent, fd = m.fontBoundingBoxDescent;
    if (!(fa > 0) || !(fd >= 0)) { fa = ASC * px; fd = DESC * px; }
    var y = h / 2 - (fa + fd) / 2 + fa;
    if (mode === 'fill') { g.fillStyle = color; g.fillText(ch, w / 2, y); }
    else { g.strokeStyle = color; g.lineWidth = lineWidth; g.lineJoin = 'round'; g.strokeText(ch, w / 2, y); }
  }

  var silCache = {};
  /* The whole piece area (holes of the glyph filled in) as a white mask canvas of w x h device pixels. */
  function silhouette(ch, w, h) {
    var key = ch + w + 'x' + h;
    if (silCache[key]) return silCache[key];
    var c = canvas(w, h), g = c.getContext('2d');
    glyphText(g, ch, w, h, 'fill', '#fff');
    var img = g.getImageData(0, 0, c.width, c.height), d = img.data, W = c.width, H = c.height;
    var outside = new Uint8Array(W * H), stack = [];
    function push(x, y) { var i = y * W + x; if (!outside[i] && d[i * 4 + 3] < 128) { outside[i] = 1; stack.push(i); } }
    for (var x = 0; x < W; x++) { push(x, 0); push(x, H - 1); }
    for (var y = 0; y < H; y++) { push(0, y); push(W - 1, y); }
    while (stack.length) {
      var i = stack.pop(), px = i % W, py = (i - px) / W;
      if (px > 0) push(px - 1, py);
      if (px < W - 1) push(px + 1, py);
      if (py > 0) push(px, py - 1);
      if (py < H - 1) push(px, py + 1);
    }
    var minX = W, minY = H, maxX = -1, maxY = -1;
    for (var k = 0; k < W * H; k++) {
      if (!outside[k]) d[k * 4 + 3] = 255;
      if (d[k * 4 + 3] > 40) {
        var xx = k % W, yy = (k - xx) / W;
        if (xx < minX) minX = xx; if (xx > maxX) maxX = xx; if (yy < minY) minY = yy; if (yy > maxY) maxY = yy;
      }
      d[k * 4] = d[k * 4 + 1] = d[k * 4 + 2] = 255;
    }
    g.putImageData(img, 0, 0);
    c.bounds = maxX < 0 ? null : { x: minX, y: minY, w: maxX - minX + 1, h: maxY - minY + 1 };
    if (Object.keys(silCache).length > 400) silCache = {};
    silCache[key] = c;
    return c;
  }

  /* Draws `mask` (white shape) onto g filled with fillStyle. */
  function fillMask(g, mask, fillStyle, dx, dy) {
    var t = canvas(mask.width, mask.height), tg = t.getContext('2d');
    tg.drawImage(mask, 0, 0);
    tg.globalCompositeOperation = 'source-in';
    tg.fillStyle = fillStyle;
    tg.fillRect(0, 0, t.width, t.height);
    g.drawImage(t, dx || 0, dy || 0);
    return t;
  }
  function darken(c, t) { return C(Math.trunc(c[0] * (1 - t)), Math.trunc(c[1] * (1 - t)), Math.trunc(c[2] * (1 - t)), c[3]); }
  function lighten(c, t) { return C(Math.trunc(c[0] + (255 - c[0]) * t), Math.trunc(c[1] + (255 - c[1]) * t), Math.trunc(c[2] + (255 - c[2]) * t), c[3]); }
  /* Gradient across r at the given angle (degrees, 0 = left to right, 90 = top to bottom). */
  function linear(g, r, angle, stops) {
    var a = angle * Math.PI / 180, dx = Math.cos(a), dy = Math.sin(a);
    var half = (Math.abs(r.w * dx) + Math.abs(r.h * dy)) / 2, cx = r.x + r.w / 2, cy = r.y + r.h / 2;
    var lg = g.createLinearGradient(cx - dx * half, cy - dy * half, cx + dx * half, cy + dy * half);
    stops.forEach(function (s) { lg.addColorStop(s[0], css(s[1])); });
    return lg;
  }
  G.linear = linear;
  /* Soft highlight in the upper left (drawn with source-atop: stays inside the piece). */
  function shine(g, b, alpha) {
    var hx = b.x - b.w * 0.15, hy = b.y - b.h * 0.2, hw = b.w * 0.85, hh = b.h * 0.7;
    g.save();
    g.globalCompositeOperation = 'source-atop';
    g.translate(hx + hw / 2, hy + hh / 2);
    g.scale(hw / 2, hh / 2);
    var rg = g.createRadialGradient(-0.1, -0.1, 0, 0, 0, 1);
    rg.addColorStop(0, 'rgba(255,255,255,' + (alpha / 255).toFixed(3) + ')');
    rg.addColorStop(1, 'rgba(255,255,255,0)');
    g.fillStyle = rg;
    g.beginPath(); g.arc(0, 0, 1, 0, Math.PI * 2); g.fill();
    g.restore();
  }

  var pieceCache = {}, cacheCount = 0;
  /* Draws a piece in the chosen set. strong: small icons (captured pieces, promotion) – black pieces
     filled completely; these stay visible even with the invisible set. */
  G.drawPiece = function (g, v, x, y, w, h, strong) {
    if (!v) return;
    var set = Theme.pieceSet();
    var forceClassic = strong && set.look === Theme.INVISIBLE;
    if (forceClassic || Theme.pieceIndex === 0) set = Theme.BASE_PIECES[0];
    G.drawStyledPiece(g, v, x, y, w, h, set, strong && set.look === Theme.CLASSIC);
  };
  G.drawStyledPiece = function (g, v, x, y, w, h, set, strong) {
    if (!v || set.look === Theme.INVISIBLE) return;
    if (set.look === Theme.CUSTOM) {
      var img = set.images && set.images[v];
      if (!img) return;
      var sc = Math.min(w / img.width, h / img.height), iw = img.width * sc, ih = img.height * sc;
      g.save(); g.imageSmoothingQuality = 'high';
      g.drawImage(img, x + (w - iw) / 2, y + (h - ih) / 2, iw, ih);
      g.restore();
      return;
    }
    var d = G.dpr(), W = Math.max(4, Math.round(w * d)), H = Math.max(4, Math.round(h * d));
    var key = set.name + '|' + v + '|' + W + 'x' + H + (strong ? 's' : '');
    var c = pieceCache[key];
    if (!c) {
      c = renderPiece(v, W, H, set, strong);
      if (++cacheCount > 600) { pieceCache = {}; cacheCount = 0; }
      pieceCache[key] = c;
    }
    g.drawImage(c, x, y, w, h);
  };
  /* Also the silhouettes: shapes made before the piece font was loaded would not fit the glyph outline. */
  G.clearPieceCache = function () { pieceCache = {}; cacheCount = 0; silCache = {}; };

  function renderPiece(v, W, H, set, strong) {
    var c = canvas(W, H), g = c.getContext('2d'), idx = 6 - Math.abs(v), white = v > 0, h = H;
    var body = silhouette(SOLID[idx], W, H), b = body.bounds;
    if (!b) return c;
    var look = set.look, c1 = white ? set.white1 : set.black1, c2 = white ? set.white2 : set.black2, line = white ? set.whiteLine : set.blackLine;
    if (look === Theme.CLASSIC) {
      if (white) {
        fillMask(g, body, '#fff');
        glyphText(g, OUTLINE[idx], W, H, 'fill', 'rgb(25,25,25)');
      } else if (strong) {   // solid dark silhouette, details as grey lines
        fillMask(g, body, 'rgb(25,25,25)');
        glyphText(g, SOLID[idx], W, H, 'stroke', 'rgb(150,150,150)', Math.max(1, H / 40));
      } else {
        glyphText(g, SOLID[idx], W, H, 'stroke', 'rgba(255,255,255,0.47)', Math.max(1, H / 70) * 2);
        glyphText(g, SOLID[idx], W, H, 'fill', 'rgb(25,25,25)');
      }
      return c;
    }
    if (look === Theme.REAL3D) {   // the ray-traced pieces of the desktop app are drawn as polished, turned wood
      look = Theme.GLOSSY;
      c2 = darken(c1, 0.38);
    }
    if (look === Theme.SHADED3D || look === Theme.METAL || look === Theme.GLASS) {   // drop shadow
      fillMask(g, body, 'rgba(0,0,0,' + ((look === Theme.GLASS ? 45 : 70) / 255).toFixed(3) + ')', h * 0.035, h * 0.05);
    }
    if (look === Theme.GLOSSY) {   // soft round shadow on the "floor"
      var fx = b.x - b.w * 0.02, fy = b.y + b.h - h * 0.05, fw = b.w * 1.08, fh = h * 0.11;
      g.save(); g.translate(fx + fw / 2, fy + fh / 2); g.scale(fw / 2, fh / 2);
      var rg = g.createRadialGradient(0, 0, 0, 0, 0, 1);
      rg.addColorStop(0, 'rgba(0,0,0,0.43)'); rg.addColorStop(1, 'rgba(0,0,0,0)');
      g.fillStyle = rg; g.beginPath(); g.arc(0, 0, 1, 0, Math.PI * 2); g.fill(); g.restore();
    }
    var grow = { x: b.x - 1, y: b.y - 1, w: b.w + 2, h: b.h + 2 };
    var t = canvas(W, H), tg = t.getContext('2d');
    tg.drawImage(body, 0, 0);
    tg.globalCompositeOperation = 'source-in';
    if (look === Theme.GLOSSY) {
      tg.fillStyle = linear(tg, grow, 0, [[0, darken(c2, 0.25)], [0.12, c2], [0.3, c1], [0.4, lighten(c1, 0.55)], [0.55, c1], [0.82, c2], [1, darken(c2, 0.35)]]);
      tg.fillRect(0, 0, W, H);
      tg.globalCompositeOperation = 'source-atop';
      tg.fillStyle = linear(tg, grow, 90, [[0, C(255, 255, 255, 25)], [1, C(0, 0, 0, 110)]]);
      tg.fillRect(0, 0, W, H);
      shine(tg, b, 170);
      // thin bright rim on the right edge
      var rim = canvas(W, H), rgx = rim.getContext('2d');
      rgx.drawImage(body, 0, 0);
      rgx.globalCompositeOperation = 'destination-out';
      rgx.drawImage(body, -h * 0.02, 0);
      rgx.globalCompositeOperation = 'source-in';
      rgx.fillStyle = 'rgba(255,255,255,0.27)'; rgx.fillRect(0, 0, W, H);
      tg.drawImage(rim, 0, 0);
    } else if (look === Theme.FLAT || look === Theme.BOLD) {
      tg.fillStyle = css(c1); tg.fillRect(0, 0, W, H);
    } else if (look === Theme.SHADED3D) {
      tg.fillStyle = linear(tg, grow, 65, [[0, c1], [1, c2]]); tg.fillRect(0, 0, W, H);
      shine(tg, b, 150);
    } else if (look === Theme.METAL) {
      tg.fillStyle = linear(tg, grow, 0, [[0, c2], [0.25, c1], [0.42, lighten(c1, 0.6)], [0.6, c1], [0.85, c2], [1, lighten(c2, 0.2)]]);
      tg.fillRect(0, 0, W, H);
      shine(tg, b, 110);
    } else if (look === Theme.GLASS) {
      tg.fillStyle = linear(tg, grow, 80, [[0, Theme.withAlpha(c1, 170)], [1, Theme.withAlpha(c2, 215)]]); tg.fillRect(0, 0, W, H);
      shine(tg, b, 200);
    } else if (look === Theme.NEON) {
      tg.fillStyle = 'rgba(18,16,28,0.92)'; tg.fillRect(0, 0, W, H);
    }
    g.drawImage(t, 0, 0);
    if (look === Theme.NEON) {   // glow: wide transparent strokes, then the bright lines
      for (var i = 3; i >= 1; i--) glyphText(g, OUTLINE[idx], W, H, 'stroke', css(Theme.withAlpha(c1, 40 + (3 - i) * 30)), h * 0.025 * i);
      glyphText(g, OUTLINE[idx], W, H, 'fill', css(line));
    } else {
      var alpha = look === Theme.FLAT || look === Theme.BOLD ? 255 : look === Theme.GLOSSY ? 150 : 215;
      glyphText(g, OUTLINE[idx], W, H, 'fill', css(Theme.withAlpha(line, alpha)));
      if (look === Theme.BOLD) glyphText(g, OUTLINE[idx], W, H, 'stroke', css(line), Math.max(1.2, h * 0.022));
    }
    return c;
  }

  /* Outline glyph only, dashed (the "Invisible" tile in the design window). */
  G.dashedKnight = function (g, x, y, w, h) {
    g.save(); g.translate(x, y); g.setLineDash([4, 3]);
    glyphText(g, OUTLINE[4], w, h, 'stroke', 'rgba(90,90,90,0.6)', 1.5);
    g.restore();
  };

  // ---------------------------------------------------------------- board squares and textures
  var textures = {};
  function seedOf(key) { var h = 0; for (var i = 0; i < key.length; i++) h = (h * 31 + key.charCodeAt(i)) & 0x7fffffff; return h; }
  function mulberry(a) { return function () { a |= 0; a = a + 0x6D2B79F5 | 0; var t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
  /* Tileable wood grain or cloudy marble in the given color. */
  function makeTexture(kind, base, seed) {
    var S = 256, N = 8, rnd = mulberry(seed);
    function grid(n) {
      var a = [];
      for (var i = 0; i <= n; i++) { a.push([]); for (var j = 0; j <= n; j++) a[i].push(rnd()); }
      for (i = 0; i <= n; i++) { a[i][n] = a[i][0]; a[n][i] = a[0][i]; }
      return a;
    }
    var g1 = grid(N), g2 = grid(N * 2), g3 = grid(4);
    function noise(gr, n, x, y) {
      var fx0 = Math.floor(x), fy0 = Math.floor(y), x0 = ((fx0 % n) + n) % n, y0 = ((fy0 % n) + n) % n;
      var fx = x - fx0, fy = y - fy0;
      fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
      var a = gr[x0][y0], b = gr[x0 + 1][y0], c = gr[x0][y0 + 1], d = gr[x0 + 1][y0 + 1], top = a + (b - a) * fx;
      return top + ((c + (d - c) * fx) - top) * fy;
    }
    var cv = canvas(S, S), g = cv.getContext('2d'), img = g.createImageData(S, S), px = img.data;
    for (var y = 0; y < S; y++) {
      for (var x = 0; x < S; x++) {
        var u = x / S, v = y / S, shade;
        var turb = noise(g1, N, u * N, v * N) * 0.65 + noise(g2, N * 2, u * N * 2, v * N * 2) * 0.35;
        if (kind === Theme.WOOD) {
          var bend = noise(g3, 4, u * 4, v * 4), ring = Math.sin((v * 12 + bend * 1.3) * Math.PI * 2);
          shade = 0.92 + ring * 0.055 + (noise(g2, N * 2, u * N * 2, v * N * 2) - 0.5) * 0.05 + (rnd() - 0.5) * 0.025;
        } else {
          var vein = Math.abs(Math.sin((u * 2 + v + turb * 1.6) * Math.PI));
          shade = 0.97 + (turb - 0.5) * 0.1 - 0.16 * Math.exp(-(vein * vein) / 0.0025);
        }
        var o = (y * S + x) * 4;
        px[o] = Math.min(255, base[0] * shade); px[o + 1] = Math.min(255, base[1] * shade); px[o + 2] = Math.min(255, base[2] * shade); px[o + 3] = 255;
      }
    }
    g.putImageData(img, 0, 0);
    return cv;
  }
  /* One square of a board theme (also used for the small previews). */
  G.fillSquare = function (g, x, y, w, h, light, t) {
    t = t || Theme.board();
    if (t.texture === Theme.IMAGE) {
      if (!t.image) { g.fillStyle = css(light ? t.light : t.dark); g.fillRect(x, y, w, h); return; }
      var cw = t.image.width / 8, ch = t.image.height / 8;   // light square = a8, dark square = b8 of the picture
      g.drawImage(t.image, light ? 0 : cw, 0, cw, ch, x, y, w, h);
      if (Theme.isPicture(t)) G.squareOverlay(g, x, y, w, h, light);
      return;
    }
    if (t.texture === Theme.NONE) { g.fillStyle = css(light ? t.light : t.dark); g.fillRect(x, y, w, h); return; }
    var key = t.name + (light ? 'L' : 'D'), tex = textures[key];
    if (!tex) { tex = textures[key] = makeTexture(t.texture, light ? t.light : t.dark, seedOf(key)); tex.pattern = null; }
    var pat = g.createPattern(tex, 'repeat');
    var ox = (x * 0.7 + y * 1.3) % tex.width, oy = (y * 0.9) % tex.height;   // neighbouring squares don't look identical
    if (pat.setTransform && typeof DOMMatrix !== 'undefined') pat.setTransform(new DOMMatrix([1, 0, 0, 1, ox, oy]));
    g.fillStyle = pat;
    g.fillRect(x, y, w, h);
  };
  G.squareOverlay = function (g, x, y, w, h, light) { g.fillStyle = light ? 'rgba(255,255,255,0.275)' : 'rgba(30,30,40,0.43)'; g.fillRect(x, y, w, h); };
  /* Main board: with an uploaded board picture each square shows its own part of the picture. */
  G.fillBoardSquare = function (g, x, y, s, light, screenRow, screenCol) {
    var b = Theme.board();
    if (b.texture !== Theme.IMAGE || !b.image) { G.fillSquare(g, x, y, s, s, light); return; }
    var cw = b.image.width / 8, ch = b.image.height / 8;
    g.drawImage(b.image, screenCol * cw, screenRow * ch, cw, ch, x, y, s, s);
    if (Theme.isPicture(b)) G.squareOverlay(g, x, y, s, s, light);
  };

  // ---------------------------------------------------------------- shapes
  G.roundRect = function (g, x, y, w, h, r) {
    g.beginPath();
    g.moveTo(x + r, y); g.arcTo(x + w, y, x + w, y + h, r); g.arcTo(x + w, y + h, x, y + h, r);
    g.arcTo(x, y + h, x, y, r); g.arcTo(x, y, x + w, y, r); g.closePath();
  };
  function ellipse(g, x, y, w, h) { g.beginPath(); g.ellipse(x + w / 2, y + h / 2, w / 2, h / 2, 0, 0, Math.PI * 2); }

  /* App icon: rounded square in the board colors with a knight. */
  G.drawIcon = function (g, size) {
    var b = Theme.board();
    G.roundRect(g, 0, 0, size - 1, size - 1, size * 0.18);
    g.fillStyle = linear(g, { x: 0, y: 0, w: size, h: size }, 45, [[0, b.light], [1, b.dark]]);
    g.fill();
    G.drawPiece(g, Rules.N, 0, size * 0.02, size, size);
  };

  // ---------------------------------------------------------------- round badges
  function badgeBase(g, w, color) {
    var pad = 2, d = w - 2 * pad, r = { x: pad, y: pad, w: d * 0.94, h: d * 0.94 };
    g.fillStyle = 'rgba(0,0,0,0.35)'; ellipse(g, r.x + d * 0.04, r.y + d * 0.06, r.w, r.h); g.fill();
    g.fillStyle = css(color); ellipse(g, r.x, r.y, r.w, r.h); g.fill();
    g.strokeStyle = '#fff'; g.lineWidth = Math.max(1.5, d / 14); ellipse(g, r.x, r.y, r.w, r.h); g.stroke();
    return r;
  }
  G.drawBrilliantBadge = function (g, x, y, size) {
    var d = size;
    g.save();
    g.fillStyle = 'rgba(0,0,0,0.35)'; ellipse(g, x + d * 0.04, y + d * 0.06, d * 0.94, d * 0.94); g.fill();
    g.fillStyle = css(Theme.BRILLIANT); ellipse(g, x, y, d * 0.94, d * 0.94); g.fill();
    g.strokeStyle = '#fff'; g.lineWidth = Math.max(1.5, d / 14); ellipse(g, x, y, d * 0.94, d * 0.94); g.stroke();
    g.fillStyle = '#fff'; g.font = G.font(d * 0.5, true); g.textAlign = 'center'; g.textBaseline = 'middle';
    g.fillText('!!', x + d * 0.47, y + d * 0.49);
    g.restore();
  };
  G.paint = {
    brilliant: function (g, w) { G.drawBrilliantBadge(g, 2, 2, w - 4); },
    design: function (g, w) {   // paint brush on purple: board and piece design
      var r = badgeBase(g, w, C(130, 80, 150));
      function P(x, y) { return [r.x + r.w * x, r.y + r.h * y]; }
      function line(a, b, col, width, capStyle) { g.strokeStyle = col; g.lineWidth = width; g.lineCap = capStyle; g.beginPath(); g.moveTo(a[0], a[1]); g.lineTo(b[0], b[1]); g.stroke(); }
      line(P(0.78, 0.2), P(0.53, 0.45), 'rgb(235,190,120)', r.w * 0.13, 'round');
      line(P(0.55, 0.43), P(0.45, 0.53), 'rgb(205,210,218)', r.w * 0.16, 'butt');
      g.fillStyle = 'rgb(255,205,60)';
      g.beginPath(); var a = P(0.4, 0.48); g.moveTo(a[0], a[1]);
      var c1 = P(0.32, 0.55), c2 = P(0.24, 0.7), e = P(0.2, 0.8); g.bezierCurveTo(c1[0], c1[1], c2[0], c2[1], e[0], e[1]);
      c1 = P(0.3, 0.76); c2 = P(0.45, 0.68); e = P(0.5, 0.58); g.bezierCurveTo(c1[0], c1[1], c2[0], c2[1], e[0], e[1]);
      g.closePath(); g.fill();
      g.strokeStyle = 'rgb(255,205,60)'; g.lineWidth = r.w * 0.07; g.lineCap = 'round';
      g.beginPath(); a = P(0.2, 0.84); g.moveTo(a[0], a[1]);
      c1 = P(0.35, 0.9); c2 = P(0.55, 0.78); e = P(0.7, 0.82); g.bezierCurveTo(c1[0], c1[1], c2[0], c2[1], e[0], e[1]); g.stroke();
    },
    gear: function (g, w) {
      var r = badgeBase(g, w, C(96, 104, 118)), cx = r.x + r.w / 2, cy = r.y + r.h / 2;
      var outer = r.w * 0.34, inner = r.w * 0.25, hole = r.w * 0.1, teeth = 8;
      g.beginPath();
      for (var i = 0; i < teeth; i++) {
        var a = i * 2 * Math.PI / teeth, wd = Math.PI / teeth * 0.55;
        [[a - wd * 1.25, inner], [a - wd * 0.8, outer], [a + wd * 0.8, outer], [a + wd * 1.25, inner]].forEach(function (p, k) {
          var x = cx + Math.cos(p[0]) * p[1], y = cy + Math.sin(p[0]) * p[1];
          if (i === 0 && k === 0) g.moveTo(x, y); else g.lineTo(x, y);
        });
      }
      g.closePath();
      g.moveTo(cx + hole, cy); g.arc(cx, cy, hole, 0, Math.PI * 2);
      g.fillStyle = '#fff'; g.fill('evenodd');
    },
    lamp: function (g, w) {
      var r = badgeBase(g, w, C(214, 160, 20)), cx = r.x + r.w / 2, ww = r.w, y = r.y;
      g.fillStyle = '#fff';
      ellipse(g, cx - ww * 0.2, y + ww * 0.16, ww * 0.4, ww * 0.4); g.fill();
      g.beginPath(); g.moveTo(cx - ww * 0.15, y + ww * 0.46); g.lineTo(cx + ww * 0.15, y + ww * 0.46);
      g.lineTo(cx + ww * 0.1, y + ww * 0.62); g.lineTo(cx - ww * 0.1, y + ww * 0.62); g.closePath(); g.fill();
      g.fillRect(cx - ww * 0.1, y + ww * 0.65, ww * 0.2, ww * 0.06);
      g.fillRect(cx - ww * 0.07, y + ww * 0.73, ww * 0.14, ww * 0.05);
    },
    stats: function (g, w) {
      var r = badgeBase(g, w, C(46, 140, 110)), bw = r.w * 0.12, gap = r.w * 0.06, base = r.y + r.h * 0.72;
      var x0 = r.x + r.w / 2 - (3 * bw + 2 * gap) / 2;
      g.fillStyle = '#fff';
      [0.2, 0.32, 0.44].forEach(function (hh, i) { g.fillRect(x0 + i * (bw + gap), base - r.h * hh, bw, r.h * hh); });
    },
    fullscreen: function (g, w, isFull) {
      var r = badgeBase(g, w, C(70, 90, 120)), d = w - 4, cx = r.x + r.w / 2, cy = r.y + r.h / 2, a = r.w * 0.2, l = r.w * 0.11;
      g.strokeStyle = '#fff'; g.lineWidth = Math.max(2, d / 16); g.lineCap = 'round'; g.lineJoin = 'round';
      for (var i = 0; i < 4; i++) {
        var sx = i % 2 === 0 ? -1 : 1, sy = i < 2 ? -1 : 1, x = cx + sx * a, y = cy + sy * a, dr = isFull ? -1 : 1;
        var tx = isFull ? x - sx * l : x, ty = isFull ? y - sy * l : y;
        g.beginPath(); g.moveTo(tx, ty - sy * l * dr); g.lineTo(tx, ty); g.lineTo(tx - sx * l * dr, ty); g.stroke();
      }
    },
    learn: function (g, w) {
      var r = badgeBase(g, w, C(214, 128, 30));
      var s = Theme.BASE_PIECES[0], white = new Theme.PieceSet('w', Theme.FLAT, C(255, 255, 255), C(255, 255, 255), C(255, 255, 255), s.black1, s.black2, s.blackLine);
      G.drawStyledPiece(g, Rules.N, r.x + r.w * 0.12, r.y + r.h * 0.12, r.w * 0.76, r.h * 0.76, white);
    },
    language: function (g, w) {
      var d = w - 4, r = { x: 2, y: 2, w: d * 0.94, h: d * 0.94 };
      g.fillStyle = 'rgba(0,0,0,0.35)'; ellipse(g, r.x + d * 0.04, r.y + d * 0.06, r.w, r.h); g.fill();
      g.save(); ellipse(g, r.x, r.y, r.w, r.h); g.clip();
      var fw = r.w * 1.5;   // flag 3:2, centered: the middle part fills the circle
      G.drawFlag(g, Lang.code, r.x + (r.w - fw) / 2, r.y, fw, r.h);
      g.restore();
      g.strokeStyle = '#fff'; g.lineWidth = Math.max(1.5, d / 14); ellipse(g, r.x, r.y, r.w, r.h); g.stroke();
    }
  };

  // ---------------------------------------------------------------- flags
  G.drawFlag = function (g, code, x, y, w, h) {
    g.save();
    g.beginPath(); g.rect(x, y, w, h); g.clip();
    function stripes(vertical, cols) {
      cols.forEach(function (c, i) {
        g.fillStyle = c;
        if (vertical) g.fillRect(x + w * i / 3, y, w / 3 + 0.5, h); else g.fillRect(x, y + h * i / 3, w, h / 3 + 0.5);
      });
    }
    if (code === 'de') stripes(false, ['#000', 'rgb(221,0,0)', 'rgb(255,206,0)']);
    else if (code === 'fr') stripes(true, ['rgb(0,35,149)', '#fff', 'rgb(237,41,57)']);
    else if (code === 'it') stripes(true, ['rgb(0,146,70)', '#fff', 'rgb(206,43,55)']);
    else if (code === 'ru') stripes(false, ['#fff', 'rgb(0,57,166)', 'rgb(213,43,30)']);
    else if (code === 'es') { g.fillStyle = 'rgb(198,11,30)'; g.fillRect(x, y, w, h); g.fillStyle = 'rgb(255,196,0)'; g.fillRect(x, y + h / 4, w, h / 2); }
    else if (code === 'tr') {
      g.fillStyle = 'rgb(227,10,23)'; g.fillRect(x, y, w, h);
      var cx = x + w * 0.38, cy = y + h / 2, r1 = h * 0.25, r2 = h * 0.2;
      g.fillStyle = '#fff'; g.beginPath(); g.arc(cx, cy, r1, 0, Math.PI * 2); g.fill();
      g.fillStyle = 'rgb(227,10,23)'; g.beginPath(); g.arc(cx + h * 0.06, cy, r2, 0, Math.PI * 2); g.fill();
      var sx = cx + h * 0.27, rad = h * 0.12;
      g.fillStyle = '#fff'; g.beginPath();
      for (var i = 0; i < 10; i++) {
        var a = Math.PI * i / 5 + Math.PI, rr = i % 2 === 0 ? rad : rad * 0.4;
        if (i === 0) g.moveTo(sx + Math.cos(a) * rr, cy + Math.sin(a) * rr); else g.lineTo(sx + Math.cos(a) * rr, cy + Math.sin(a) * rr);
      }
      g.closePath(); g.fill();
    } else {   // Union Jack
      var red = 'rgb(200,16,46)', t = h / 30;
      g.fillStyle = 'rgb(1,33,105)'; g.fillRect(x, y, w, h);
      [['#fff', 6 * t], [red, 2 * t]].forEach(function (e) {
        g.strokeStyle = e[0]; g.lineWidth = e[1];
        g.beginPath(); g.moveTo(x, y); g.lineTo(x + w, y + h); g.moveTo(x + w, y); g.lineTo(x, y + h); g.stroke();
      });
      var mx = x + w / 2, my = y + h / 2;
      g.fillStyle = '#fff'; g.fillRect(mx - 5 * t, y, 10 * t, h); g.fillRect(x, my - 5 * t, w, 10 * t);
      g.fillStyle = red; g.fillRect(mx - 3 * t, y, 6 * t, h); g.fillRect(x, my - 3 * t, w, 6 * t);
    }
    g.restore();
  };

  root.Gfx = G;
})(typeof self !== 'undefined' ? self : this);
