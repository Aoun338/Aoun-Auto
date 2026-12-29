"use client";

import { useState } from "react";
import Image from "next/image";
import Link from "next/link";
import { ChevronRight, LogOut } from "lucide-react";
import { Feuille } from "@/components/feuille";
import { IconeWhatsApp } from "@/components/icones";
import { InstallerAppli } from "@/components/installer-appli";
import { useSession } from "@/components/session";
import { formatNumero } from "@/lib/format";
import type { Garage, Profil } from "@/lib/types";
import { lienWhatsApp, useApi } from "@/lib/use-api";
import { cn } from "@/lib/utils";

const ligne = "flex min-h-14 w-full items-center gap-3 border-b border-ligne text-left text-[15px] font-medium last:border-0";

/** En-tête des écrans du client connecté : logo, et son compte derrière l'initiale. */
export function EnTeteClient({ className }: { className?: string }) {
  const session = useSession();
  const [ouvert, setOuvert] = useState(false);
  return (
    <header className={cn("flex items-center justify-between px-5 pb-3 pt-[max(12px,env(safe-area-inset-top))]", className)}>
      <Link href="/" aria-label="Aoun Auto, accueil" className="flex min-h-11 items-center">
        <Image src="/logo/aoun-auto-logo-fond-sombre.svg" alt="" width={117} height={36} priority unoptimized className="h-9 w-auto" />
      </Link>
      <button type="button" onClick={() => setOuvert(true)} aria-label="Mon compte" aria-haspopup="dialog"
        className="grid size-11 place-items-center rounded-full border border-creme/30 bg-nuit/50 font-semibold backdrop-blur-md active:bg-nuit">
        {(session.nom || "?").charAt(0).toUpperCase()}
      </button>
      <Feuille ouverte={ouvert} surFermeture={() => setOuvert(false)} titre="Mon compte"><Compte /></Feuille>
    </header>
  );
}

function Compte() {
  const session = useSession();
  const profil = useApi<Profil>("/api/client/profil", session.client);
  const garage = useApi<Garage>("/api/garage");
  const whatsapp = lienWhatsApp(garage.donnees?.telephone);
  return (
    <>
      <div className="flex items-center gap-3.5 pb-4">
        <span aria-hidden="true" className="titre grid size-14 place-items-center rounded-full bg-rouge text-xl font-bold">{(session.nom || "?").charAt(0).toUpperCase()}</span>
        <div className="min-w-0">
          <p className="titre truncate text-lg font-semibold">{session.nom || "Client Aoun Auto"}</p>
          <p className="min-h-5 text-sm text-gris">{profil.donnees && formatNumero(profil.donnees.telephone)}</p>
        </div>
      </div>
      <InstallerAppli />
      <div className="mt-3">
        {whatsapp && <a href={whatsapp} target="_blank" rel="noopener noreferrer" className={ligne}><IconeWhatsApp /> <span className="flex-1">Écrire au garage sur WhatsApp</span><ChevronRight className="size-4 text-gris" aria-hidden="true" /></a>}
        <Link href="/credits" className={ligne}><span className="flex-1">Crédits photos</span><ChevronRight className="size-4 text-gris" aria-hidden="true" /></Link>
        <button type="button" onClick={session.deconnecter} className={cn(ligne, "text-rouge-clair")}><LogOut className="size-5" aria-hidden="true" /> Se déconnecter</button>
      </div>
    </>
  );
}
