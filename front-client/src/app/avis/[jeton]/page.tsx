"use client";

import { use, useState } from "react";
import { ExternalLink, Star } from "lucide-react";
import { Alerte, Bloc, Page } from "@/components/communs";
import { Button } from "@/components/ui/button";
import { api, ErreurApi } from "@/lib/api";
import { jourLong } from "@/lib/format";
import type { AvisClient } from "@/lib/types";
import { useApi } from "@/lib/use-api";
import { cn } from "@/lib/utils";

const NOTES = ["Très déçu", "Déçu", "Moyen", "Bien", "Très bien"];
const COMMENTAIRE_MAXIMUM = 1000;

/** Page ouverte par le lien reçu le lendemain de la visite : aucune connexion demandée. */
export default function DonnerAvis({ params }: { params: Promise<{ jeton: string }> }) {
  const { jeton } = use(params);
  const chemin = `/api/avis/${encodeURIComponent(jeton)}`;
  const lu = useApi<AvisClient>(chemin);
  const [envoye, setEnvoye] = useState<AvisClient | null>(null);
  const [modifie, setModifie] = useState(false);
  const avis = envoye ?? lu.donnees;

  return (
    <Page className="px-5 pb-10 pt-8">
      {/* eslint-disable-next-line @next/next/no-img-element */}
      <img src="/logo/aoun-auto-logo-fond-sombre.svg" alt="Aoun Auto" className="h-9 w-auto" />
      {lu.erreur && <div className="mt-8"><Alerte>{lu.erreur}</Alerte></div>}
      {lu.chargement && <Bloc className="mt-8 h-72" />}
      {avis && (avis.note === null || modifie) && (avis.modifiable
        ? <Formulaire avis={avis} chemin={chemin} fini={(a) => { setEnvoye(a); setModifie(false); }} />
        : <p className="mt-8 text-gris-2">Ce lien a expiré. Merci pour votre visite, et à bientôt chez {avis.garage}.</p>)}
      {avis && avis.note !== null && !modifie && <Merci avis={avis} modifier={() => setModifie(true)} />}
    </Page>
  );
}

function Formulaire({ avis, chemin, fini }: { avis: AvisClient; chemin: string; fini: (a: AvisClient) => void }) {
  const [note, setNote] = useState(avis.note ?? 0);
  const [commentaire, setCommentaire] = useState(avis.commentaire ?? "");
  const [envoi, setEnvoi] = useState(false);
  const [erreur, setErreur] = useState<string | null>(null);

  async function envoyer(e: React.FormEvent) {
    e.preventDefault();
    if (note === 0) {
      setErreur("Choisissez une note de 1 à 5 étoiles.");
      return;
    }
    setEnvoi(true);
    setErreur(null);
    try {
      fini(await api<AvisClient>(chemin, { methode: "PUT", corps: { note, commentaire } }));
    } catch (x) {
      setErreur(x instanceof ErreurApi ? x.message : "Une erreur est survenue, réessayez.");
      setEnvoi(false);
    }
  }

  return (
    <form onSubmit={envoyer} className="mt-8">
      <h1 className="titre text-[28px] font-bold leading-tight">
        {avis.prenom ? `${avis.prenom}, comment` : "Comment"} s&apos;est passée votre visite ?
      </h1>
      <p className="mt-2 text-sm text-gris">{avis.voiture ? `${avis.voiture}, ` : ""}{jourLong(avis.visiteLe)}, chez {avis.garage}</p>

      <fieldset className="mt-7">
        <legend className="sr-only">Votre note</legend>
        <div className="flex justify-between">
          {NOTES.map((nom, i) => (
            <label key={nom} className="grid size-14 cursor-pointer place-items-center rounded-2xl has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-rouge-clair">
              <input type="radio" name="note" value={i + 1} checked={note === i + 1} onChange={() => { setNote(i + 1); setErreur(null); }} className="sr-only" />
              <span className="sr-only">{i + 1} sur 5, {nom}</span>
              <Star aria-hidden="true" strokeWidth={1.5} className={cn("size-11 transition-colors", i < note ? "fill-[#f5b301] text-[#f5b301]" : "text-gris")} />
            </label>
          ))}
        </div>
        <p className="mt-2 h-6 text-center font-semibold" aria-hidden="true">{note > 0 ? NOTES[note - 1] : ""}</p>
      </fieldset>

      <label htmlFor="commentaire" className="mt-5 block text-sm font-semibold">Un mot pour le garage <span className="font-normal text-gris">(facultatif)</span></label>
      <textarea id="commentaire" value={commentaire} onChange={(e) => setCommentaire(e.target.value)} maxLength={COMMENTAIRE_MAXIMUM} rows={4}
        placeholder="Ce qui vous a plu, ce qu'on peut améliorer"
        className="mt-2 w-full rounded-2xl border border-ligne-2 bg-carte p-4 text-base text-creme placeholder:text-gris" />

      {erreur && <div className="mt-4"><Alerte>{erreur}</Alerte></div>}
      <Button type="submit" className="mt-5 w-full" disabled={envoi}>{envoi ? "Envoi…" : "Envoyer ma note"}</Button>
    </form>
  );
}

/** Le lien Google est le même pour toutes les notes : Google interdit de ne le proposer qu'aux clients contents. */
function Merci({ avis, modifier }: { avis: AvisClient; modifier: () => void }) {
  return (
    <section className="mt-8" aria-live="polite">
      <h1 className="titre text-[28px] font-bold leading-tight">Merci{avis.prenom ? ` ${avis.prenom}` : ""} !</h1>
      <p className="mt-2 text-gris-2">Votre note de {avis.note} sur 5 est bien arrivée au garage.</p>
      {avis.lienGoogle && (
        <div className="mt-6 rounded-[20px] border border-ligne bg-carte p-5">
          <p className="titre text-lg font-semibold">Partager votre avis sur Google</p>
          <p className="mt-1 text-sm text-gris">Il aide les autres conducteurs à choisir leur garage.</p>
          <Button asChild variant="clair" className="mt-4 w-full">
            <a href={avis.lienGoogle} target="_blank" rel="noopener noreferrer">Donner mon avis sur Google <ExternalLink className="size-4" aria-hidden="true" /></a>
          </Button>
        </div>
      )}
      {avis.modifiable && <Button variant="fantome" size="moyen" className="mt-4 w-full" onClick={modifier}>Modifier ma note</Button>}
    </section>
  );
}
