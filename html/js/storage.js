/* Player data: only in this browser (localStorage), never on a server and never in the repository.
   The texts have the same format as the files of the Windows version (settings.txt, trainer.txt …).
   Without a browser (Node tests) everything is kept in memory. */
(function (root) {
  'use strict';
  var PREFIX = 'chess-offline/';
  var memory = {};
  var ls = null;
  var isNode = typeof process !== 'undefined' && process.versions && process.versions.node && typeof window === 'undefined';
  try { if (!isNode && typeof localStorage !== 'undefined') { localStorage.setItem(PREFIX + 'probe', '1'); ls = localStorage; } } catch (e) { ls = null; }

  function readText(name, dflt) {
    var v = ls ? ls.getItem(PREFIX + name) : (Object.prototype.hasOwnProperty.call(memory, name) ? memory[name] : null);
    return v === null || v === undefined ? (dflt === undefined ? '' : dflt) : v;
  }
  function writeText(name, text) {
    if (ls) { try { ls.setItem(PREFIX + name, text); } catch (e) { /* storage full */ } }
    else memory[name] = String(text);
  }
  function exists(name) { return ls ? ls.getItem(PREFIX + name) !== null : Object.prototype.hasOwnProperty.call(memory, name); }
  function remove(name) { if (ls) ls.removeItem(PREFIX + name); else delete memory[name]; }
  function names(start) {
    var out = [];
    if (ls) {
      for (var i = 0; i < ls.length; i++) {
        var k = ls.key(i);
        if (k && k.indexOf(PREFIX + start) === 0) out.push(k.substring(PREFIX.length));
      }
    } else {
      Object.keys(memory).forEach(function (k) { if (k.indexOf(start) === 0) out.push(k); });
    }
    return out;
  }
  /* "Key: value" lines -> object */
  function readSettings(name) {
    var out = {};
    readText(name).split(/\r?\n/).forEach(function (line) {
      var c = line.indexOf(':');
      if (c > 0) out[line.substring(0, c).trim()] = line.substring(c + 1).trim();
    });
    return out;
  }
  function writeSettings(name, obj) {
    writeText(name, Object.keys(obj).map(function (k) { return k + ': ' + obj[k] + '\r\n'; }).join(''));
  }
  /* Tests: forget everything */
  function clearMemory() { memory = {}; }

  var Storage = { readText: readText, writeText: writeText, exists: exists, remove: remove, names: names,
    readSettings: readSettings, writeSettings: writeSettings, clearMemory: clearMemory };
  if (typeof module !== 'undefined' && module.exports) module.exports = Storage; else root.Store = Storage;
})(typeof self !== 'undefined' ? self : this);
