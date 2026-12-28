"use client";

import { createContext, useContext } from "react";
import type { Marque } from "@/lib/marque";
import { cn } from "@/lib/utils";

const Contexte = createContext<Marque | null>(null);

export function FournisseurMarque({ marque, children }: { marque: Marque; children: React.ReactNode }) {
  return <Contexte.Provider value={marque}>{children}</Contexte.Provider>;
}

export function useMarque(): Marque {
  const marque = useContext(Contexte);
  if (!marque) throw new Error("useMarque : FournisseurMarque manque dans la mise en page.");
  return marque;
}

const departs = {
  sombre: "/logo/aoun-auto-logo-fond-sombre.svg",
  carte: "/logo/aoun-auto-logo-blanc.svg",
  clair: "/logo/aoun-auto-logo-fond-clair.svg",
} as const;

/** Logo du garage. Sans logo envoyé par l'admin, un autre garage qu'Aoun Auto voit son nom écrit. */
export function Logo({ fond = "sombre", className }: { fond?: keyof typeof departs; className?: string }) {
  const { nom, identite } = useMarque();
  const src = identite.images[fond === "clair" ? "logo-clair" : "logo"] ?? (identite.aounAuto ? departs[fond] : null);
  if (!src) return <span className={cn("titre flex max-w-[70%] items-center truncate text-xl font-bold", className, "w-auto")}>{nom}</span>;
  // eslint-disable-next-line @next/next/no-img-element -- logo léger, sans optimisation
  return <img src={src} alt={nom} className={cn("max-w-[220px] object-contain object-left", className)} />;
}

/** Photo d'un emplacement : celle du garage, sinon la photo d'illustration fournie avec l'appli. */
export function usePhoto(emplacement: "client-accueil" | "client-reservation", depart: string) {
  const url = useMarque().identite.images[emplacement];
  return { src: url ?? depart, propre: Boolean(url) };
}
