"use client";

import Image from "next/image";
import Link from "next/link";
import { motion } from "framer-motion";
import { CalendarClock, Check } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Alerte, Bloc, MentionPhoto, NavBas, Page } from "@/components/communs";
import { EnTeteClient } from "@/components/en-tete-client";
import { IconeWhatsApp } from "@/components/icones";
import { useClient } from "@/components/session";
import { etapes, rangEtape } from "@/components/suivi-etapes";
import { heure, jourLong, majuscule, montant, photo } from "@/lib/format";
import { lienWhatsApp, useApi, useSuivreEnDirect } from "@/lib/use-api";
import { cn } from "@/lib/utils";
import type { AccueilClient, Garage, Reservation, VehiculeClient } from "@/lib/types";

export default function Suivi() {
  const session = useClient();
  const accueil = useApi<AccueilClient>("/api/client/accueil", session.client);
  const vehicules = useApi<VehiculeClient[]>("/api/client/vehicules", session.client);
  const garage = useApi<Garage>("/api/garage");
  const rdv = useApi<Reservation[]>("/api/client/reservations", session.client);
  useSuivreEnDirect(accueil.recharger, session.client);
  const whatsapp = lienWhatsApp(garage.donnees?.telephone);
  const prochain = rdv.donnees?.filter((r) => new Date(r.fin) > new Date()).sort((a, b) => a.debut.localeCompare(b.debut))[0];
  const voiture = accueil.donnees?.enCours[0];
  const vehicule = vehicules.donnees?.find((v) => v.immatriculation === voiture?.immatriculation);
  const src = photo(vehicule?.photo, 960) ?? "/img/vehicules/vw-golf-8-960.webp";
  const rang = voiture ? rangEtape(voiture.etape) : -1;

  return (
    <Page>
      <section className="relative h-[290px] overflow-hidden">
        <Image src={src} alt="" fill priority sizes="448px" className="object-cover" />
        <div className="absolute inset-0 bg-[linear-gradient(180deg,rgba(11,12,14,.6)_0%,rgba(11,12,14,.05)_35%,#0b0c0e_100%)]" />
        <EnTeteClient className="absolute inset-x-0 top-0" />
        <MentionPhoto className="absolute right-5 top-[calc(64px+env(safe-area-inset-top))]" />
        <div className="absolute inset-x-5 bottom-4">
          {voiture ? (
            <span className="inline-flex items-center gap-2 rounded-full bg-rouge/20 px-3 py-1 text-xs font-semibold text-rose">
              <motion.i className="size-2 rounded-full bg-rouge" animate={{ opacity: [1, .3, 1] }} transition={{ repeat: Infinity, duration: 1.6 }} />
              Au garage
            </span>
          ) : null}
          <h1 className="titre mt-3 text-[30px] font-bold leading-tight">{voiture ? (vehicule?.modele ?? voiture.immatriculation) : "Ma voiture"}</h1>
          {voiture && <p className="mt-1 text-sm text-[#c9c7c2]">{voiture.immatriculation}</p>}
        </div>
      </section>

      <div className="px-5 pt-2">
        {accueil.erreur && <Alerte>{accueil.erreur}</Alerte>}
        {accueil.chargement && <Bloc className="h-64" />}
        {accueil.donnees && !voiture && (
          <div className="rounded-[20px] border border-ligne bg-carte p-5">
            <p className="titre text-lg font-semibold">Aucune voiture au garage</p>
            <p className="mt-1 text-sm text-gris">Quand le garage reçoit votre voiture, vous suivez ici chaque étape, jusqu&apos;au moment de la récupérer.</p>
            {prochain ? (
              <div className="mt-4 flex items-center gap-3.5 border-t border-ligne pt-4">
                <CalendarClock className="size-7 shrink-0 text-rouge-clair" strokeWidth={1.6} aria-hidden="true" />
                <div>
                  <p className="font-semibold">{prochain.service}</p>
                  <p className="text-[13px] text-gris">{majuscule(jourLong(prochain.debut))} à {heure(prochain.debut)} · {prochain.statut === "Valide" ? "confirmé" : "en attente du garage"}</p>
                </div>
              </div>
            ) : <Button asChild className="mt-4 w-full"><Link href="/reserver">Réserver un créneau</Link></Button>}
          </div>
        )}
        {voiture && (
          <>
            <div className="flex gap-2.5">
              <div className="flex-1 rounded-[18px] border border-ligne bg-carte p-3.5">
                <p className="surtitre">Fin prévue</p>
                <p className="titre mt-1.5 text-[26px] font-bold">{heure(voiture.finPrevueLe)}</p>
              </div>
              <div className="flex-1 rounded-[18px] border border-ligne bg-carte p-3.5">
                <p className="surtitre">Paiement</p>
                <p className="titre mt-1.5 text-lg font-semibold leading-tight">{voiture.montant != null ? montant(voiture.montant) : "Espèces"}</p>
                <p className="text-[13px] text-gris">{voiture.montant != null ? "en espèces au garage" : "à la récupération"}</p>
              </div>
            </div>

            <h2 className="titre mb-4 mt-6 text-xl font-bold">Étapes</h2>
            <ol className="relative flex flex-col gap-5">
              {etapes.map((e, i) => {
                const fait = i < rang;
                const actuel = i === rang;
                return (
                  <motion.li key={e.cle} initial={{ opacity: 0, x: -8 }} animate={{ opacity: 1, x: 0 }} transition={{ delay: i * .08 }}
                    className="relative flex gap-3.5" aria-current={actuel ? "step" : undefined}>
                    {i < etapes.length - 1 && (
                      <span aria-hidden="true" className={cn("absolute left-[13px] top-7 h-[calc(100%-8px)] w-0.5", fait ? "bg-creme" : actuel ? "bg-rouge" : "bg-[#2c2e33]")} />
                    )}
                    <span className={cn("z-10 grid size-7 shrink-0 place-items-center rounded-full text-[13px] font-bold",
                      fait ? "bg-creme text-[#141517]" : actuel ? "bg-rouge text-white shadow-[0_0_0_6px_rgba(200,16,46,.18)]" : "border-2 border-[#2c2e33] bg-carte text-gris")}>
                      {fait ? <Check className="size-3.5" strokeWidth={3} /> : i + 1}
                    </span>
                    <div>
                      <p className={cn("font-semibold", !fait && !actuel && "text-[#c9c7c2]")}>{e.nom}</p>
                      <p className={cn("mt-0.5 text-[13px]", actuel ? "text-rose" : "text-gris")}>{actuel ? "En ce moment" : e.detail}</p>
                    </div>
                  </motion.li>
                );
              })}
            </ol>
          </>
        )}
        {whatsapp && (
          <Button asChild variant="contour" className="mt-7 w-full">
            <a href={whatsapp} target="_blank" rel="noopener"><IconeWhatsApp /> Une question ? Écrire au garage</a>
          </Button>
        )}
      </div>
      <NavBas />
    </Page>
  );
}
