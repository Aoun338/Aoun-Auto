// Appareil du client : un identifiant tiré au hasard et gardé dans ce navigateur, pour reconnaître
// le téléphone qui revient (rien d'autre n'est suivi). Le serveur lit le type de téléphone et le navigateur.

import { api } from "./api";

const CLE_APPAREIL = "aa_appareil";
const CLE_TELEPHONE = "aa_telephone";

export function identifiantAppareil(): string {
  let id = window.localStorage.getItem(CLE_APPAREIL);
  if (!id) {
    id = typeof crypto.randomUUID === "function"
      ? crypto.randomUUID()
      : Array.from(crypto.getRandomValues(new Uint8Array(16)), (o) => o.toString(16).padStart(2, "0")).join("");
    window.localStorage.setItem(CLE_APPAREIL, id);
  }
  return id;
}

/** Dernier numéro saisi sur ce téléphone : prérempli au prochain scan. */
export const telephoneMemorise = {
  lire: () => (typeof window === "undefined" ? "" : window.localStorage.getItem(CLE_TELEPHONE) ?? ""),
  ecrire: (valeur: string) => window.localStorage.setItem(CLE_TELEPHONE, valeur),
};

/** Appli ouverte depuis l'écran d'accueil (installée) plutôt que dans un onglet. */
export function estInstallee(): boolean {
  if (typeof window === "undefined") return false;
  const ios = (navigator as Navigator & { standalone?: boolean }).standalone === true;
  return ios || window.matchMedia("(display-mode: standalone)").matches || window.matchMedia("(display-mode: fullscreen)").matches;
}

export function estIos(): boolean {
  if (typeof navigator === "undefined") return false;
  // Les iPad récents se présentent comme un Mac : on les reconnaît à l'écran tactile.
  return /iPhone|iPad|iPod/.test(navigator.userAgent) || (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1);
}

interface IndicesNavigateur { getHighEntropyValues?: (indices: string[]) => Promise<{ model?: string }> }

/** Modèle du téléphone, quand le navigateur accepte de le donner (Chrome sur Android). */
async function modele(): Promise<string | undefined> {
  const indices = (navigator as Navigator & { userAgentData?: IndicesNavigateur }).userAgentData;
  try {
    return (await indices?.getHighEntropyValues?.(["model"]))?.model || undefined;
  } catch {
    return undefined;
  }
}

/** Note la visite de cet appareil sur la fiche du client connecté (sans bloquer l'écran en cas d'échec). */
export async function signalerAppareil(): Promise<void> {
  try {
    await api("/api/client/appareil", {
      methode: "POST",
      corps: { identifiant: identifiantAppareil(), modele: await modele(), installee: estInstallee() },
    });
  } catch {
    /* pas grave : ce sera noté à la prochaine visite */
  }
}
