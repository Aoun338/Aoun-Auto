// Notifications du navigateur (Web Push) : les promos du garage arrivent sur le téléphone, gratuitement.
// Sur iPhone, Apple ne les permet qu'une fois l'appli ajoutée à l'écran d'accueil (iOS 16.4 et plus).

import { api } from "./api";
import { estInstallee, estIos, identifiantAppareil } from "./appareil";

export type EtatNotifications = "chargement" | "non-supporte" | "ios-a-installer" | "refuse" | "actif" | "possible";

const supporte = () =>
  typeof window !== "undefined" && "serviceWorker" in navigator && "PushManager" in window && "Notification" in window;

export async function enregistrerServiceWorker(): Promise<ServiceWorkerRegistration | null> {
  if (typeof window === "undefined" || !("serviceWorker" in navigator)) return null;
  try {
    return await navigator.serviceWorker.register("/sw.js", { scope: "/" });
  } catch {
    return null;
  }
}

export async function etatNotifications(): Promise<EtatNotifications> {
  if (!supporte()) return estIos() && !estInstallee() ? "ios-a-installer" : "non-supporte";
  if (Notification.permission === "denied") return "refuse";
  const enregistrement = await navigator.serviceWorker.getRegistration("/");
  const abonnement = await enregistrement?.pushManager.getSubscription();
  return abonnement && Notification.permission === "granted" ? "actif" : "possible";
}

function versOctets(base64Url: string): Uint8Array<ArrayBuffer> {
  const b64 = (base64Url + "=".repeat((4 - (base64Url.length % 4)) % 4)).replace(/-/g, "+").replace(/_/g, "/");
  const texte = atob(b64);
  const octets = new Uint8Array(new ArrayBuffer(texte.length));
  for (let i = 0; i < texte.length; i++) octets[i] = texte.charCodeAt(i);
  return octets;
}

/** À appeler depuis un appui sur un bouton : Safari refuse la demande sinon. */
export async function activerNotifications(): Promise<EtatNotifications> {
  if (!supporte()) return etatNotifications();
  const permission = await Notification.requestPermission();
  if (permission !== "granted") return permission === "denied" ? "refuse" : "possible";
  const enregistrement = (await enregistrerServiceWorker()) ?? (await navigator.serviceWorker.ready);
  await navigator.serviceWorker.ready;
  const { clePublique } = await api<{ clePublique: string }>("/api/notifications/cle");
  let abonnement = await enregistrement.pushManager.getSubscription();
  if (!abonnement) {
    abonnement = await enregistrement.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: versOctets(clePublique) });
  }
  const json = abonnement.toJSON();
  await api("/api/client/notifications", {
    methode: "POST",
    corps: { endpoint: json.endpoint, keys: json.keys, identifiantAppareil: identifiantAppareil() },
  });
  return "actif";
}

export async function desactiverNotifications(): Promise<EtatNotifications> {
  const enregistrement = await navigator.serviceWorker.getRegistration("/");
  const abonnement = await enregistrement?.pushManager.getSubscription();
  if (abonnement) {
    await api("/api/client/notifications/retrait", { methode: "POST", corps: { endpoint: abonnement.endpoint } });
    await abonnement.unsubscribe();
  }
  return "possible";
}
