/* Sound effects, synthesized (no sound files in the app). Port of src/Sounds.cs, played with Web Audio. */
(function (root) {
  'use strict';
  var RATE = 22050, ctx = null, buffers = {};

  function addTone(s, start, length, freq, vol) {
    var a = Math.floor(start * RATE), n = Math.floor(length * RATE);
    for (var i = 0; i < n && a + i < s.length; i++) {
      var t = i / RATE, env = Math.min(1, i / (RATE * 0.005)) * Math.exp(-t * 9);
      var v = Math.sin(2 * Math.PI * freq * t) + 0.3 * Math.sin(2 * Math.PI * freq * 2 * t);
      s[a + i] += v * env * vol;
    }
  }
  /* A bright two-note chime (B5, E6). */
  function checkSamples() {
    var s = new Float32Array(Math.floor(RATE * 0.42));
    addTone(s, 0, 0.2, 988, 0.5);
    addTone(s, 0.11, 0.3, 1319, 0.45);
    return s;
  }
  /* A short wooden "clack": noise burst + low knock. */
  function captureSamples() {
    var n = Math.floor(RATE * 0.16), s = new Float32Array(n), lp = 0, seed = 5;
    function rnd() { seed = (seed * 16807) % 2147483647; return seed / 2147483647; }
    for (var i = 0; i < n; i++) {
      var t = i / RATE;
      lp += (rnd() * 2 - 1 - lp) * 0.35;
      var click = lp * Math.exp(-t * 60) * 0.9;
      var knock = Math.sin(2 * Math.PI * 190 * t) * Math.exp(-t * 28) * 0.7 + Math.sin(2 * Math.PI * 420 * t) * Math.exp(-t * 45) * 0.3;
      s[i] = click + knock;
    }
    return s;
  }
  function context() {
    if (!ctx) {
      var AC = root.AudioContext || root.webkitAudioContext;
      if (!AC) return null;
      ctx = new AC();
    }
    if (ctx.state === 'suspended') ctx.resume();
    return ctx;
  }
  function play(name) {
    var c = context();
    if (!c) return;
    if (!buffers[name]) {
      var s = name === 'check' ? checkSamples() : captureSamples(), b = c.createBuffer(1, s.length, RATE), d = b.getChannelData(0);
      for (var i = 0; i < s.length; i++) d[i] = Math.max(-1, Math.min(1, s[i] * 0.8)) * 0.9;
      buffers[name] = b;
    }
    var src = c.createBufferSource();
    src.buffer = buffers[name];
    src.connect(c.destination);
    src.start();
  }
  /* Phones only allow sound after the first touch. */
  function unlock() { context(); root.removeEventListener('pointerdown', unlock, true); }
  if (root.addEventListener) root.addEventListener('pointerdown', unlock, true);

  root.Sounds = {
    check: function () { if (Theme.soundCheck) play('check'); },
    capture: function () { if (Theme.soundCapture) play('capture'); },
    previewCheck: function () { play('check'); },
    previewCapture: function () { play('capture'); }
  };
})(typeof self !== 'undefined' ? self : this);
