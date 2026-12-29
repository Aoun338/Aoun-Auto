"use client";

import { useState } from "react";
import { Check, ChevronDown, Search } from "lucide-react";
import { Feuille } from "@/components/feuille";
import { Champ, etatChamp } from "@/components/reservation/decor";
import { simplifier } from "@/lib/reservation";
import { cn } from "@/lib/utils";

/**
 * Choix dans une longue liste, sur téléphone : on touche une ligne au lieu d'écrire (les suggestions de saisie
 * marchent mal sur iPhone). Une valeur absente de la liste s'écrit dans la recherche.
 */
export function ChoixListe({ label, id, valeur, choix, exemple, sous, erreur, ouvert, surOuverture, surChoix }: {
  label: string; id: string; valeur: string; choix: string[]; exemple: string; sous?: string; erreur?: string;
  ouvert: boolean; surOuverture: (ouvert: boolean) => void; surChoix: (valeur: string) => void;
}) {
  return (
    <Champ label={label} id={id} erreur={erreur}>
      <button type="button" {...etatChamp(id, erreur)} aria-haspopup="dialog" aria-label={`${label} : ${valeur || "à choisir"}`} onClick={() => surOuverture(true)}
        className="champ-premium flex items-center gap-2 text-left">
        <span className={cn("min-w-0 flex-1 truncate", !valeur && "text-[#8a8a8a]")}>{valeur || "Choisir"}</span>
        <ChevronDown className="size-4 shrink-0 text-metal" aria-hidden="true" />
      </button>
      <Liste label={label} valeur={valeur} choix={choix} exemple={exemple} sous={sous} ouvert={ouvert} surFermeture={() => surOuverture(false)} surChoix={surChoix} />
    </Champ>
  );
}

function Liste({ label, valeur, choix, exemple, sous, ouvert, surFermeture, surChoix }: {
  label: string; valeur: string; choix: string[]; exemple: string; sous?: string; ouvert: boolean; surFermeture: () => void; surChoix: (v: string) => void;
}) {
  const [recherche, setRecherche] = useState("");
  const cherche = simplifier(recherche);
  const trouves = choix.filter((c) => simplifier(c).includes(cherche));
  const libre = recherche.trim();
  const exact = trouves.some((c) => simplifier(c) === cherche);
  const choisir = (v: string) => { setRecherche(""); surChoix(v); };

  return (
    <Feuille haute ouverte={ouvert} surFermeture={() => { setRecherche(""); surFermeture(); }} titre={sous ? `${label} · ${sous}` : label}
      tete={(
        <form onSubmit={(e) => { e.preventDefault(); if (libre) choisir(exact ? trouves.find((c) => simplifier(c) === cherche)! : libre); }} className="relative">
          <Search className="pointer-events-none absolute left-4 top-1/2 size-[18px] -translate-y-1/2 text-metal" aria-hidden="true" />
          <input type="search" enterKeyHint="done" autoComplete="off" maxLength={60} aria-label={`Chercher ou écrire : ${label.toLowerCase()}`}
            placeholder={choix.length ? "Chercher ou écrire" : `Écrivez le modèle, ex. : ${exemple}`} className="champ-premium !pl-11" value={recherche} onChange={(e) => setRecherche(e.target.value)} />
        </form>
      )}>
      <ul>
        {libre && !exact && (
          <li><button type="button" onClick={() => choisir(libre)} className="flex min-h-[52px] w-full items-center border-b border-white/[.08] text-left font-semibold text-[#ff7b82]">Utiliser « {libre} »</button></li>
        )}
        {trouves.map((c) => (
          <li key={c}>
            <button type="button" onClick={() => choisir(c)} aria-pressed={c === valeur}
              className="flex min-h-[52px] w-full items-center justify-between border-b border-white/[.08] text-left text-base active:bg-white/5">
              {c}{c === valeur && <Check className="size-5 text-[#ff3b45]" aria-hidden="true" />}
            </button>
          </li>
        ))}
      </ul>
      {!libre && choix.length === 0 && <p className="text-sm text-metal">Pas de modèle enregistré pour cette marque : écrivez le vôtre, le garage confirmera la taille et le prix.</p>}
    </Feuille>
  );
}
