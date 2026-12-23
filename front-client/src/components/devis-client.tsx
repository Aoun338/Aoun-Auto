"use client";

import { useState } from "react";
import { Check, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Alerte, BarreAction, Bloc, Page } from "@/components/communs";
import { IconeWhatsApp } from "@/components/icones";
import { api, ErreurApi } from "@/lib/api";
import { jourLong, montant, quantiteDevis } from "@/lib/format";
import { lienWhatsApp, useApi } from "@/lib/use-api";
import type { Devis } from "@/lib/types";

/** Le client lit son devis et répond d'un appui, sans se connecter : la clé du lien suffit. */
export function DevisClient({ jeton }: { jeton: string }) {
  const chemin = `/api/devis-client/${encodeURIComponent(jeton)}`;
  const lecture = useApi<Devis>(chemin);
  const [repondu, setRepondu] = useState<Devis | null>(null);
  const [refus, setRefus] = useState(false);
  const [motif, setMotif] = useState("");
  const [envoi, setEnvoi] = useState(false);
  const [erreur, setErreur] = useState<string | null>(null);
  const devis = repondu ?? lecture.donnees;

  async function repondre(accepte: boolean) {
    if (envoi) return;
    setEnvoi(true);
    setErreur(null);
    try {
      setRepondu(await api<Devis>(`${chemin}/reponse`, { methode: "POST", corps: { accepte, motif: accepte ? null : motif.trim() || null } }));
      setRefus(false);
      window.scrollTo({ top: 0 });
    } catch (e) {
      setErreur(e instanceof ErreurApi ? e.message : "Une erreur est survenue, réessayez.");
    } finally {
      setEnvoi(false);
    }
  }

  if (!devis) {
    return (
      <Page className="px-5 pt-8">
        <h1 className="titre mb-5 text-[28px] font-bold">Votre devis</h1>
        {lecture.erreur ? <Alerte>{lecture.erreur}</Alerte> : <Bloc className="h-72" />}
      </Page>
    );
  }

  const attend = devis.statut === "Envoye" && !devis.expire;
  const contact = lienWhatsApp(devis.telephoneGarage ?? undefined);

  return (
    <Page className="px-5 pt-8">
      <p className="surtitre">{devis.garage} · devis n° {devis.numero}</p>
      <h1 className="titre mt-1 text-[28px] font-bold leading-tight">{devis.modele ?? devis.immatriculation}</h1>
      {devis.modele && <p className="mt-1 text-sm text-gris">{devis.immatriculation}</p>}

      <div aria-live="polite" className="mt-5 empty:hidden">
        {devis.statut === "Accepte" && (
          <div className="flex gap-3 rounded-[20px] border border-ligne bg-carte p-4">
            <span className="grid size-8 shrink-0 place-items-center rounded-full bg-creme text-[#141517]"><Check className="size-4" strokeWidth={3} aria-hidden="true" /></span>
            <div>
              <p className="font-semibold">Merci, votre accord est enregistré</p>
              <p className="mt-0.5 text-sm text-gris">Le garage peut commencer les travaux. Vous recevrez un message quand la voiture sera prête.</p>
            </div>
          </div>
        )}
        {devis.statut === "Refuse" && (
          <div className="flex gap-3 rounded-[20px] border border-ligne bg-carte p-4">
            <span className="grid size-8 shrink-0 place-items-center rounded-full border border-ligne-2"><X className="size-4" strokeWidth={3} aria-hidden="true" /></span>
            <div>
              <p className="font-semibold">Vous avez refusé ce devis</p>
              <p className="mt-0.5 text-sm text-gris">Aucun de ces travaux ne sera fait. Le garage est prévenu.</p>
            </div>
          </div>
        )}
        {devis.expire && <Alerte>Ce devis n&apos;est plus valable. Écrivez au garage pour en recevoir un nouveau.</Alerte>}
      </div>

      <section className="mt-5 rounded-[20px] border border-ligne bg-carte p-5">
        <h2 className="surtitre">Ce que nous avons constaté</h2>
        <p className="mt-2 whitespace-pre-line text-[15px] leading-relaxed">{devis.diagnostic}</p>
      </section>

      <section className="mt-3 rounded-[20px] border border-ligne bg-carte p-5">
        <h2 className="surtitre">Travaux proposés</h2>
        <ul className="mt-2 divide-y divide-ligne">
          {devis.lignes.map((l) => (
            <li key={l.id} className="flex items-start justify-between gap-4 py-3">
              <div className="min-w-0">
                <p className="font-medium">{l.libelle}</p>
                <p className="mt-0.5 text-[13px] text-gris">{quantiteDevis(l)}</p>
              </div>
              <p className="shrink-0 font-semibold tabular-nums">{montant(l.total)}</p>
            </li>
          ))}
        </ul>
        <div className="mt-2 flex items-baseline justify-between border-t border-ligne-2 pt-4">
          <span className="font-semibold">Total</span>
          <span className="titre text-[26px] font-bold tabular-nums">{montant(devis.total)}</span>
        </div>
        {attend && <p className="mt-2 text-[13px] text-gris">Valable jusqu&apos;au {jourLong(`${devis.valableJusquau}T12:00:00Z`)}. Paiement en espèces au garage, quand la voiture est prête.</p>}
      </section>

      {contact && (
        <Button asChild variant="contour" className="mt-4 w-full">
          <a href={contact} target="_blank" rel="noopener noreferrer"><IconeWhatsApp /> Une question ? Écrire au garage</a>
        </Button>
      )}

      {refus && attend && (
        <section className="mt-4 rounded-[20px] border border-ligne bg-carte p-5">
          <label htmlFor="motif" className="font-semibold">Pourquoi refusez-vous ? <span className="font-normal text-gris">(facultatif)</span></label>
          <textarea id="motif" value={motif} onChange={(e) => setMotif(e.target.value)} maxLength={300} rows={3} autoFocus
            className="mt-3 w-full rounded-2xl border border-ligne-2 bg-nuit p-3 text-base text-creme" />
        </section>
      )}
      {erreur && <div className="mt-4"><Alerte>{erreur}</Alerte></div>}

      {attend && (
        <BarreAction>
          {refus ? (
            <>
              <Button variant="contour" className="flex-1 px-3" disabled={envoi} onClick={() => setRefus(false)}>Revenir</Button>
              <Button className="flex-1 px-3" disabled={envoi} onClick={() => repondre(false)}>Confirmer le refus</Button>
            </>
          ) : (
            <>
              <Button variant="contour" className="px-5" disabled={envoi} onClick={() => setRefus(true)}>Refuser</Button>
              <Button className="flex-1 px-3" disabled={envoi} onClick={() => repondre(true)}>{envoi ? "Envoi…" : "J'accepte le devis"}</Button>
            </>
          )}
        </BarreAction>
      )}
    </Page>
  );
}
