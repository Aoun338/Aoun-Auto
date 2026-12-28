"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";
import { useSession } from "@/components/session";
import { useGarage } from "@/lib/use-api";

/**
 * Adresse du QR code affiché au garage. Client déjà connecté sur ce téléphone : sa carte fidélité
 * (la visite de l'appareil est notée à l'ouverture). Sinon : numéro, code WhatsApp, prénom et anniversaire.
 */
export default function Arrivee() {
  const session = useSession();
  const router = useRouter();
  const { actif, lu } = useGarage();
  const avecOffres = actif("offres");

  useEffect(() => {
    if (!session.pret || !lu) return;
    router.replace(session.client ? (avecOffres ? "/fidelite" : "/") : "/connexion?depuis=qr");
  }, [session.pret, session.client, lu, avecOffres, router]);

  return (
    <main className="grid min-h-dvh place-items-center px-5" aria-busy="true">
      <p className="text-sm text-gris">Ouverture de votre espace…</p>
    </main>
  );
}
