const CACHE = 'recre-rider-3d-v1';
const CORE = ['./', './index.html', './game.js', './questions.js', './vendor/three-bundle.min.js', './manifest.json', './icons/icon-192.png', './icons/icon-512.png', './icons/icon-maskable-512.png'];
self.addEventListener('install', e => { e.waitUntil(caches.open(CACHE).then(c => c.addAll(CORE)).then(() => self.skipWaiting())); });
self.addEventListener('activate', e => { e.waitUntil(caches.keys().then(ks => Promise.all(ks.filter(k => k !== CACHE).map(k => caches.delete(k)))).then(() => self.clients.claim())); });
self.addEventListener('fetch', e => {
  const req = e.request;
  if (req.method !== 'GET') return;
  if (new URL(req.url).pathname.includes('/unity-test/')) return; // page de test Unity : jamais mise en cache par ce jeu
  const put = res => { if (res && (res.ok || res.type === 'opaque')) { const c = res.clone(); caches.open(CACHE).then(k => k.put(req, c)); } return res; };
  // page et code du jeu : réseau d'abord (mises à jour), cache si hors ligne
  const fresh = req.mode === 'navigate' || /\/(index\.html|game\.js|questions\.js)?$/.test(new URL(req.url).pathname) || req.url.endsWith('.js') && !req.url.includes('/vendor/');
  if (fresh) { e.respondWith(fetch(req).then(put).catch(() => caches.match(req).then(r => r || caches.match('./index.html')))); return; }
  e.respondWith(caches.match(req).then(hit => hit || fetch(req).then(put)));
});
