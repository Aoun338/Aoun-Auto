"use client";

import Image from "next/image";
import Link from "next/link";
import { motion } from "framer-motion";
import { ArrowRight, CalendarClock } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Alerte, Bloc, MentionPhoto, NavBas, Page } from "@/components/communs";
import { EnTeteClient } from "@/components/en-tete-client";
import { InstallerAppli } from "@/components/installer-appli";
import { useSession } from "@/components/session";
import { etapes, rangEtape } from "@/components/suivi-etapes";
import { heure, jourLong, majuscule, photo } from "@/lib/format";
import { useApi, useSuivreEnDirect } from "@/lib/use-api";
import type { AccueilClient, CatalogueReservation, Reservation } from "@/lib/types";

const apparition = { initial: { opacity: 0, y: 14 }, animate: { opacity: 1, y: 0 } };

/** Accueil du client connecté : voiture en cours, rendez-vous, carte fidélité. */
export function AccueilClientConnecte() {
  const session = useSession();
  const pret = session.client;
  const accueil = useApi<AccueilClient>("/api/client/accueil", pret);
  const rdv = useApi<Reservation[]>("/api/client/reservations", pret);
  const catalogue = useApi<CatalogueReservation>("/api/prestations");

  useSuivreEnDirect(accueil.recharger, pret && (accueil.donnees?.enCours.length ?? 0) > 0);

  const prenom = accueil.donnees?.nom || session.nom;
  const enCours = accueil.donnees?.enCours[0];
  const carte = accueil.donnees?.cartes[0];
  const prochain = rdv.donnees?.filter((r) => new Date(r.fin) > new Date()).sort((a, b) => a.debut.localeCompare(b.debut))[0];
  const vitrine = catalogue.donnees?.prestations.filter((p) => p.reservable).slice(0, 6) ?? [];

  return (
    <Page>
      <section className="relative h-[300px] overflow-hidden">
        <Image src="/img/vehicules/bmw-serie-3-960.webp" alt="BMW Série 3 noire, photo d'illustration" fill priority
          sizes="(max-width: 448px) 100vw, 448px" className="object-cover object-[55%_60%]" />
        <div className="absolute inset-0 bg-[linear-gradient(180deg,rgba(11,12,14,.55)_0%,rgba(11,12,14,0)_28%,rgba(11,12,14,.35)_55%,#0b0c0e_100%)]" />
        <EnTeteClient className="absolute inset-x-0 top-0" />
        <MentionPhoto className="absolute right-5 top-[calc(64px+env(safe-area-inset-top))]" />
        <motion.div {...apparition} transition={{ duration: .4 }} className="absolute inset-x-0 bottom-0 px-5 pb-4">
          <h1 className="titre text-[30px] font-bold leading-[1.08] tracking-tight">{prenom ? `Bonjour ${prenom}` : "Bonjour"}</h1>
          <p className="mt-1.5 text-[15px] text-gris-2">
            {enCours ? (enCours.etape === "Prete" ? "Votre voiture vous attend au garage." : "On s'occupe de votre voiture.") : "Votre voiture mérite le meilleur."}
          </p>
        </motion.div>
      </section>

      <div className="flex flex-col gap-3.5 px-5 pt-2">
        {accueil.erreur && <Alerte>{accueil.erreur}</Alerte>}
        {accueil.chargement && <><Bloc className="h-32" /><Bloc className="h-24" /></>}

        {accueil.donnees && !enCours && !prochain && (
          <Button asChild className="w-full"><Link href="/reserver">Réserver un créneau <ArrowRight className="size-[18px]" aria-hidden="true" /></Link></Button>
        )}

        {enCours && (
          <motion.div {...apparition} transition={{ delay: .1 }}>
            <Link href="/suivi" className="block rounded-[20px] border border-ligne bg-carte p-4 hover:border-ligne-2">
              <div className="flex items-center gap-3">
                <div className="flex-1">
                  <p className="surtitre">Au garage maintenant</p>
                  <p className="titre mt-1 text-lg font-semibold">{enCours.immatriculation}</p>
                </div>
                <span className="rounded-full bg-rouge/20 px-2.5 py-1 text-xs font-semibold text-rose">{etapes[rangEtape(enCours.etape)].nom}</span>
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

        {carte && (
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

        <InstallerAppli masquable />

        <h2 className="titre mt-3 text-xl font-bold">Nos prestations</h2>
        <div className="sans-barre -mx-5 flex snap-x scroll-px-5 gap-3 overflow-x-auto px-5 pb-1">
          {catalogue.chargement && <><Bloc className="h-44 w-[200px] shrink-0" /><Bloc className="h-44 w-[200px] shrink-0" /></>}
          {vitrine.map((p) => (
            <Link key={p.cle} href={`/prestations/${p.cle}`} className="w-[200px] shrink-0 snap-start overflow-hidden rounded-[18px] border border-ligne bg-carte">
              <Image src={photo(p.photo)!} alt="" width={480} height={270} className="h-[120px] w-full object-cover" />
              <div className="px-3.5 pb-3.5 pt-3">
                <p className="titre font-semibold">{p.nom}</p>
                <p className="mt-0.5 line-clamp-2 text-xs text-gris">{p.description}</p>
              </div>
            </Link>
          ))}
        </div>
        <p className="text-[11px] text-[#74777d]">Photos d&apos;illustration · <Link href="/credits" className="underline">crédits</Link></p>
      </div>
      <NavBas />
    </Page>
  );
}
