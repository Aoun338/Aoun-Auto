// Service worker de l'appli client Aoun Auto : affiche les notifications du garage (promos, offres).
// Le serveur envoie { titre, texte, url } chiffré ; le navigateur le déchiffre avant de nous le donner.

// Sans réseau : une page simple au lieu de l'erreur du navigateur. Rien d'autre n'est gardé (prix et créneaux doivent être à jour).
const CACHE = "aoun-hors-ligne-1";
const HORS_LIGNE = "/hors-ligne.html";

self.addEventListener("install", (event) => {
  self.skipWaiting();
  // Un échec ici ne doit pas empêcher les notifications de marcher.
  event.waitUntil(caches.open(CACHE).then((c) => c.addAll([HORS_LIGNE, "/logo/aoun-auto-logo-fond-sombre.svg"])).catch(() => {}));
});
self.addEventListener("activate", (event) => event.waitUntil((async () => {
  const anciens = (await caches.keys()).filter((c) => c.startsWith("aoun-hors-ligne-") && c !== CACHE);
  await Promise.all(anciens.map((c) => caches.delete(c)));
  await self.clients.claim();
})()));

self.addEventListener("fetch", (event) => {
  const { request } = event;
  if (request.mode === "navigate") {
    event.respondWith(fetch(request).catch(async () => (await caches.match(HORS_LIGNE)) ?? Response.error()));
  } else if (request.destination === "image" && new URL(request.url).pathname === "/logo/aoun-auto-logo-fond-sombre.svg") {
    event.respondWith(fetch(request).catch(async () => (await caches.match(request)) ?? Response.error()));
  }
});

self.addEventListener("push", (event) => {
  let donnees = {};
  try {
    donnees = event.data ? event.data.json() : {};
  } catch {
    donnees = { texte: event.data ? event.data.text() : "" };
  }
  const titre = donnees.titre || "Aoun Auto";
  event.waitUntil(self.registration.showNotification(titre, {
    body: donnees.texte || "",
    icon: "/logo/aoun-auto-icone-pleine-192.png",
    badge: "/logo/aoun-auto-icone-pleine-192.png",
    lang: "fr",
    data: { url: typeof donnees.url === "string" && donnees.url.startsWith("/") ? donnees.url : "/" },
  }));
});

self.addEventListener("notificationclick", (event) => {
  event.notification.close();
  const url = new URL(event.notification.data?.url || "/", self.location.origin).href;
  event.waitUntil((async () => {
    const fenetres = await self.clients.matchAll({ type: "window", includeUncontrolled: true });
    for (const fenetre of fenetres) {
      if (fenetre.url.startsWith(self.location.origin) && "focus" in fenetre) {
        await fenetre.navigate(url);
        return fenetre.focus();
      }
    }
    return self.clients.openWindow(url);
  })());
});
