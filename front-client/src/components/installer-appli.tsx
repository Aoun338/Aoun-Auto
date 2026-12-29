"use client";

import Image from "next/image";
import { useSyncExternalStore } from "react";
import { Share, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { installation } from "@/lib/installation";

/** Proposer l'icône sur l'écran d'accueil. `masquable` : la carte se ferme et ne revient plus. */
export function InstallerAppli({ masquable = false }: { masquable?: boolean }) {
  const etat = useSyncExternalStore(installation.abonner, installation.etat, () => "aucune" as const);
  const refusee = useSyncExternalStore(installation.abonner, installation.refusee, () => false);
  if (etat === "aucune" || (masquable && refusee)) return null;
  return (
    <section aria-label="Installer l'appli" className="relative rounded-[20px] border border-ligne bg-carte p-4">
      <div className="flex items-center gap-3.5">
        <Image src="/logo/aoun-auto-icone-pleine-192.png" alt="" width={48} height={48} className="size-12 rounded-xl" />
        <div className="min-w-0 flex-1 pr-8">
          <p className="font-semibold leading-snug">Aoun Auto sur votre écran d&apos;accueil</p>
          <p className="mt-0.5 text-[13px] text-gris">{etat === "bouton" ? "Ouvrez l'appli d'un geste, sans passer par le navigateur." : <>Touchez <Share className="inline size-4 align-[-2px]" aria-label="Partager" /> puis « Sur l&apos;écran d&apos;accueil ».</>}</p>
        </div>
      </div>
      {etat === "bouton" && <Button type="button" variant="clair" size="moyen" className="mt-3 w-full" onClick={() => void installation.demander()}>Installer</Button>}
      {masquable && (
        <button type="button" onClick={installation.refuser} aria-label="Ne plus proposer l'installation" className="absolute right-1 top-1 grid size-11 place-items-center text-gris"><X className="size-[18px]" aria-hidden="true" /></button>
      )}
    </section>
  );
}
