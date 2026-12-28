"use client";

import { useState } from "react";
import Image from "next/image";
import { Check } from "lucide-react";
import { useMarque, usePhoto } from "@/components/marque";
import { cn } from "@/lib/utils";

/** Photo de fond de la réservation. Pour la remplacer, déposer une autre image au même chemin (voir docs/reservation-premium.md). */
export const FOND_RESERVATION = "/img/reservation/fond-studio.webp";
/** Photo d'en-tête sur téléphone : le studio d'Aoun Auto, avec son logo au mur, donc jamais montrée par un autre garage. */
export const FOND_MOBILE = "/img/reservation/fond-mobile.webp";
const FOND_AUTRE_GARAGE = "/img/vehicules/bmw-serie-3-960.webp";

/**
 * Fond immersif : photo recouverte d'un dégradé noir pour la lisibilité, halo rouge discret.
 * Si la photo ne charge pas, le dégradé seul reste (aucun trou, aucun texte illisible).
 */
export function FondReservation() {
  const fond = usePhoto("client-reservation", FOND_RESERVATION);
  const [photoOk, setPhotoOk] = useState(true);
  return (
    <div aria-hidden="true" className="pointer-events-none fixed inset-0 z-0 overflow-hidden bg-noir">
      {photoOk && (
        // Sur téléphone, l'en-tête photo (EnTetePhoto) remplace ce fond : « sizes » n'y charge qu'une vignette minuscule.
        <Image src={fond.src} unoptimized={fond.propre} alt="" fill priority sizes="(min-width: 1024px) 100vw, 16px" quality={70} onError={() => setPhotoOk(false)}
          className="hidden object-cover lg:block lg:object-[70%_50%]" />
      )}
      {/* Lisibilité : sur téléphone noir en bas (formulaire) ; sur ordinateur noir à gauche (texte), voiture visible à droite. */}
      <div className="absolute inset-0 bg-[linear-gradient(180deg,rgba(8,8,8,.55)_0%,rgba(8,8,8,.35)_28%,rgba(8,8,8,.88)_62%,#080808_100%)] lg:hidden" />
      <div className="absolute inset-0 hidden bg-[linear-gradient(90deg,rgba(8,8,8,.9)_0%,rgba(8,8,8,.62)_42%,rgba(8,8,8,.12)_78%,rgba(8,8,8,.3)_100%)] lg:block" />
      <div className="absolute inset-0 hidden bg-[linear-gradient(180deg,rgba(8,8,8,.45)_0%,transparent_22%,transparent_70%,#080808_100%)] lg:block" />
      <div className="absolute -top-40 left-1/2 h-80 w-[120%] -translate-x-1/2 rounded-[50%] bg-[radial-gradient(closest-side,color-mix(in_srgb,var(--color-rouge-vif)_22%,transparent),transparent)]" />
      <div className="absolute inset-x-[8%] top-0 h-16 bg-[radial-gradient(50%_100%_at_50%_0%,color-mix(in_srgb,var(--color-rouge-vif)_28%,transparent),transparent)]" />
      <div className="absolute inset-x-0 bottom-0 h-px bg-[linear-gradient(90deg,transparent,color-mix(in_srgb,var(--color-rouge-vif)_45%,transparent),transparent)]" />
    </div>
  );
}

/** En-tête photo du téléphone : grande image du studio qui se fond dans le noir sous le titre. */
export function EnTetePhoto() {
  const { identite } = useMarque();
  const fond = usePhoto("client-reservation", identite.aounAuto ? FOND_MOBILE : FOND_AUTRE_GARAGE);
  const [photoOk, setPhotoOk] = useState(true);
  if (!photoOk) return null;
  return (
    <div aria-hidden="true" className="pointer-events-none absolute inset-x-0 top-[64px] h-[300px] overflow-hidden lg:hidden">
      <Image src={fond.src} unoptimized={fond.propre} alt="" fill priority sizes="(max-width: 1023px) 100vw, 16px" quality={75} onError={() => setPhotoOk(false)}
        className="object-cover object-[72%_35%]" />
      <div className="absolute inset-0 bg-[linear-gradient(180deg,#080808_0%,rgba(8,8,8,0)_14%,rgba(8,8,8,.2)_55%,#080808_100%)]" />
      {!fond.propre && <span className="absolute right-3 top-3 rounded-full bg-noir/60 px-2 py-0.5 text-[10px] text-[#e6e6e6]">Photo d&apos;illustration</span>}
    </div>
  );
}

export const NOMS_ETAPES = ["Prestation", "Véhicule", "Date et heure", "Coordonnées", "Confirmation"] as const;

/** Indicateur d'étapes : une étape déjà faite se rouvre d'un clic. */
export function Etapes({ etape, onAller }: { etape: number; onAller: (e: number) => void }) {
  return (
    <nav aria-label="Étapes de la réservation">
      <ol className="flex items-center">
        {NOMS_ETAPES.map((nom, i) => {
          const n = i + 1;
          const actif = n === etape;
          const fait = n < etape;
          const cliquable = n < etape;
          return (
            <li key={nom} className={cn("flex items-center", i < NOMS_ETAPES.length - 1 && "flex-1")}>
              <button type="button" disabled={!cliquable} onClick={() => onAller(n)} aria-current={actif ? "step" : undefined}
                aria-label={`Étape ${n} : ${nom}${fait ? " (faite)" : ""}`}
                className="group flex min-h-11 items-center gap-2.5 rounded-full pr-1 disabled:cursor-default">
                <span className={cn("grid size-9 shrink-0 place-items-center rounded-full text-sm font-semibold transition-colors",
                  actif ? "bg-rouge-vif text-sur-rouge shadow-[0_0_24px_color-mix(in_srgb,var(--color-rouge-vif)_55%,transparent)]"
                    : fait ? "bg-white text-noir" : "border border-white/20 bg-noir/60 text-metal",
                  cliquable && "group-hover:ring-2 group-hover:ring-white/30")}>
                  {fait ? <Check className="size-4" strokeWidth={3} aria-hidden="true" /> : n}
                </span>
                <span className={cn("hidden whitespace-nowrap text-[13px] font-medium xl:inline", actif ? "text-white" : "text-metal")}>{nom}</span>
              </button>
              {i < NOMS_ETAPES.length - 1 && (
                <span aria-hidden="true" className="mx-2 h-px flex-1 bg-white/15">
                  <span className={cn("block h-full bg-white/80 transition-[width] duration-500", n < etape ? "w-full" : "w-0")} />
                </span>
              )}
            </li>
          );
        })}
      </ol>
    </nav>
  );
}

export function Champ({ label, erreur, aide, id, children, className }: {
  label: string; erreur?: string; aide?: React.ReactNode; id: string; children: React.ReactNode; className?: string;
}) {
  return (
    <div className={cn("flex flex-col gap-1.5", className)}>
      <label htmlFor={id} className="text-[13px] font-medium text-[#d6d6d6]">{label}</label>
      {children}
      {erreur ? <p id={`${id}-erreur`} className="text-[13px] text-[#ff7b82]">{erreur}</p>
        : aide ? <p id={`${id}-aide`} className="text-xs text-metal">{aide}</p> : null}
    </div>
  );
}

/** Attributs d'accessibilité d'un champ selon son erreur. */
export const etatChamp = (id: string, erreur?: string, aide?: boolean) => ({
  id,
  "aria-invalid": erreur ? (true as const) : undefined,
  "aria-describedby": erreur ? `${id}-erreur` : aide ? `${id}-aide` : undefined,
});

export function Interrupteur({ actif, onChange, label, id }: { actif: boolean; onChange: (v: boolean) => void; label: string; id: string }) {
  return (
    <button type="button" role="switch" id={id} aria-checked={actif} onClick={() => onChange(!actif)}
      className="flex min-h-11 w-full items-center justify-between gap-4 text-left text-[15px]">
      <span>{label}</span>
      <span className={cn("relative h-7 w-12 shrink-0 rounded-full transition-colors", actif ? "bg-rouge-vif" : "bg-white/15")}>
        <span className={cn("absolute top-1 size-5 rounded-full bg-white shadow transition-[left]", actif ? "left-6" : "left-1")} />
      </span>
    </button>
  );
}

export function Chargement({ className }: { className?: string }) {
  return <div className={cn("animate-pulse rounded-[18px] bg-white/[.06]", className)} aria-hidden="true" />;
}

export function MessageErreur({ children, action }: { children: React.ReactNode; action?: React.ReactNode }) {
  return (
    <div role="alert" className="flex flex-wrap items-center gap-3 rounded-2xl border border-[#e50914]/40 bg-[#e50914]/10 px-4 py-3 text-sm text-[#ffc2c6]">
      <span className="min-w-0 flex-1">{children}</span>
      {action}
    </div>
  );
}
