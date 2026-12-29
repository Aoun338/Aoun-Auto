"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { jeton } from "@/lib/api";
import { lienConnexion } from "@/lib/navigation";
import { signalerAppareil } from "@/lib/appareil";
import { oublierReponses } from "@/lib/use-api";
import { enregistrerServiceWorker } from "@/lib/notifications";

interface EtatSession {
  pret: boolean;
  nom: string;
  client: boolean;
  connecter: (valeur: string) => void;
  deconnecter: () => void;
}

const Contexte = createContext<EtatSession | null>(null);

interface Charge { name?: string; role?: string | string[]; exp?: number }

function lire(valeur: string | null): Charge | null {
  if (!valeur) return null;
  try {
    const partie = valeur.split(".")[1].replace(/-/g, "+").replace(/_/g, "/");
    const texte = decodeURIComponent(
      Array.from(atob(partie), (c) => `%${c.charCodeAt(0).toString(16).padStart(2, "0")}`).join(""),
    );
    const charge = JSON.parse(texte) as Charge;
    if (charge.exp && charge.exp * 1000 < Date.now()) return null;
    return charge;
  } catch {
    return null;
  }
}

export function Session({ children }: { children: React.ReactNode }) {
  const [charge, setCharge] = useState<Charge | null>(null);
  const [pret, setPret] = useState(false);

  useEffect(() => {
    // Le jeton n'existe que dans le navigateur : on le lit après le premier rendu.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setCharge(lire(jeton.lire()));
    setPret(true);
    // Service worker : notifications du garage et appli installable.
    void enregistrerServiceWorker();
  }, []);

  const estClient = charge?.role ? ([] as string[]).concat(charge.role).includes("client") : false;
  useEffect(() => {
    // Une visite notée par ouverture de l'appli (pas à chaque page).
    if (!estClient || window.sessionStorage.getItem("aa_visite")) return;
    window.sessionStorage.setItem("aa_visite", "1");
    void signalerAppareil();
  }, [estClient]);

  const connecter = useCallback((valeur: string) => {
    jeton.ecrire(valeur);
    oublierReponses();
    setCharge(lire(valeur));
  }, []);
  const deconnecter = useCallback(() => {
    jeton.effacer();
    oublierReponses();
    setCharge(null);
  }, []);

  const valeur = useMemo<EtatSession>(() => {
    const roles = charge?.role ? ([] as string[]).concat(charge.role) : [];
    return { pret, nom: charge?.name ?? "", client: roles.includes("client"), connecter, deconnecter };
  }, [charge, pret, connecter, deconnecter]);

  return <Contexte.Provider value={valeur}>{children}</Contexte.Provider>;
}

export function useSession() {
  const valeur = useContext(Contexte);
  if (!valeur) throw new Error("useSession hors de <Session>");
  return valeur;
}

/** Page réservée au client connecté : renvoie vers la connexion sinon, puis le ramène ici. */
export function useClient() {
  const session = useSession();
  const router = useRouter();
  useEffect(() => {
    if (session.pret && !session.client) router.replace(lienConnexion(window.location.pathname + window.location.search));
  }, [session.pret, session.client, router]);
  return session;
}
