"use client";

import { useCallback, useEffect, useState } from "react";
import { api, ErreurApi } from "./api";

/** Lit une route de l'API quand `actif` est vrai (par exemple une fois le client connecté). */
export function useApi<T>(chemin: string | null, actif = true) {
  const [donnees, setDonnees] = useState<T | null>(null);
  const [erreur, setErreur] = useState<string | null>(null);
  const [version, setVersion] = useState(0);

  useEffect(() => {
    if (!chemin || !actif) return;
    let annule = false;
    api<T>(chemin)
      .then((d) => { if (!annule) { setDonnees(d); setErreur(null); } })
      .catch((e) => { if (!annule) setErreur(e instanceof ErreurApi ? e.message : "Une erreur est survenue."); });
    return () => { annule = true; };
  }, [chemin, actif, version]);

  const recharger = useCallback(() => setVersion((v) => v + 1), []);
  return { donnees, erreur, chargement: donnees === null && erreur === null, recharger };
}

export const lienWhatsApp = (telephone: string | null | undefined) =>
  telephone ? `https://wa.me/${telephone.replace(/\D/g, "")}` : undefined;
