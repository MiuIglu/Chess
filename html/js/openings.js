/* Openings the computer plays from a small book of well-known lines (data: js/data/openings-data.js).
   After the book runs out (or you leave it) the computer plays on by itself. Port of src/Openings.cs. */
(function (root) {
  'use strict';
  var node = typeof require !== 'undefined';
  var Rules = node ? require('./rules.js') : root.Rules;
  var DATA = node ? require('./data/openings-data.js') : root.OPENINGS_DATA;

  function variationName(line) { var c = line.indexOf(':'); return c < 0 ? '' : line.substring(0, c).trim(); }
  function lineMoves(line) { var c = line.indexOf(':'); return (c < 0 ? line : line.substring(c + 1)).trim(); }
  function sq(file, rank) { return (8 - +rank) * 8 + (file.charCodeAt(0) - 97); }

  /* Reads a move in standard notation ("Nf3", "exd5", "O-O", "e8=Q+") for the position. */
  function parseSan(p, san) {
    var s = san.replace(/[+#!?]+$/, ''), legal = Rules.legalMoves(p), i;
    if (s === 'O-O' || s === 'O-O-O') {
      for (i = 0; i < legal.length; i++) {
        var m = legal[i];
        if (Math.abs(p.b[m.from]) === Rules.K && m.to - m.from === (s === 'O-O' ? 2 : -2)) return m;
      }
      return null;
    }
    var promo = 0, eq = s.indexOf('=');
    if (eq >= 0) { promo = '  NBRQ'.indexOf(s[eq + 1]); s = s.substring(0, eq); }
    var piece = Rules.P;
    if (s && 'NBRQK'.indexOf(s[0]) >= 0) { piece = '  NBRQK'.indexOf(s[0]); s = s.substring(1); }
    s = s.split('x').join('');
    if (s.length < 2) return null;
    var to = sq(s[s.length - 2], s[s.length - 1]), dis = s.substring(0, s.length - 2), found = 0, result = null;
    legal.forEach(function (m) {
      if (m.to !== to || Math.abs(p.b[m.from]) !== piece) return;
      if (promo && m.promo !== promo) return;
      for (var k = 0; k < dis.length; k++) {
        var c = dis[k];
        if (c >= 'a' && c <= 'h' && (m.from & 7) !== c.charCodeAt(0) - 97) return;
        if (c >= '1' && c <= '8' && (m.from >> 3) !== 8 - +c) return;
      }
      result = m; found++;
    });
    return found === 1 ? result : null;
  }

  function Opening(name, computerWhite, lines) {
    this.name = name;
    this.computerWhite = computerWhite;   // true: the computer plays White, you play Black
    this.lines = lines;
    this._book = null;
    this._plan = null;
  }
  /* [line, position, move] for every move of every line. */
  Opening.prototype.walk = function () {
    var out = [];
    this.lines.forEach(function (line) {
      var p = Rules.Position.start(), sans = lineMoves(line).split(/\s+/);
      for (var i = 0; i < sans.length; i++) {
        var m = parseSan(p, sans[i]);
        if (!m) break;
        out.push([line, p, m]);
        p = Rules.apply(p, m);
      }
    });
    return out;
  };
  Opening.prototype.book = function () {
    if (!this._book) {
      var book = {}, cw = this.computerWhite;
      this.walk().forEach(function (e) {
        if (e[1].whiteToMove !== cw) return;
        var key = Rules.repetitionKey(e[1]), lst = book[key] || (book[key] = []);
        if (!lst.some(function (x) { return x[0].from === e[2].from && x[0].to === e[2].to; })) lst.push([e[2], variationName(e[0])]);
      });
      this._book = book;
    }
    return this._book;
  };
  /* A book move for this position with the variation's name ([move, name]), or null. */
  Opening.prototype.bookMove = function (p, rnd) {
    if (p.whiteToMove !== this.computerWhite) return null;
    var lst = this.book()[Rules.repetitionKey(p)];
    if (!lst || !lst.length) return null;
    return lst[Math.floor((rnd || Math.random)() * lst.length)];
  };
  /* Typical moves of this opening that are legal here, in the order of the lines. */
  Opening.prototype.planMoves = function (p) {
    if (!this._plan) {
      var plan = [], cw = this.computerWhite;
      this.walk().forEach(function (e) {
        if (e[1].whiteToMove !== cw) return;
        var v = e[1].b[e[2].from];
        if (!plan.some(function (x) { return x[0].from === e[2].from && x[0].to === e[2].to && x[1] === v; })) plan.push([e[2], v]);
      });
      this._plan = plan;
    }
    var legal = Rules.legalMoves(p), out = [];
    this._plan.forEach(function (e) {
      for (var i = 0; i < legal.length; i++) {
        var m = legal[i];
        if (m.from === e[0].from && m.to === e[0].to && p.b[m.from] === e[1]) { out.push(m); break; }
      }
    });
    return out;
  };
  /* Your first move(s) to get into the opening, e.g. "e4" when the computer plays Black. */
  Opening.prototype.yourFirstMove = function () {
    if (this.computerWhite) return null;
    var order = [];
    this.lines.forEach(function (line) {
      var mv = lineMoves(line).split(/\s+/);
      if (mv.length && mv[0] && order.indexOf(mv[0]) < 0) order.push(mv[0]);
    });
    return order.join(' or ');
  };

  function make(list) { return list.map(function (o) { return new Opening(o.name, o.computerWhite, o.lines); }); }
  var BLACK = make(DATA.black), WHITE = make(DATA.white);

  var Openings = { BLACK: BLACK, WHITE: WHITE, ALL: BLACK.concat(WHITE), parseSan: parseSan,
    variationName: variationName, lineMoves: lineMoves, Opening: Opening };
  if (node && typeof module !== 'undefined') module.exports = Openings; else root.Openings = Openings;
})(typeof self !== 'undefined' ? self : this);
