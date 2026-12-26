"use client";

import { AccueilClientConnecte } from "@/components/accueil-client";
import { AccueilPublic } from "@/components/accueil-public";
import { useSession } from "@/components/session";

/** « / » : page publique pour un visiteur, espace client pour un client connecté sur ce téléphone. */
export function Accueil() {
  const session = useSession();
  return session.pret && session.client ? <AccueilClientConnecte /> : <AccueilPublic attente={!session.pret} />;
}
