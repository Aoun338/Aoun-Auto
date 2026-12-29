"use client";

import { useCallback, useEffect, useState } from "react";
import { api, ErreurApi } from "./api";

/**
 * Dernières réponses gardées en mémoire : en changeant d'écran, l'ancien contenu s'affiche tout de suite, puis se met à jour.
 * Rien n'est écrit sur le téléphone ; tout est oublié quand la personne connectée change.
 */
const gardees = new Map<string, unknown>();
let generation = 0;
export function oublierReponses() {
  gardees.clear();
  generation++;
}

/** Lit une route de l'API quand `actif` est vrai (par exemple une fois le client connecté). */
export function useApi<T>(chemin: string | null, actif = true) {
  const [donnees, setDonnees] = useState<T | null>(() => (chemin && actif ? (gardees.get(chemin) as T) ?? null : null));
  const [erreur, setErreur] = useState<string | null>(null);
  const [version, setVersion] = useState(0);

  useEffect(() => {
    if (!chemin || !actif) return;
    let annule = false;
    const lecture = generation;
    // eslint-disable-next-line react-hooks/set-state-in-effect
    if (gardees.has(chemin)) setDonnees(gardees.get(chemin) as T);
    api<T>(chemin)
      .then((d) => { if (lecture === generation) gardees.set(chemin, d); if (!annule) { setDonnees(d); setErreur(null); } })
      .catch((e) => { if (!annule) setErreur(e instanceof ErreurApi ? e.message : "Une erreur est survenue."); });
    return () => { annule = true; };
  }, [chemin, actif, version]);

  const recharger = useCallback(() => setVersion((v) => v + 1), []);
  return { donnees, erreur, chargement: donnees === null && erreur === null, recharger };
}

/** Relit les données toutes les 30 s et au retour sur l'appli, seulement quand l'écran est visible. */
export function useSuivreEnDirect(recharger: () => void, actif: boolean) {
  useEffect(() => {
    if (!actif) return;
    const relire = () => { if (!document.hidden) recharger(); };
    const minuterie = window.setInterval(relire, 30_000);
    document.addEventListener("visibilitychange", relire);
    return () => {
      window.clearInterval(minuterie);
      document.removeEventListener("visibilitychange", relire);
    };
  }, [recharger, actif]);
}

export const lienWhatsApp = (telephone: string | null | undefined) =>
  telephone ? `https://wa.me/${telephone.replace(/\D/g, "")}` : undefined;
