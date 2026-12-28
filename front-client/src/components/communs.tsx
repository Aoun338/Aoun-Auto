"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { motion } from "framer-motion";
import { CalendarDays, Car, ChevronLeft, Gift, Home } from "lucide-react";
import { lienWhatsApp, useGarage } from "@/lib/use-api";
import { cn } from "@/lib/utils";

const liens: { href: string; nom: string; Icone: typeof Home; module?: "rendez-vous" | "offres" }[] = [
  { href: "/", nom: "Accueil", Icone: Home },
  { href: "/reserver", nom: "Réserver", Icone: CalendarDays, module: "rendez-vous" },
  { href: "/suivi", nom: "Ma voiture", Icone: Car },
  { href: "/fidelite", nom: "Fidélité", Icone: Gift, module: "offres" },
];

export function NavBas() {
  const chemin = usePathname();
  const { actif: moduleActif } = useGarage();
  const visibles = liens.filter((l) => !l.module || moduleActif(l.module));
  return (
    <nav aria-label="Navigation principale"
      className="fixed inset-x-0 bottom-0 z-30 border-t border-[#222428] bg-nuit/95 pb-[max(14px,env(safe-area-inset-bottom))] pt-2 backdrop-blur">
      <ul className="mx-auto grid max-w-md" style={{ gridTemplateColumns: `repeat(${visibles.length}, minmax(0, 1fr))` }}>
        {visibles.map(({ href, nom, Icone }) => {
          const actif = href === "/" ? chemin === "/" : chemin.startsWith(href);
          return (
            <li key={href}>
              <Link href={href} aria-current={actif ? "page" : undefined}
                className={cn("flex min-h-12 flex-col items-center justify-center gap-1 text-[11px] font-medium",
                  actif ? "text-creme" : "text-gris hover:text-gris-2")}>
                <Icone className="size-[22px]" strokeWidth={1.7} aria-hidden="true" />
                {nom}
              </Link>
            </li>
          );
        })}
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
    <div className="fixed inset-x-0 bottom-0 z-30 border-t border-[#222428] bg-nuit/95 pb-[max(20px,env(safe-area-inset-bottom))] pt-3.5 backdrop-blur">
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
  return <main className={cn("mx-auto min-h-dvh max-w-md pb-32", className)}>{children}</main>;
}

/** Page d'un module que ce garage n'utilise pas (lien gardé en favori, par exemple). */
export function ModuleEteint({ titre, children }: { titre: string; children: React.ReactNode }) {
  const { garage } = useGarage();
  const whatsapp = lienWhatsApp(garage?.telephone);
  return (
    <Page className="px-5 pt-4">
      <BoutonRetour href="/" label="Retour à l'accueil" />
      <h1 className="titre mt-6 text-[30px] font-bold leading-tight">{titre}</h1>
      <p className="mt-3 text-[15px] text-gris">{children}</p>
      {whatsapp && <a href={whatsapp} target="_blank" rel="noopener noreferrer" className="mt-5 inline-flex min-h-11 items-center font-semibold text-rouge-clair underline underline-offset-4">Écrire au garage sur WhatsApp</a>}
      <NavBas />
    </Page>
  );
}
