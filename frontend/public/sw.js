// Service worker minimal : l'application (HTML, JS, CSS) reste ouvrable sans réseau.
// Les données de l'API ne sont jamais mises en cache ici : l'appli terrain garde sa propre copie locale (voir offline.ts).
const CACHE = 'gmao-sav-v1';

self.addEventListener('install', e => {
  e.waitUntil(caches.open(CACHE).then(c => c.addAll(['/GMAO-sav/', '/GMAO-sav/logo.png'])));
  self.skipWaiting();
});

self.addEventListener('activate', e => {
  e.waitUntil(caches.keys().then(ks => Promise.all(ks.filter(k => k !== CACHE).map(k => caches.delete(k)))));
  self.clients.claim();
});

self.addEventListener('fetch', e => {
  const req = e.request;
  const url = new URL(req.url);
  if (req.method !== 'GET' || url.origin !== location.origin || url.pathname.startsWith('/api/')) return;
  // Réseau d'abord ; si coupé, on sert la copie gardée (pages : l'appli à une seule page "/")
  e.respondWith(
    fetch(req)
      .then(r => { const copie = r.clone(); caches.open(CACHE).then(c => c.put(req, copie)); return r; })
      .catch(() => caches.match(req).then(r => r || (req.mode === 'navigate' ? caches.match('/GMAO-sav/') : Response.error())))
  );
});
