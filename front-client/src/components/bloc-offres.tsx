"use client";

import { useState } from "react";
import { Alerte } from "@/components/communs";
import { api, ErreurApi } from "@/lib/api";
import { useApi } from "@/lib/use-api";
import type { Profil } from "@/lib/types";

/** Accord du client pour recevoir les promos : il peut le donner ou le retirer à tout moment. */
export function BlocOffres() {
  const { donnees: profil, recharger } = useApi<Profil>("/api/client/profil");
  const [envoi, setEnvoi] = useState(false);
  const [erreur, setErreur] = useState<string | null>(null);

  if (!profil) return null;

  async function changer(accepteOffres: boolean) {
    setErreur(null);
    setEnvoi(true);
    try {
      await api("/api/client/profil", { methode: "PUT", corps: { dateNaissance: null, accepteOffres } });
      recharger();
    } catch (e) {
      setErreur(e instanceof ErreurApi ? e.message : "Votre choix n'a pas pu être enregistré.");
    } finally {
      setEnvoi(false);
    }
  }

  return (
    <div className="rounded-[20px] border border-ligne bg-carte p-4">
      <label className="flex min-h-11 items-center gap-3 text-sm">
        <input type="checkbox" className="size-5 shrink-0 accent-[#c8102e]" checked={profil.accepteOffres} disabled={envoi}
          onChange={(e) => changer(e.target.checked)} />
        Je veux recevoir les promos du garage (notification ou WhatsApp).
      </label>
      {erreur && <div className="mt-3"><Alerte>{erreur}</Alerte></div>}
    </div>
  );
}
