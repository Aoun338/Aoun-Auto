"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { motion } from "framer-motion";
import { CalendarPlus, Car, ChevronLeft, Gift, Home, MessageCircle, Sparkles, UserRound } from "lucide-react";
import { libelleAide, PastilleNonLus, useNonLus } from "@/components/bouton-aide";
import { ouvrirChat } from "@/lib/chat-ouverture";
import { cn } from "@/lib/utils";

interface Onglet { href: string; nom: string; Icone: typeof Home }
const accueil: Onglet = { href: "/", nom: "Accueil", Icone: Home };
const onglets: Record<"client" | "visiteur", [Onglet, Onglet, Onglet]> = {
  client: [accueil, { href: "/suivi", nom: "Ma voiture", Icone: Car }, { href: "/fidelite", nom: "Fidélité", Icone: Gift }],
  visiteur: [accueil, { href: "/#services", nom: "Services", Icone: Sparkles }, { href: "/connexion", nom: "Compte", Icone: UserRound }],
};
const classeOnglet = "flex min-h-14 w-full cursor-pointer flex-col items-center justify-center gap-1 text-[11px] font-medium transition-transform active:scale-95";

/** Barre du bas, la même pour tous : « Réserver » au milieu, sous le pouce, et le chat du garage dans « Aide ». */
export function NavBas({ visiteur = false, className }: { visiteur?: boolean; className?: string }) {
  const chemin = usePathname();
  const nonLus = useNonLus();
  const [premier, deuxieme, dernier] = onglets[visiteur ? "visiteur" : "client"];
  const lien = ({ href, nom, Icone }: Onglet) => {
    const actif = href === chemin;
    return (
      <li key={href}>
        <Link href={href} aria-current={actif ? "page" : undefined} className={cn(classeOnglet, actif ? "text-creme" : "text-gris")}>
          <Icone className="size-[22px]" strokeWidth={actif ? 2.1 : 1.7} aria-hidden="true" />{nom}
        </Link>
      </li>
    );
  };
  return (
    <nav aria-label="Navigation principale"
      className={cn("fixed inset-x-0 bottom-0 z-30 border-t border-[#222428] bg-nuit/95 pb-[max(6px,env(safe-area-inset-bottom))] pt-1.5 backdrop-blur", className)}>
      <ul className="mx-auto grid max-w-md grid-cols-5">
        {lien(premier)}
        {lien(deuxieme)}
        <li>
          <Link href="/reserver" className={cn(classeOnglet, "font-semibold text-creme")}>
            <span className="-mt-5 grid size-12 place-items-center rounded-full bg-rouge-vif text-white shadow-[0_0_0_5px_#0b0c0e,0_8px_22px_-4px_rgba(229,9,20,.7)]">
              <CalendarPlus className="size-[22px]" strokeWidth={1.9} aria-hidden="true" />
            </span>
            Réserver
          </Link>
        </li>
        {!visiteur && lien(dernier)}
        <li>
          <button type="button" onClick={ouvrirChat} aria-label={libelleAide(nonLus)} className={cn(classeOnglet, "text-gris")}>
            <span className="relative"><MessageCircle className="size-[22px]" strokeWidth={1.7} aria-hidden="true" /><PastilleNonLus nombre={nonLus} /></span>Aide
          </button>
        </li>
        {visiteur && lien(dernier)}
      </ul>
    </nav>
  );
}

export function Progression({ etape, total }: { etape: number; total: number }) {
  return (
    <div className="grid gap-1.5" style={{ gridTemplateColumns: `repeat(${total}, minmax(0, 1fr))` }}
      role="progressbar" aria-valuemin={1} aria-valuemax={total} aria-valuenow={etape} aria-label={`Étape ${etape} sur ${total}`}>
      {Array.from({ length: total }, (_, i) => (
        <span key={i} className="relative h-1 overflow-hidden rounded bg-[#2c2e33]">
          {i < etape && (
            <motion.span layout initial={false} animate={{ width: "100%" }}
              className={cn("absolute inset-y-0 left-0", i === etape - 1 ? "bg-rouge" : "bg-creme")} />
          )}
        </span>
      ))}
    </div>
  );
}

export function BoutonRetour({ onClick, href, label = "Retour" }: { onClick?: () => void; href?: string; label?: string }) {
  const classe = "grid size-11 place-items-center rounded-[14px] bg-carte text-creme hover:bg-ligne";
  const icone = <ChevronLeft className="size-5" strokeWidth={2} aria-hidden="true" />;
  return href ? (
    <Link href={href} aria-label={label} className={classe}>{icone}</Link>
  ) : (
    <button type="button" onClick={onClick} aria-label={label} className={classe}>{icone}</button>
  );
}

export function BarreAction({ children }: { children: React.ReactNode }) {
  return (
    <div className="fixed inset-x-0 bottom-0 z-30 border-t border-[#222428] bg-nuit/95 pb-[max(14px,env(safe-area-inset-bottom))] pt-3 backdrop-blur">
      <div className="mx-auto flex max-w-md items-center gap-3 px-5">{children}</div>
    </div>
  );
}

export function MentionPhoto({ className }: { className?: string }) {
  return <span className={cn("rounded-full bg-nuit/60 px-2 py-0.5 text-[10px] text-[#e6e4e0]", className)}>Photo d&apos;illustration</span>;
}

export function Bloc({ className }: { className?: string }) {
  return <div className={cn("animate-pulse rounded-[20px] bg-carte", className)} aria-hidden="true" />;
}

export function Alerte({ children }: { children: React.ReactNode }) {
  return (
    <p role="alert" className="rounded-2xl border border-[#4a1520] bg-[#2a0910] px-4 py-3 text-sm text-rose">{children}</p>
  );
}

export function Page({ children, className }: { children: React.ReactNode; className?: string }) {
  return <main className={cn("mx-auto min-h-dvh max-w-md pb-28", className)}>{children}</main>;
}
