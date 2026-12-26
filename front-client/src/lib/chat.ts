// Chat du site : le jeton de la discussion reste dans ce navigateur, l'API n'en garde que l'empreinte.

import { api, ErreurApi, jeton as session } from "./api";
import { dimensionsReduites, type MessageChat } from "./chat-outils";

export const ASSISTANT = { nom: "Aya", garage: "Aoun Auto" };
export const ACCUEIL = "Marhbe bik ! M3ak Aya, l'assistante d'Aoun Auto. Kifech najem n3awnek ?";

const CLE = "aa_chat";

export type Raccourci = "Prix" | "Adresse" | "Rdv" | "Devis";
export interface Discussion { jeton: string | null; suivre: boolean; joignable: boolean; messages: MessageChat[] }
export interface Coordonnees { nom?: string; telephone?: string; voiture?: string; besoin?: string }
export interface Souvenir { jeton: string; connecte: boolean; vus: number }

export const souvenir = {
  lire(): Souvenir | null {
    try {
      const lu = JSON.parse(window.localStorage.getItem(CLE) ?? "null") as Partial<Souvenir> | null;
      return typeof lu?.jeton === "string" ? { jeton: lu.jeton, connecte: lu.connecte === true, vus: lu.vus ?? 0 } : null;
    } catch {
      return null;
    }
  },
  ecrire: (valeur: Souvenir) => window.localStorage.setItem(CLE, JSON.stringify(valeur)),
  effacer: () => window.localStorage.removeItem(CLE),
};

const entetes = (jeton: string | null): Record<string, string> => (jeton ? { "X-Discussion": jeton } : {});

export const lireDiscussion = (jeton: string) => api<Discussion>("/api/site/chat", { entetes: entetes(jeton) });

export const envoyerMessage = (jeton: string | null, corps: { texte: string } | { raccourci: Raccourci }) =>
  api<Discussion>("/api/site/chat/messages", { methode: "POST", corps, entetes: entetes(jeton) });

export const envoyerCoordonnees = (jeton: string | null, corps: Coordonnees) =>
  api<Discussion>("/api/site/chat/coordonnees", { methode: "POST", corps, entetes: entetes(jeton) });

export async function envoyerPhoto(jeton: string | null, fichier: File) {
  const formulaire = new FormData();
  formulaire.append("photo", await reduire(fichier), "photo.jpg");
  return api<Discussion>("/api/site/chat/photos", { methode: "POST", formulaire, entetes: entetes(jeton) });
}

/** Une balise img ne sait pas envoyer le jeton : la photo est lue puis affichée depuis la mémoire du navigateur. */
export async function lirePhoto(jeton: string, id: string): Promise<string | null> {
  const connexion = session.lire();
  const reponse = await fetch(`/api/site/chat/photos/${id}`, {
    headers: { ...entetes(jeton), ...(connexion ? { Authorization: `Bearer ${connexion}` } : {}) },
  }).catch(() => null);
  return reponse?.ok ? URL.createObjectURL(await reponse.blob()) : null;
}

/** Photo plus légère avant l'envoi ; la position GPS notée par le téléphone disparaît en même temps. */
async function reduire(fichier: File): Promise<Blob> {
  const illisible = new ErreurApi(0, "Cette photo ne peut pas être lue : essayez-en une autre.");
  let image: ImageBitmap;
  try {
    image = await createImageBitmap(fichier, { imageOrientation: "from-image" });
  } catch {
    throw illisible;
  }
  const { largeur, hauteur } = dimensionsReduites(image.width, image.height);
  const toile = document.createElement("canvas");
  toile.width = largeur;
  toile.height = hauteur;
  toile.getContext("2d")?.drawImage(image, 0, 0, largeur, hauteur);
  image.close();
  const resultat = await new Promise<Blob | null>((fini) => toile.toBlob(fini, "image/jpeg", 0.82));
  if (!resultat) throw illisible;
  return resultat;
}
