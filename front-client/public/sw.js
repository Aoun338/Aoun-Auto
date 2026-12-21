// Service worker de l'appli client Aoun Auto : affiche les notifications du garage (promos, offres).
// Le serveur envoie { titre, texte, url } chiffré ; le navigateur le déchiffre avant de nous le donner.

self.addEventListener("install", () => self.skipWaiting());
self.addEventListener("activate", (event) => event.waitUntil(self.clients.claim()));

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
