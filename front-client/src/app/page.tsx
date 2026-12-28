"use client";

import Image from "next/image";
import Link from "next/link";
import { motion } from "framer-motion";
import { ArrowRight, CalendarClock } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Alerte, Bloc, MentionPhoto, NavBas, Page } from "@/components/communs";
import { IconeWhatsApp } from "@/components/icones";
import { Logo, usePhoto } from "@/components/marque";
import { useClient } from "@/components/session";
import { etapes, rangEtape } from "@/components/suivi-etapes";
import { heure, jourLong, majuscule, photo } from "@/lib/format";
import { lienWhatsApp, useApi, useGarage } from "@/lib/use-api";
import type { AccueilClient, CatalogueReservation, Reservation } from "@/lib/types";

const apparition = { initial: { opacity: 0, y: 14 }, animate: { opacity: 1, y: 0 } };

/** Carte d'une prestation : elle mène à la réservation seulement si le garage prend les rendez-vous en ligne. */
function Prestation({ lien, children }: { lien: boolean; children: React.ReactNode }) {
  const classe = "w-[200px] shrink-0 snap-start overflow-hidden rounded-[18px] border border-ligne bg-carte";
  return lien ? <Link href="/reserver" className={classe}>{children}</Link> : <div className={classe}>{children}</div>;
}

export default function Accueil() {
  const session = useClient();
  const pret = session.client;
  const accueil = useApi<AccueilClient>("/api/client/accueil", pret);
  const rdv = useApi<Reservation[]>("/api/client/reservations", pret);
  const { garage, actif } = useGarage();
  const fond = usePhoto("client-accueil", "/img/vehicules/bmw-serie-3-960.webp");
  const reservation = actif("rendez-vous");
  const catalogue = useApi<CatalogueReservation>("/api/prestations");

  const prenom = accueil.donnees?.nom || session.nom;
  const enCours = accueil.donnees?.enCours[0];
  const carte = accueil.donnees?.cartes[0];
  const prochain = rdv.donnees?.filter((r) => new Date(r.fin) > new Date()).sort((a, b) => a.debut.localeCompare(b.debut))[0];
  const vitrine = catalogue.donnees?.prestations.filter((p) => p.formules.length > 0).slice(0, 6) ?? [];

  return (
    <Page>
      <section className="relative h-[540px] overflow-hidden">
        <Image src={fond.src} unoptimized={fond.propre} alt={fond.propre ? "" : "BMW Série 3 noire, photo d'illustration"} fill priority
          sizes="(max-width: 448px) 100vw, 448px" className="object-cover object-[55%_50%]" />
        <div className="absolute inset-0 bg-[linear-gradient(180deg,rgba(11,12,14,.55)_0%,rgba(11,12,14,0)_28%,rgba(11,12,14,.35)_55%,#0b0c0e_100%)]" />
        <header className="absolute inset-x-0 top-0 flex items-center justify-between px-5 py-4">
          <Logo className="h-10 w-auto" />
          <button type="button" onClick={session.deconnecter} aria-label="Se déconnecter"
            className="grid size-10 place-items-center rounded-full border border-creme/30 bg-nuit/40 font-semibold">
            {(prenom || "?").charAt(0).toUpperCase()}
          </button>
        </header>
        {!fond.propre && <MentionPhoto className="absolute right-5 top-[70px]" />}
        <motion.div {...apparition} transition={{ duration: .5 }} className="absolute inset-x-0 bottom-0 px-5 pb-6">
          <p className="surtitre mb-2.5">{garage?.activites.join(" · ") ?? "\u00a0"}</p>
          <h1 className="titre text-[34px] font-bold leading-[1.08] tracking-tight">
            {prenom ? `Bonjour ${prenom}.` : "Bonjour."}<br />Votre voiture mérite le meilleur.
          </h1>
          <div className="mt-5 flex gap-2.5">
            {reservation && <Button asChild className="flex-1"><Link href="/reserver">Réserver un créneau <ArrowRight className="size-[18px]" aria-hidden="true" /></Link></Button>}
            {garage && (
              <a href={lienWhatsApp(garage.telephone)} target="_blank" rel="noopener" aria-label="Écrire au garage sur WhatsApp"
                className="grid size-14 place-items-center rounded-2xl border border-creme/25 bg-carte/70 hover:bg-carte">
                <IconeWhatsApp />
              </a>
            )}
          </div>
        </motion.div>
      </section>

      <div className="flex flex-col gap-3.5 px-5 pt-2">
        {accueil.erreur && <Alerte>{accueil.erreur}</Alerte>}
        {accueil.chargement && <><Bloc className="h-32" /><Bloc className="h-24" /></>}

        {enCours && (
          <motion.div {...apparition} transition={{ delay: .1 }}>
            <Link href="/suivi" className="block rounded-[20px] border border-ligne bg-carte p-4 hover:border-ligne-2">
              <div className="flex items-center gap-3">
                <div className="flex-1">
                  <p className="surtitre">Au garage maintenant</p>
                  <p className="titre mt-1 text-lg font-semibold">{enCours.immatriculation}</p>
                </div>
                <span className="rounded-full bg-rouge/20 px-2.5 py-1 text-xs font-semibold text-rouge-pastel">{etapes[rangEtape(enCours.etape)].nom}</span>
              </div>
              <div className="mt-4 grid grid-cols-4 gap-1.5" aria-hidden="true">
                {etapes.map((e, i) => (
                  <span key={e.cle} className={`h-1 rounded ${i < rangEtape(enCours.etape) ? "bg-creme" : i === rangEtape(enCours.etape) ? "bg-rouge" : "bg-[#2c2e33]"}`} />
                ))}
              </div>
              <p className="mt-2.5 text-[13px] text-gris">Fin prévue vers {heure(enCours.finPrevueLe)} · vous recevez un WhatsApp quand elle est prête</p>
            </Link>
          </motion.div>
        )}

        {prochain && (
          <motion.div {...apparition} transition={{ delay: .15 }}
            className="flex items-center gap-3.5 rounded-[20px] border border-ligne bg-carte p-4">
            <CalendarClock className="size-7 shrink-0 text-rouge-clair" strokeWidth={1.6} aria-hidden="true" />
            <div className="flex-1">
              <p className="surtitre">{prochain.statut === "Valide" ? "Rendez-vous confirmé" : prochain.statut === "EnAttente" ? "Demande en attente" : "Le garage va vous appeler"}</p>
              <p className="titre mt-1 font-semibold">{prochain.service}</p>
              <p className="text-[13px] text-gris">{majuscule(jourLong(prochain.debut))} à {heure(prochain.debut)}{prochain.vehicule ? ` · ${prochain.vehicule}` : ""}</p>
            </div>
          </motion.div>
        )}

        {carte && actif("offres") && (
          <motion.div {...apparition} transition={{ delay: .2 }}>
            <Link href="/fidelite" className="flex items-center gap-3.5 rounded-[20px] border border-[#2c2e33] bg-[linear-gradient(135deg,#1f2024_0%,#141518_100%)] p-4">
              <div className="flex-1">
                <p className="surtitre">Carte fidélité</p>
                <p className="titre mt-1 text-lg font-semibold">{carte.tampons} lavage{carte.tampons > 1 ? "s" : ""} sur {carte.sur}</p>
                <p className="text-[13px] text-gris">
                  {carte.tampons >= carte.sur ? "Votre prochain lavage est offert" : `Encore ${carte.sur - carte.tampons} payé${carte.sur - carte.tampons > 1 ? "s" : ""}, et le suivant est offert`}
                </p>
              </div>
              <div className="flex gap-1.5" aria-hidden="true">
                {Array.from({ length: carte.sur }, (_, i) => (
                  <span key={i} className={`size-3.5 rounded-full ${i < carte.tampons ? "bg-rouge" : "border-[1.5px] border-[#4a4d53]"}`} />
                ))}
              </div>
            </Link>
          </motion.div>
        )}

        <div className="mt-3 flex items-baseline justify-between">
          <h2 className="titre text-xl font-bold">Nos prestations</h2>
          {reservation && <Link href="/reserver" className="text-[13px] font-semibold text-rouge-clair">Réserver</Link>}
        </div>
        <div className="-mr-5 flex snap-x gap-3 overflow-x-auto pb-1 pr-5 [scrollbar-width:none]">
          {catalogue.chargement && <><Bloc className="h-44 w-[200px] shrink-0" /><Bloc className="h-44 w-[200px] shrink-0" /></>}
          {vitrine.map((p) => (
            <Prestation key={p.cle} lien={reservation}>
              <Image src={photo(p.photo)!} alt="" width={480} height={270} className="h-[120px] w-full object-cover" />
              <div className="px-3.5 pb-3.5 pt-3">
                <p className="titre font-semibold">{p.nom}</p>
                <p className="mt-0.5 line-clamp-2 text-xs text-gris">{p.description}</p>
              </div>
            </Prestation>
          ))}
        </div>
        <p className="text-[11px] text-[#74777d]">Photos d&apos;illustration · <Link href="/credits" className="underline">crédits</Link></p>
      </div>
      <NavBas />
    </Page>
  );
}
