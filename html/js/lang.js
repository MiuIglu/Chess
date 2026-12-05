/* Translations from the shared lang/*.txt files (built into js/data/lang-data.js by tools/build_data.py).
   One line per text: English¦Deutsch¦Français¦Español¦Italiano¦Türkçe¦Русский  ("\n" = new line).
   Numbers in a text are matched as placeholders, so "Level 3" finds "Level 12". Port of src/Lang.cs. */
(function (root) {
  'use strict';
  var node = typeof require !== 'undefined';
  var LINES = node ? require('./data/lang-data.js') : root.LANG_LINES;
  var Store = node ? require('./storage.js') : root.Store;

  var CODES = ['en', 'de', 'fr', 'es', 'it', 'tr', 'ru'];
  var NAMES = ['English', 'Deutsch', 'Français', 'Español', 'Italiano', 'Türkçe', 'Русский'];
  var SLOT = '\u0001';
  var L = { CODES: CODES, NAMES: NAMES, code: 'en', exact: {}, pattern: {}, listeners: [] };

  function unescape(s) { return s.split('\\n').join('\n'); }

  /* Replaces every number by a slot (keeps {0} placeholders of format strings). */
  function normalize(s) {
    var nums = [];
    var k = s.replace(/\d+/g, function (m, off) {
      if (off > 0 && s[off - 1] === '{' && s[off + m.length] === '}') return m;
      nums.push(m);
      return SLOT;
    });
    return [k, nums];
  }
  L.normalize = normalize;

  /* Switch the language without saving the choice (used by the tests and the preview). */
  L.use = function (c) {
    var col = CODES.indexOf(c);
    if (col < 0) col = 0;
    L.code = CODES[col];
    L.exact = {}; L.pattern = {};
    if (col === 0) return;
    LINES.forEach(function (line) {
      if (!line || line[0] === '#') return;
      var p = line.split('¦');
      if (p.length <= col || !p[col]) return;
      var en = unescape(p[0]), tr = unescape(p[col]);
      L.exact[en] = tr;
      var a = normalize(en), b = normalize(tr);
      if (a[1].length && a[1].length === b[1].length) L.pattern[a[0]] = b[0];
    });
  };
  L.lines = function () { return LINES; };
  L.load = function () { L.use((Store.readText('language.txt', 'en') || 'en').trim()); };
  L.isChosen = function () { return Store.exists('language.txt'); };
  L.setLanguage = function (c) {
    L.use(c);
    Store.writeText('language.txt', L.code);
    L.listeners.slice().forEach(function (fn) { fn(); });
  };
  L.onChange = function (fn) { L.listeners.push(fn); };

  /* Translate a text (unknown texts stay English). */
  L.t = function (s) {
    if (!s || L.code === 'en') return s;
    if (Object.prototype.hasOwnProperty.call(L.exact, s)) return L.exact[s];
    var n = normalize(s);
    if (n[1].length && Object.prototype.hasOwnProperty.call(L.pattern, n[0])) {
      var i = 0, pat = L.pattern[n[0]], out = '';
      for (var j = 0; j < pat.length; j++) out += pat[j] === SLOT ? (n[1][i++] || '') : pat[j];
      return out;
    }
    return s;
  };
  /* Translate a format string ({0}, {1} …), then fill in the values. */
  L.f = function (fmt) {
    var args = Array.prototype.slice.call(arguments, 1);
    return L.t(fmt).replace(/\{(\d+)\}/g, function (m, i) { return args[+i] !== undefined ? String(args[+i]) : m; });
  };

  if (node && typeof module !== 'undefined') module.exports = L; else root.Lang = L;
})(typeof self !== 'undefined' ? self : this);
