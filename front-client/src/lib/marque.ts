import type { Garage, Identite } from "./types";

/** Identité par défaut quand l'API ne répond pas : aucun nom ni logo d'un autre garage. */
const neutre: Identite = { aounAuto: false, initiales: "G", couleurs: null, images: {} };

export interface Marque {
  nom: string;
  identite: Identite;
}

/** Nom et identité du garage, lus par le serveur Next.js avant d'envoyer la page (relus au plus toutes les 30 secondes). */
export async function lireMarque(): Promise<Marque> {
  const api = process.env.API_URL ?? "http://localhost:5280";
  try {
    const r = await fetch(`${api}/api/garage`, { next: { revalidate: 30 }, signal: AbortSignal.timeout(3000) });
    if (!r.ok) throw new Error(`API : ${r.status}`);
    const garage = (await r.json()) as Garage;
    return { nom: garage.nom, identite: garage.identite ?? neutre };
  } catch {
    return { nom: "Votre garage", identite: neutre };
  }
}

/** Variables CSS lues par globals.css ; sans réglage, les couleurs de départ restent. */
export function styleMarque(identite: Identite): Record<string, string> {
  const c = identite.couleurs;
  if (!c?.action) return {};
  return {
    "--marque": c.action, "--marque-foncee": c.actionFonce!, "--marque-texte": c.actionTexte!, "--marque-claire": c.actionClair!,
  };
}
