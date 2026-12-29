"use client";

import { useSyncExternalStore } from "react";
import { MessageCircle } from "lucide-react";
import { messagesNonLus, ouvrirChat } from "@/lib/chat-ouverture";
import { cn } from "@/lib/utils";

export const useNonLus = () => useSyncExternalStore(messagesNonLus.abonner, messagesNonLus.lire, () => 0);

export const libelleAide = (n: number) => (n ? `Aide : ouvrir le chat, ${n} message${n > 1 ? "s" : ""} non lu${n > 1 ? "s" : ""}` : "Aide : ouvrir le chat du garage");

export function PastilleNonLus({ nombre }: { nombre: number }) {
  if (!nombre) return null;
  return <span aria-hidden="true" className="absolute -right-2 -top-1.5 grid h-[18px] min-w-[18px] place-items-center rounded-full bg-rouge-vif px-1 text-[10px] font-bold text-white">{nombre}</span>;
}

/** Accès au chat dans l'en-tête, sur téléphone : le bouton flottant de l'ordinateur y cacherait les boutons de la page. */
export function BoutonAide({ className }: { className?: string }) {
  const nonLus = useNonLus();
  return (
    <button type="button" onClick={ouvrirChat} aria-label={libelleAide(nonLus)}
      className={cn("grid size-11 shrink-0 place-items-center rounded-full border border-white/20 bg-noir/50 text-white backdrop-blur-md active:bg-noir/80 lg:hidden", className)}>
      <span className="relative"><MessageCircle className="size-5" strokeWidth={1.8} aria-hidden="true" /><PastilleNonLus nombre={nonLus} /></span>
    </button>
  );
}
