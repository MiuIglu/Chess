/* Service worker: keeps every file of the app in the cache, so the installed app works without internet.
   Change VERSION when files change - the old cache is then replaced. (Not used from file://.) */
var VERSION = 'chess-offline-v3';
var FILES = [
  './', 'index.html', 'manifest.json', 'css/style.css',
  'js/data/lang-data.js', 'js/data/openings-data.js', 'js/data/worker-src.js', 'js/data/font-data.js',
  'js/rules.js', 'js/storage.js', 'js/lang.js', 'js/trainer.js', 'js/openings.js', 'js/games.js', 'js/training.js',
  'js/judge.js', 'js/analysis.js', 'js/theme.js', 'js/gfx.js', 'js/sounds.js', 'js/ui.js', 'js/dialogs.js',
  'js/welcome.js', 'js/learn.js', 'js/app.js', 'js/engine.js', 'js/engine-worker.js',
  'engine/stockfish-19-lite-single.js', 'engine/stockfish-19-lite-single.wasm',
  'icons/icon-32.png', 'icons/icon-180.png', 'icons/icon-192.png', 'icons/icon-512.png', 'icons/icon-maskable-512.png'
];

self.addEventListener('install', function (e) {
  e.waitUntil(caches.open(VERSION).then(function (c) { return c.addAll(FILES); }).then(function () { return self.skipWaiting(); }));
});
self.addEventListener('activate', function (e) {
  e.waitUntil(caches.keys().then(function (keys) {
    return Promise.all(keys.filter(function (k) { return k !== VERSION; }).map(function (k) { return caches.delete(k); }));
  }).then(function () { return self.clients.claim(); }));
});
/* Cache first (works offline); anything new is fetched and cached. */
self.addEventListener('fetch', function (e) {
  if (e.request.method !== 'GET') return;
  e.respondWith(caches.match(e.request, { ignoreSearch: true }).then(function (hit) {
    return hit || fetch(e.request).then(function (res) {
      if (res.ok && new URL(e.request.url).origin === location.origin) {
        var copy = res.clone();
        caches.open(VERSION).then(function (c) { c.put(e.request, copy); });
      }
      return res;
    });
  }));
});
