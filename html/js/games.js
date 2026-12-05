/* Saved games and your statistics, in the browser's storage. The texts have the same format as the
   Windows version ("Chess game v1" files, stats.txt). Ports of src/Storage.cs and src/Stats.cs. */
(function (root) {
  'use strict';
  var node = typeof require !== 'undefined';
  var Rules = node ? require('./rules.js') : root.Rules;
  var Store = node ? require('./storage.js') : root.Store;
  var HEADER = 'Chess game v1', DIR = 'Games/';

  function pad(n) { return (n < 10 ? '0' : '') + n; }
  function fmtDate(d, seconds) {
    return d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate()) + ' ' + pad(d.getHours()) + ':' +
      pad(d.getMinutes()) + (seconds ? ':' + pad(d.getSeconds()) : '');
  }
  function oneLine(s) { return String(s || '').replace(/[\r\n]/g, ' '); }

  function SavedGame() {
    this.id = null; this.name = ''; this.opponent = ''; this.date = new Date(); this.result = '';
    this.blackAtBottom = false; this.startFen = null; this.moves = []; this.brilliant = [];
  }

  function serialize(g) {
    var mv = g.moves.map(function (m) { return m.from + '-' + m.to + (m.promo ? '=' + m.promo : ''); }).join(' ');
    var lines = [HEADER, 'Name: ' + oneLine(g.name), 'Opponent: ' + oneLine(g.opponent), 'Date: ' + fmtDate(g.date, true),
      'Result: ' + oneLine(g.result), 'View: ' + (g.blackAtBottom ? 'black' : 'white')];
    if (g.startFen) lines.push('Start: ' + g.startFen);
    lines.push('Moves: ' + mv, 'Brilliant: ' + g.brilliant.join(' '));
    return lines.map(function (l) { return l + '\r\n'; }).join('');
  }

  function parse(text, id) {
    var g = new SavedGame(), header = false;
    g.id = id || null;
    text.split(/\r?\n/).forEach(function (raw) {
      var line = raw.trim();
      function after(k) { return line.substring(k.length).trim(); }
      if (line === HEADER) header = true;
      else if (line.indexOf('Name:') === 0) g.name = after('Name:');
      else if (line.indexOf('Opponent:') === 0) g.opponent = after('Opponent:');
      else if (line.indexOf('Result:') === 0) g.result = after('Result:');
      else if (line.indexOf('View:') === 0) g.blackAtBottom = after('View:') === 'black';
      else if (line.indexOf('Start:') === 0) g.startFen = after('Start:');
      else if (line.indexOf('Date:') === 0) {
        var m = /^(\d+)-(\d+)-(\d+) (\d+):(\d+):(\d+)/.exec(after('Date:'));
        if (m) g.date = new Date(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6]);
      } else if (line.indexOf('Brilliant:') === 0) {
        g.brilliant = after('Brilliant:').split(/\s+/).filter(function (x) { return /^\d+$/.test(x); }).map(Number);
      } else if (line.indexOf('Moves:') === 0) {
        after('Moves:').split(/\s+/).filter(Boolean).forEach(function (tok) {
          var pr = tok.split('='), ab = pr[0].split('-');
          g.moves.push(Rules.Move(+ab[0], +ab[1], pr.length > 1 ? +pr[1] : 0));
        });
      }
    });
    if (!header) throw new Error('Not a saved chess game');
    return g;
  }

  function save(g) {
    if (!g.id) {
      var base = 'Game_' + fmtDate(new Date(), true).replace(/[-: ]/g, '').replace(/^(\d{8})/, '$1_'), id = base, n = 2;
      while (Store.exists(DIR + id + '.txt')) id = base + '_' + n++;
      g.id = id;
    }
    Store.writeText(DIR + g.id + '.txt', serialize(g));
  }
  function remove(g) { if (g.id) Store.remove(DIR + g.id + '.txt'); }
  function allGames() {
    var out = [];
    Store.names(DIR).forEach(function (k) {
      try { out.push(parse(Store.readText(k), k.substring(DIR.length).replace(/\.txt$/, ''))); } catch (e) { /* skip */ }
    });
    out.sort(function (a, b) { return b.date - a.date; });
    return out;
  }
  /* Replays the stored moves from the start position; stops at the first illegal move. */
  function replay(g) {
    var h = [g.startFen ? Rules.Position.fromFen(g.startFen) : Rules.Position.start()];
    for (var i = 0; i < g.moves.length; i++) {
      var m = g.moves[i], cur = h[h.length - 1];
      var legal = Rules.legalMoves(cur).filter(function (l) {
        return l.from === m.from && l.to === m.to && (l.promo === m.promo || (m.promo === 0 && l.promo === Rules.Q));
      })[0];
      if (!legal) break;
      h.push(Rules.apply(cur, legal));
    }
    g.brilliant.forEach(function (b) { if (b >= 1 && b < h.length) h[b].brilliant = true; });
    return h;
  }

  // ---------------------------------------------------------------- stats (games against a friend are not counted)
  function PlayerStats() {
    this.brilliant = 0; this.middleWins = this.endWins = 0;
    this.trainerWins = this.trainerLosses = 0;   // full games against the Personal Trainer
    this.whiteGames = this.blackGames = 0;        // finished games vs computer / trainer
    this.cpuWins = {}; this.cpuLosses = {};
  }
  function sum(o) { return Object.keys(o).reduce(function (a, k) { return a + o[k]; }, 0); }
  PlayerStats.prototype.favoriteColor = function () {
    if (this.whiteGames === 0 && this.blackGames === 0) return '–';
    if (this.whiteGames === this.blackGames) return 'Both equal';
    return this.whiteGames > this.blackGames ? 'White' : 'Black';
  };
  PlayerStats.prototype.totalCpuWins = function () { return sum(this.cpuWins); };
  PlayerStats.prototype.totalCpuLosses = function () { return sum(this.cpuLosses); };
  PlayerStats.prototype.winsAt = function (elo) { return this.cpuWins[elo] || 0; };
  PlayerStats.prototype.lossesAt = function (elo) { return this.cpuLosses[elo] || 0; };
  /* outcome from your point of view: +1 win, -1 loss (draws are not counted). */
  PlayerStats.prototype.addComputerGame = function (elo, outcome) {
    var d = outcome > 0 ? this.cpuWins : outcome < 0 ? this.cpuLosses : null;
    if (d) d[elo] = (d[elo] || 0) + 1;
  };
  var SIMPLE = { Brilliant: 'brilliant', MiddlegameWins: 'middleWins', EndgameWins: 'endWins', TrainerWins: 'trainerWins',
    TrainerLosses: 'trainerLosses', WhiteGames: 'whiteGames', BlackGames: 'blackGames' };
  PlayerStats.parse = function (text) {
    var s = new PlayerStats();
    text.split(/\r?\n/).forEach(function (raw) {
      var c = raw.indexOf(':');
      if (c < 0) return;
      var k = raw.substring(0, c).trim(), v = raw.substring(c + 1).trim();
      if (!/^\d+$/.test(v)) return;
      var n = +v;
      if (SIMPLE[k]) s[SIMPLE[k]] = n;
      else if (/^CpuWins -?\d+$/.test(k)) s.cpuWins[+k.substring(8)] = n;
      else if (/^CpuLosses -?\d+$/.test(k)) s.cpuLosses[+k.substring(10)] = n;
    });
    return s;
  };
  PlayerStats.prototype.serialize = function () {
    var self = this, out = [];
    Object.keys(SIMPLE).forEach(function (k) { out.push(k + ': ' + self[SIMPLE[k]]); });
    function keys(o) { return Object.keys(o).map(Number).sort(function (a, b) { return a - b; }); }
    keys(this.cpuWins).forEach(function (k) { out.push('CpuWins ' + k + ': ' + self.cpuWins[k]); });
    keys(this.cpuLosses).forEach(function (k) { out.push('CpuLosses ' + k + ': ' + self.cpuLosses[k]); });
    return out.map(function (l) { return l + '\r\n'; }).join('');
  };
  PlayerStats.prototype.save = function () { Store.writeText('stats.txt', this.serialize()); };
  var current = null;
  PlayerStats.current = function () { if (!current) current = PlayerStats.parse(Store.readText('stats.txt')); return current; };
  PlayerStats.resetCache = function () { current = null; };

  var Games = { SavedGame: SavedGame, serialize: serialize, parse: parse, save: save, remove: remove, allGames: allGames,
    replay: replay, fmtDate: fmtDate, PlayerStats: PlayerStats };
  if (node && typeof module !== 'undefined') module.exports = Games; else root.Games = Games;
})(typeof self !== 'undefined' ? self : this);
