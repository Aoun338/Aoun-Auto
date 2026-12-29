"use client";

import { useState, useSyncExternalStore } from "react";
import Image from "next/image";
import Link from "next/link";
import { useParams } from "next/navigation";
import { ArrowRight, Clock } from "lucide-react";
import { Alerte, BarreAction, Bloc, BoutonRetour, MentionPhoto, Page } from "@/components/communs";
import { BoutonAide } from "@/components/bouton-aide";
import { EtapesPrestation } from "@/components/etapes-prestation";
import { Button } from "@/components/ui/button";
import { duree, photo } from "@/lib/format";
import { lienWhatsApp, useApi } from "@/lib/use-api";
import { cn } from "@/lib/utils";
import type { CatalogueReservation, Garage } from "@/lib/types";

const sansAbonnement = () => () => {};

/** Fiche publique d'une prestation : contenu, durée et étapes du travail. Aucune connexion demandée. */
export default function FichePrestation() {
  const { cle } = useParams<{ cle: string }>();
  const catalogue = useApi<CatalogueReservation>("/api/prestations");
  const garage = useApi<Garage>("/api/garage");
  // Ouverte depuis la réservation (/prestations/cle?de=reserver) : la flèche y ramène.
  const depuisReservation = useSyncExternalStore(sansAbonnement, () => window.location.search.includes("de=reserver"), () => false);
  const [choix, setChoix] = useState<number | null>(null);

  const prestation = catalogue.donnees?.prestations.find((p) => p.cle === cle);
  const formule = prestation?.formules.find((f) => f.serviceId === choix) ?? prestation?.formules[0];
  const etapes = formule?.etapes ?? prestation?.etapes ?? [];
  const autres = catalogue.donnees?.prestations.filter((p) => p.cle !== cle) ?? [];
  const whatsapp = lienWhatsApp(garage.donnees?.telephone);

  return (
    <Page>
      <section className="relative h-[270px] overflow-hidden">
        {prestation && <Image src={photo(prestation.photo, 960)!} alt="" fill priority sizes="(max-width: 448px) 100vw, 448px" className="object-cover" />}
        <div className="absolute inset-0 bg-[linear-gradient(180deg,rgba(11,12,14,.45)_0%,rgba(11,12,14,.1)_40%,#0b0c0e_100%)]" />
        <div className="absolute inset-x-5 top-[max(12px,env(safe-area-inset-top))] flex items-center justify-between">
          <BoutonRetour href={depuisReservation ? "/reserver" : "/#services"} label={depuisReservation ? "Retour à la réservation" : "Retour aux prestations"} />
          <BoutonAide />
        </div>
        {prestation && <MentionPhoto className="absolute right-5 top-[calc(68px+env(safe-area-inset-top))]" />}
      </section>

      <div className="relative -mt-16 px-5">
        {catalogue.erreur && <Alerte>{catalogue.erreur}</Alerte>}
        {catalogue.chargement && <><Bloc className="h-20" /><Bloc className="mt-4 h-72" /></>}
        {catalogue.donnees && !prestation && (
          <><h1 className="titre text-2xl font-bold">Prestation introuvable</h1><p className="mt-2 text-sm text-gris">Choisissez une prestation dans la liste ci-dessous.</p></>
        )}

        {prestation && (
          <>
            <h1 className="titre text-[32px] font-bold leading-tight">{prestation.nom}</h1>
            <p className="mt-2 leading-relaxed text-gris-2">{prestation.description}</p>

            {prestation.formules.length > 1 && (
              <div className="mt-5 flex flex-col gap-2" role="radiogroup" aria-label="Formule">
                {prestation.formules.map((f) => {
                  const actif = f.serviceId === formule?.serviceId;
                  return (
                    <button key={f.serviceId} type="button" role="radio" aria-checked={actif} onClick={() => setChoix(f.serviceId)}
                      className={cn("flex min-h-14 items-center justify-between gap-3 rounded-2xl border px-4 py-2.5 text-left text-[15px] font-semibold",
                        actif ? "border-rouge bg-rouge/10" : "border-ligne bg-carte hover:border-ligne-2")}>
                      {f.nom}
                      <span className="shrink-0 text-xs font-medium text-gris">{f.dureeConnue ? duree(f.dureeMinutes) : ""}</span>
                    </button>
                  );
                })}
              </div>
            )}

            <p className="mt-4 flex items-center gap-2 text-sm text-gris">
              <Clock className="size-4" aria-hidden="true" />
              {!formule ? "Pas encore réservable en ligne : demandez-nous sur WhatsApp."
                : `${formule.dureeConnue ? duree(formule.dureeMinutes) : "Durée à confirmer"} · ${formule.statutPrix === "SurDevis" ? "Sur devis" : "Prix selon votre véhicule"}`}
            </p>

            {etapes.length > 0 && (
              <section className="mt-7 rounded-[20px] border border-ligne bg-carte p-5" aria-labelledby="titre-etapes">
                <h2 id="titre-etapes" className="titre mb-5 text-xl font-bold">Comment on travaille</h2>
                <EtapesPrestation etapes={etapes} />
              </section>
            )}
          </>
        )}

        {autres.length > 0 && (
          <nav aria-label="Autres prestations" className="mt-7">
            <h2 className="titre mb-3 text-lg font-bold">Autres prestations</h2>
            <ul className="flex flex-wrap gap-2">
              {autres.map((p) => (
                <li key={p.cle}>
                  <Link href={`/prestations/${p.cle}`} className="flex min-h-11 items-center rounded-full border border-ligne px-4 text-[13px] font-semibold hover:border-ligne-2">{p.nom}</Link>
                </li>
              ))}
            </ul>
          </nav>
        )}
        <p className="mt-6 text-[11px] text-[#74777d]">Photos d&apos;illustration · <Link href="/credits" className="underline">crédits</Link></p>
      </div>

      {prestation && (prestation.reservable || whatsapp) && (
        <BarreAction>
          <Button asChild className="flex-1">
            {prestation.reservable
              ? <Link href={`/reserver?prestation=${prestation.cle}${formule ? `&formule=${formule.serviceId}` : ""}`}>Réserver <ArrowRight className="size-[18px]" aria-hidden="true" /></Link>
              : <a href={whatsapp} target="_blank" rel="noopener noreferrer">Demander sur WhatsApp</a>}
          </Button>
        </BarreAction>
      )}
    </Page>
  );
}
