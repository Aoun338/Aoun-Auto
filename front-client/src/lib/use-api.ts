"use client";

import { useCallback, useEffect, useState } from "react";
import { api, ErreurApi } from "./api";
import type { Garage } from "./types";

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

export const lienWhatsApp = (telephone: string | undefined) =>
  telephone ? `https://wa.me/${telephone.replace(/\D/g, "")}` : undefined;

let garageLu: Promise<Garage> | null = null;

/** Infos du garage, lues une fois par ouverture de l'appli. `actif` : le module est allumé (oui tant qu'on ne sait pas). */
export function useGarage() {
  const [garage, setGarage] = useState<Garage | null>(null);
  const [lu, setLu] = useState(false); // réponse reçue, ou lecture ratée
  useEffect(() => {
    let annule = false;
    garageLu ??= api<Garage>("/api/garage").catch((e) => { garageLu = null; throw e; });
    garageLu.then((g) => { if (!annule) setGarage(g); }).catch(() => { /* les écrans gardent leurs textes par défaut */ })
      .finally(() => { if (!annule) setLu(true); });
    return () => { annule = true; };
  }, []);
  const actif = useCallback((module: "rendez-vous" | "offres") => garage?.modules?.includes(module) ?? true, [garage]);
  return { garage, actif, lu };
}
