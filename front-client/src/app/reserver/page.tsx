"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Image from "next/image";
import Link from "next/link";
import { AnimatePresence, motion, useReducedMotion } from "framer-motion";
import {
  ArrowLeft, ArrowRight, Banknote, Car, Check, ChevronLeft, ChevronRight, Clock, Loader2, MessageCircle, Pencil, ShieldCheck, Sparkles,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import { EtapesPrestation } from "@/components/etapes-prestation";
import { Silhouette } from "@/components/icones";
import { iconesPrestations } from "@/components/icones-prestations";
import { useClient } from "@/components/session";
import {
  Champ, Chargement, EnTetePhoto, Etapes, etatChamp, FondReservation, Interrupteur, MessageErreur, NOMS_ETAPES,
} from "@/components/reservation/decor";
import { api, ErreurApi } from "@/lib/api";
import { duree, heure, jourLong, majuscule, montant, numeroJour, photo, prix } from "@/lib/format";
import {
  annees, COMMENTAIRE_MAXIMUM, erreursClient, erreursVehicule, grilleMois, modeleReconnu, moisDe, nettoyerImmatriculation, simplifier,
  type Erreurs, type SaisieClient, type SaisieVehicule,
} from "@/lib/reservation";
import { lienWhatsApp, useApi } from "@/lib/use-api";
import { cn } from "@/lib/utils";
import type {
  Calendrier, CatalogueReservation, CategorieVehicule, Formule, Garage, Journee, ModeleVehicule, Prestation, Profil, Reservation,
  VehiculeClient,
} from "@/lib/types";

type NumeroEtape = 1 | 2 | 3 | 4 | 5;

interface Etat {
  etape: NumeroEtape;
  cle: string | null;
  serviceId: number | null;
  options: number[];
  vehicule: SaisieVehicule & { enregistrer: boolean };
  jour: string | null;
  debut: string | null;
  client: SaisieClient;
}

const vide: Etat = {
  etape: 1, cle: null, serviceId: null, options: [],
  vehicule: { mode: "nouveau", vehiculeId: null, marque: "", modele: "", annee: "", immatriculation: "", enregistrer: true },
  jour: null, debut: null,
  client: { nom: "", memeNumero: true, telephone: "", commentaire: "" },
};
const CLE_BROUILLON = "aa_reservation_v2";

/** Marques courantes proposées à la saisie (simples suggestions : toute marque est acceptée). */
const MARQUES_COURANTES = [
  "Audi", "BMW", "Chery", "Citroën", "Dacia", "Fiat", "Ford", "Geely", "Haval", "Honda", "Hyundai", "Isuzu", "Jeep", "Kia", "Land Rover",
  "Mahindra", "Mazda", "Mercedes-Benz", "MG", "Mitsubishi", "Nissan", "Opel", "Peugeot", "Porsche", "Renault", "Seat", "Skoda", "Suzuki",
  "Toyota", "Volkswagen", "Volvo",
];

export default function Reserver() {
  const session = useClient();
  const reduit = useReducedMotion();
  const [etat, setEtat] = useState<Etat>(vide);
  const [erreurs, setErreurs] = useState<Erreurs>({});
  const [envoyee, setEnvoyee] = useState<Reservation | null>(null);
  const titre = useRef<HTMLHeadingElement>(null);

  // Les choix survivent au retour arrière et à un rechargement de la page (brouillon dans l'onglet).
  useEffect(() => {
    const brouillon = sessionStorage.getItem(CLE_BROUILLON);
    if (brouillon) {
      try {
        const lu = JSON.parse(brouillon) as Partial<Etat>;
        // eslint-disable-next-line react-hooks/set-state-in-effect
        setEtat({ ...vide, ...lu, vehicule: { ...vide.vehicule, ...lu.vehicule }, client: { ...vide.client, ...lu.client } });
      } catch {
        sessionStorage.removeItem(CLE_BROUILLON);
      }
    }
    // Venu d'une fiche prestation : son choix remplace celui du brouillon, le véhicule et les coordonnées restent.
    const demande = new URLSearchParams(window.location.search);
    const cle = demande.get("prestation");
    if (cle)
      setEtat((x) => ({ ...x, etape: 1, cle, serviceId: Number(demande.get("formule")) || null, options: [], jour: null, debut: null }));
    history.replaceState({ etape: 1 }, "", window.location.pathname);
    const surRetour = (e: PopStateEvent) => setEtat((x) => ({ ...x, etape: (e.state?.etape ?? 1) as NumeroEtape }));
    window.addEventListener("popstate", surRetour);
    return () => window.removeEventListener("popstate", surRetour);
  }, []);
  // Prestation choisie sur la page d'accueil (/reserver?prestation=polissage) : elle est déjà cochée ici.
  // Lue une fois connecté, puis retirée de l'adresse pour qu'un rechargement garde les choix faits depuis.
  useEffect(() => {
    if (!session.client) return;
    const demandee = new URLSearchParams(window.location.search).get("prestation");
    if (!demandee) return;
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setEtat((x) => (x.cle === demandee ? x : { ...x, cle: demandee, serviceId: null, options: [], jour: null, debut: null }));
    history.replaceState({ etape: 1 }, "", window.location.pathname);
  }, [session.client]);
  useEffect(() => {
    if (!envoyee) sessionStorage.setItem(CLE_BROUILLON, JSON.stringify(etat));
  }, [etat, envoyee]);

  const maj = useCallback((partiel: Partial<Etat>) => setEtat((x) => ({ ...x, ...partiel })), []);
  const majVehicule = useCallback((partiel: Partial<Etat["vehicule"]>) => {
    setEtat((x) => ({ ...x, vehicule: { ...x.vehicule, ...partiel } }));
    setErreurs((e) => ({ ...e, ...Object.fromEntries(Object.keys(partiel).map((k) => [k, undefined])), vehicule: undefined }));
  }, []);
  const majClient = useCallback((partiel: Partial<SaisieClient>) => {
    setEtat((x) => ({ ...x, client: { ...x.client, ...partiel } }));
    setErreurs((e) => ({ ...e, ...Object.fromEntries(Object.keys(partiel).map((k) => [k, undefined])) }));
  }, []);

  const aller = useCallback((etape: NumeroEtape, empiler = true) => {
    setEtat((x) => ({ ...x, etape }));
    setErreurs({});
    if (empiler) history.pushState({ etape }, "");
    window.scrollTo({ top: 0, behavior: "smooth" });
    // Le lecteur d'écran annonce la nouvelle étape.
    setTimeout(() => titre.current?.focus({ preventScroll: true }), 50);
  }, []);
  const revenir = (etape: number) => (etape < etat.etape ? history.go(etape - etat.etape) : undefined);

  // Données du garage (aucune valeur inventée côté appli).
  const categories = useApi<CategorieVehicule[]>("/api/tarifs/categories");
  const modeles = useApi<ModeleVehicule[]>("/api/tarifs/modeles");
  const vehicules = useApi<VehiculeClient[]>(session.client ? "/api/client/vehicules" : null);
  const profil = useApi<Profil>(session.client ? "/api/client/profil" : null);
  const garage = useApi<Garage>("/api/garage");

  // Véhicule choisi → gabarit (catégorie) : celui de la voiture enregistrée, ou celui du modèle reconnu, sinon à confirmer.
  const enregistre = etat.vehicule.mode === "enregistre" ? vehicules.donnees?.find((v) => v.id === etat.vehicule.vehiculeId) ?? null : null;
  const reconnu = etat.vehicule.mode === "nouveau" ? modeleReconnu(etat.vehicule.marque, etat.vehicule.modele, modeles.donnees ?? []) : null;
  const categorieId = enregistre?.categorieVehiculeId ?? reconnu?.categorieVehiculeId ?? null;
  const categorie = categories.donnees?.find((c) => c.id === categorieId) ?? null;
  const nomVehicule = enregistre ? enregistre.modele ?? enregistre.immatriculation
    : [etat.vehicule.marque.trim(), etat.vehicule.modele.trim()].filter(Boolean).join(" ");
  const vehiculeConnu = enregistre !== null || (etat.vehicule.mode === "nouveau" && !!etat.vehicule.marque.trim() && !!etat.vehicule.modele.trim());

  const catalogue = useApi<CatalogueReservation>(`/api/prestations${categorieId ? `?categorieId=${categorieId}` : ""}`);
  const prestation = catalogue.donnees?.prestations.find((p) => p.cle === etat.cle) ?? null;
  const formule = prestation?.formules.find((f) => f.serviceId === etat.serviceId) ?? null;
  const optionsChoisies = catalogue.donnees?.options.filter((o) => etat.options.includes(o.id)).map((o) => o.nom) ?? [];

  // Prestation venue de l'accueil : sa formule unique est choisie d'office ; inconnue ou pas réservable, elle est oubliée.
  useEffect(() => {
    if (!catalogue.donnees || !etat.cle || etat.serviceId) return;
    // eslint-disable-next-line react-hooks/set-state-in-effect
    if (!prestation?.reservable) maj({ cle: null });
    else if (prestation.formules.length === 1) maj({ serviceId: prestation.formules[0].serviceId });
  }, [catalogue.donnees, prestation, etat.cle, etat.serviceId, maj]);

  // Nom et prénom : repris du compte une fois chargé.
  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    if (profil.donnees && !etat.client.nom) majClient({ nom: profil.donnees.nom });
  }, [profil.donnees, etat.client.nom, majClient]);
  // Des voitures enregistrées et rien de saisi : la première est proposée d'emblée (une seule fois).
  const propose = useRef(false);
  useEffect(() => {
    const liste = vehicules.donnees;
    if (!liste || propose.current) return;
    propose.current = true;
    if (liste.length > 0 && etat.vehicule.mode === "nouveau" && !etat.vehicule.marque && !etat.vehicule.modele)
      // eslint-disable-next-line react-hooks/set-state-in-effect
      majVehicule({ mode: "enregistre", vehiculeId: liste[0].id });
  }, [vehicules.donnees, etat.vehicule.mode, etat.vehicule.marque, etat.vehicule.modele, majVehicule]);

  function continuer() {
    let e: Erreurs = {};
    if (etat.etape === 1 && !etat.serviceId)
      e = { prestation: prestation && prestation.formules.length > 1 ? "Choisissez une formule." : "Choisissez une prestation." };
    if (etat.etape === 2) e = erreursVehicule(etat.vehicule);
    if (etat.etape === 3 && !etat.debut) e = { creneau: "Choisissez un jour puis un créneau libre." };
    if (etat.etape === 4) e = erreursClient(etat.client);
    if (Object.values(e).some(Boolean)) {
      setErreurs(e);
      // Le premier champ en erreur reçoit le focus.
      const premier = Object.keys(e).find((k) => e[k]);
      setTimeout(() => (document.getElementById(`champ-${premier}`) as HTMLElement | null)?.focus(), 30);
      return;
    }
    aller((etat.etape + 1) as NumeroEtape);
  }

  if (!session.client) {
    return (
      <div className="relative min-h-dvh"><FondReservation />
        <main className="relative z-10 mx-auto max-w-6xl px-5 pt-24"><Chargement className="h-96 max-w-2xl" /></main>
      </div>
    );
  }
  if (envoyee) return <Envoyee reservation={envoyee} garage={garage.donnees} />;

  const glisse = reduit
    ? { initial: { opacity: 0 }, animate: { opacity: 1 }, exit: { opacity: 0 }, transition: { duration: .15 } }
    : { initial: { opacity: 0, y: 14 }, animate: { opacity: 1, y: 0 }, exit: { opacity: 0, y: -10 }, transition: { duration: .28, ease: "easeOut" as const } };

  const resume = { prestation, formule, optionsChoisies, nomVehicule, vehiculeConnu, categorie, etat };

  return (
    <div className="relative min-h-dvh bg-noir text-white">
      <FondReservation />
      <EnTetePhoto />
      <div className="relative z-10 mx-auto max-w-6xl px-5 pb-40 pt-[max(16px,env(safe-area-inset-top))] lg:px-10 lg:pb-16">
        <header className="flex items-center justify-between py-2">
          <Link href="/" aria-label="Aoun Auto, retour à l'accueil" className="flex min-h-11 items-center">
            <Image src="/logo/aoun-auto-logo-fond-sombre.svg" alt="Aoun Auto" width={132} height={40} priority className="h-9 w-auto lg:h-10" />
          </Link>
          <Link href="/" className="flex min-h-11 items-center gap-1.5 rounded-full px-3 text-sm text-metal hover:text-white">
            <ArrowLeft className="size-4" aria-hidden="true" /> Accueil
          </Link>
        </header>

        <section className="mt-[210px] max-w-3xl lg:mt-14">
          <p className="surtitre !text-rouge-vif">Aoun Auto · Lavage · Detailing · Mécanique</p>
          <h1 className={cn("titre mt-3 font-bold tracking-tight", etat.etape > 1 ? "text-[28px]/[1.1] lg:text-[52px]/[1.05]" : "text-[38px]/[1.05] lg:text-[52px]/[1.05]")}>
            Réservez votre rendez-vous
          </h1>
          <p className={cn("mt-3 text-base text-[#cfcfcf] lg:text-lg", etat.etape > 1 && "max-lg:hidden")}>Votre véhicule mérite le meilleur soin</p>
        </section>

        <div className="mt-7 lg:mt-10 lg:grid lg:grid-cols-[minmax(0,1fr)_340px] lg:items-start lg:gap-8">
          <div className="min-w-0">
            <Etapes etape={etat.etape} onAller={revenir} />
            <div className="verre-fort mt-5 rounded-[28px] p-5 shadow-[0_40px_90px_-30px_rgba(0,0,0,.9)] sm:p-7">
              <p className="text-xs font-semibold uppercase tracking-[.16em] text-metal">Étape {etat.etape} sur 5 · {NOMS_ETAPES[etat.etape - 1]}</p>
              <AnimatePresence mode="wait" initial={false}>
                <motion.div key={etat.etape} {...glisse}>
                  {etat.etape === 1 && (
                    <EtapePrestation titre={titre} etat={etat} maj={(p) => { maj(p); setErreurs({}); }} catalogue={catalogue.donnees} erreurCatalogue={catalogue.erreur}
                      recharger={catalogue.recharger} categorieConnue={categorie !== null} erreur={erreurs.prestation} garage={garage.donnees} />
                  )}
                  {etat.etape === 2 && (
                    <EtapeVehicule titre={titre} etat={etat} majVehicule={majVehicule} erreurs={erreurs} vehicules={vehicules.donnees}
                      chargementVehicules={vehicules.chargement} modeles={modeles.donnees ?? []} categorie={categorie}
                      reconnu={reconnu !== null || enregistre?.categorieVehiculeId != null} formule={formule} nomVehicule={nomVehicule} />
                  )}
                  {etat.etape === 3 && etat.serviceId && (
                    <EtapeCreneau titre={titre} etat={etat} maj={(p) => { maj(p); setErreurs({}); }} formule={formule} erreur={erreurs.creneau} />
                  )}
                  {etat.etape === 4 && (
                    <EtapeClient titre={titre} client={etat.client} majClient={majClient} erreurs={erreurs} profil={profil.donnees} />
                  )}
                  {etat.etape === 5 && (
                    <EtapeConfirmation titre={titre} {...resume} profil={profil.donnees} garage={garage.donnees} aller={revenir}
                      categorieId={categorieId} reconnuId={reconnu?.id ?? null}
                      surConnexion={session.connecter}
                      surVehiculeEnregistre={(id) => { majVehicule({ mode: "enregistre", vehiculeId: id }); vehicules.recharger(); }}
                      surConflit={() => { maj({ debut: null }); history.go(3 - etat.etape); }}
                      surEnvoi={(r) => { sessionStorage.removeItem(CLE_BROUILLON); setEnvoyee(r); window.scrollTo({ top: 0 }); }} />
                  )}
                </motion.div>
              </AnimatePresence>

              {etat.etape < 5 && (
                <div className="fixed inset-x-0 bottom-0 z-30 border-t border-white/10 bg-noir/90 px-5 pb-[max(16px,env(safe-area-inset-bottom))] pt-3 backdrop-blur-xl lg:static lg:mt-8 lg:border-0 lg:bg-transparent lg:p-0 lg:backdrop-blur-none">
                  <div className="mx-auto flex max-w-6xl items-center gap-3">
                    <div className="min-w-0 flex-1 lg:hidden">
                      <ResumeCourt {...resume} />
                    </div>
                    {etat.etape > 1 && (
                      <Button variant="contour" className="hidden border-white/20 lg:inline-flex" onClick={() => history.back()}>
                        <ArrowLeft className="size-4" aria-hidden="true" /> Retour
                      </Button>
                    )}
                    <span className="hidden flex-1 lg:block" />
                    <Button className="bg-rouge-vif px-7 shadow-[0_10px_30px_-10px_rgba(229,9,20,.8)] hover:bg-[#c40812]" onClick={continuer}>
                      Continuer <ArrowRight className="size-4" aria-hidden="true" />
                    </Button>
                  </div>
                </div>
              )}
            </div>
          </div>

          <aside className="sticky top-8 hidden lg:block" aria-label="Votre réservation">
            <ResumeLateral {...resume} />
          </aside>
        </div>
      </div>
    </div>
  );
}

/* ---------- Résumés (barre du bas sur téléphone, colonne sur ordinateur) ---------- */

interface Resume {
  prestation: Prestation | null; formule: Formule | null; optionsChoisies: string[]; nomVehicule: string; vehiculeConnu: boolean;
  categorie: CategorieVehicule | null; etat: Etat;
}

function libellePrestation(prestation: Prestation | null, formule: Formule | null) {
  if (!prestation) return null;
  return formule && prestation.formules.length > 1 ? `${prestation.nom} · ${formule.nom}` : prestation.nom;
}

function prixAffiche(formule: Formule | null, vehiculeConnu: boolean, categorie: CategorieVehicule | null) {
  if (!formule) return null;
  if (formule.statutPrix === "SurDevis") return "Sur devis";
  // Avant de connaître la voiture, le prix dépend du gabarit : on ne montre pas « à confirmer » trop tôt.
  if (!vehiculeConnu) return "Prix selon votre véhicule";
  if (!categorie) return "Prix à confirmer";
  return prix(formule.statutPrix, formule.prixTtc);
}

function ResumeCourt({ prestation, formule, nomVehicule, vehiculeConnu, categorie, etat }: Resume) {
  const ligne1 = libellePrestation(prestation, formule) ?? "Choisissez une prestation";
  const ligne2 = [vehiculeConnu ? nomVehicule : null, etat.debut ? `${majuscule(jourLong(etat.debut))} · ${heure(etat.debut)}` : null,
    prixAffiche(formule, vehiculeConnu, categorie)].filter(Boolean).join(" · ");
  return (
    <>
      <p className="truncate text-sm font-semibold">{ligne1}</p>
      <p className="truncate text-xs text-metal">{ligne2 || "Lavage, detailing ou mécanique"}</p>
    </>
  );
}

function ResumeLateral({ prestation, formule, optionsChoisies, nomVehicule, vehiculeConnu, categorie, etat }: Resume) {
  const src = photo(prestation?.photo, 960);
  const lignes: [string, string | null][] = [
    ["Prestation", libellePrestation(prestation, formule)],
    ["Options", optionsChoisies.length ? optionsChoisies.join(", ") : null],
    ["Véhicule", vehiculeConnu ? [nomVehicule, etat.vehicule.mode === "nouveau" ? etat.vehicule.annee : null].filter(Boolean).join(" · ") : null],
    ["Gabarit", vehiculeConnu ? categorie?.nom ?? "À confirmer par le garage" : null],
    ["Date", etat.debut ? majuscule(jourLong(etat.debut)) : null],
    ["Heure", etat.debut ? heure(etat.debut) : null],
  ];
  const tarif = prixAffiche(formule, vehiculeConnu, categorie);
  return (
    <div className="verre overflow-hidden rounded-[28px]">
      <div className="relative h-36 bg-noir">
        {src ? <Image src={src} alt="" fill sizes="340px" className="object-cover opacity-80" />
          : <div className="absolute inset-0 grid place-items-center text-metal"><Sparkles className="size-8" aria-hidden="true" /></div>}
        <div className="absolute inset-0 bg-[linear-gradient(180deg,transparent_30%,rgba(8,8,8,.95))]" />
        {src && <span className="absolute right-3 top-3 rounded-full bg-noir/60 px-2 py-0.5 text-[10px] text-[#e6e6e6]">Photo d&apos;illustration</span>}
        <p className="absolute bottom-3 left-5 text-xs font-semibold uppercase tracking-[.16em] text-metal">Votre réservation</p>
      </div>
      <dl className="px-5 py-2">
        {lignes.filter(([, v]) => v).map(([cle, valeur]) => (
          <div key={cle} className="flex justify-between gap-4 border-b border-white/[.07] py-3 text-sm last:border-0">
            <dt className="text-metal">{cle}</dt>
            <dd className="text-right font-medium">{valeur}</dd>
          </div>
        ))}
        {lignes.every(([, v]) => !v) && <p className="py-4 text-sm text-metal">Vos choix s&apos;afficheront ici.</p>}
      </dl>
      {tarif && (
        <div className="flex items-baseline justify-between border-t border-white/10 px-5 py-4">
          <span className="text-sm text-metal">Prix</span>
          <span className="titre text-xl font-bold">{tarif}</span>
        </div>
      )}
      <p className="flex items-center gap-2 border-t border-white/10 px-5 py-3.5 text-xs text-metal">
        <Banknote className="size-4 text-rouge-vif" aria-hidden="true" /> Paiement sur place, en espèces
      </p>
    </div>
  );
}

/* ---------- Étape 1 : la prestation ---------- */

function TitreEtape({ titre, children, sous }: { titre: React.RefObject<HTMLHeadingElement | null>; children: React.ReactNode; sous?: React.ReactNode }) {
  return (
    <div className="mb-5 mt-2">
      <h2 ref={titre} tabIndex={-1} className="titre text-[26px] font-bold leading-tight outline-none sm:text-[30px]">{children}</h2>
      {sous && <p className="mt-1.5 text-sm text-metal">{sous}</p>}
    </div>
  );
}

function EtapePrestation({ titre, etat, maj, catalogue, erreurCatalogue, recharger, categorieConnue, erreur, garage }: {
  titre: React.RefObject<HTMLHeadingElement | null>; etat: Etat; maj: (p: Partial<Etat>) => void; catalogue: CatalogueReservation | null;
  erreurCatalogue: string | null; recharger: () => void; categorieConnue: boolean; erreur?: string; garage: Garage | null;
}) {
  const choisie = catalogue?.prestations.find((p) => p.cle === etat.cle) ?? null;
  const etapesChoisies = choisie?.formules.find((f) => f.serviceId === etat.serviceId)?.etapes ?? choisie?.etapes ?? [];
  const choisir = (p: Prestation) =>
    maj({ cle: p.cle, serviceId: p.formules.length === 1 ? p.formules[0].serviceId : null, options: [], jour: null, debut: null });
  const whatsapp = lienWhatsApp(garage?.telephone);

  return (
    <div>
      <TitreEtape titre={titre} sous="Les photos sont des illustrations ; durées et prix viennent du catalogue du garage.">Choisissez une prestation</TitreEtape>
      {erreurCatalogue && (
        <MessageErreur action={<Button size="moyen" variant="contour" className="h-10 border-white/20" onClick={recharger}>Réessayer</Button>}>
          {erreurCatalogue}
        </MessageErreur>
      )}
      <div className="grid grid-cols-2 gap-3 sm:grid-cols-3" role="radiogroup" aria-label="Prestations" id="champ-prestation" tabIndex={-1}>
        {!catalogue && !erreurCatalogue && Array.from({ length: 6 }, (_, i) => <Chargement key={i} className="h-48" />)}
        {catalogue?.prestations.map((p) => {
          const actif = p.cle === etat.cle;
          const Icone = iconesPrestations[p.cle] ?? Sparkles;
          const src = photo(p.photo);
          return (
            <motion.button key={p.cle} type="button" role="radio" aria-checked={actif} disabled={!p.reservable} onClick={() => choisir(p)}
              whileTap={{ scale: .98 }}
              className={cn("group relative overflow-hidden rounded-[20px] border bg-noir/50 text-left transition-[border-color,box-shadow,transform] duration-200",
                actif ? "halo-rouge border-transparent" : "border-white/10 hover:-translate-y-0.5 hover:border-white/25",
                !p.reservable && "cursor-not-allowed opacity-50 hover:translate-y-0")}>
              {/* Téléphone : titre posé sur la photo, icône rouge et flèche ronde (style des visuels Aoun Auto). */}
              <span className="relative block h-[168px] sm:hidden">
                {src && <Image src={src} alt="" fill sizes="50vw" className="object-cover" />}
                <span className="absolute inset-0 bg-[linear-gradient(180deg,rgba(8,8,8,0)_15%,rgba(8,8,8,.6)_50%,rgba(8,8,8,.96)_100%)]" />
                <span className="absolute inset-x-3 bottom-3 block">
                  <Icone className="size-6 text-rouge-vif drop-shadow-[0_0_8px_rgba(229,9,20,.6)]" strokeWidth={1.8} aria-hidden="true" />
                  <span className="titre mt-1 block pr-9 text-[15px] font-semibold leading-tight">{p.nom}</span>
                  <span className="mt-1 block truncate text-[11px] text-[#cfcfcf]">{p.reservable ? (categorieConnue ? `${dureesDe(p.formules)} · ${etiquettePrix(p.formules, true)}` : dureesDe(p.formules)) : "Bientôt en ligne"}</span>
                </span>
                {p.reservable && <span aria-hidden="true" className={cn("absolute bottom-9 right-3 grid size-8 place-items-center rounded-full shadow-[0_0_16px_rgba(229,9,20,.55)]",
                  actif ? "bg-white text-rouge-vif" : "bg-rouge-vif text-white")}>
                  {actif ? <Check className="size-4" strokeWidth={3} /> : <ArrowRight className="size-4" strokeWidth={2.4} />}
                </span>}
              </span>
              {/* Tablette et ordinateur : présentation d'origine. */}
              <span className="relative hidden h-28 sm:block">
                {src && <Image src={src} alt="" fill sizes="220px" className="object-cover transition-transform duration-500 group-hover:scale-105" />}
                <span className="absolute inset-0 bg-[linear-gradient(180deg,rgba(8,8,8,.1),rgba(8,8,8,.85))]" />
                <span className={cn("absolute left-2.5 top-2.5 grid size-9 place-items-center rounded-full border backdrop-blur-md",
                  actif ? "border-transparent bg-rouge-vif" : "border-white/20 bg-noir/50")}>
                  {actif ? <Check className="size-4" strokeWidth={3} aria-hidden="true" /> : <Icone className="size-[18px]" strokeWidth={1.7} aria-hidden="true" />}
                </span>
              </span>
              <span className="hidden px-3 pb-3 pt-2 sm:block">
                <span className="titre block text-[15px] font-semibold leading-snug">{p.nom}</span>
                <span className="mt-1 flex items-center gap-1 text-xs text-metal"><Clock className="size-3" aria-hidden="true" />{p.reservable ? dureesDe(p.formules) : "Bientôt en ligne"}</span>
                <span className="mt-2 inline-block whitespace-nowrap rounded-full bg-white/[.08] px-2 py-0.5 text-[11px] font-semibold text-[#e0e0e0]">
                  {p.reservable ? etiquettePrix(p.formules, categorieConnue) : "Sur WhatsApp"}
                </span>
              </span>
            </motion.button>
          );
        })}
      </div>
      {catalogue?.prestations.some((p) => !p.reservable) && whatsapp && (
        <p className="mt-3 text-xs text-metal">
          Prestation grisée : pas encore réservable en ligne (
          {catalogue.prestations.filter((p) => !p.reservable).map((p, i) => (
            <span key={p.cle}>{i > 0 && ", "}<Link href={`/prestations/${p.cle}`} className="text-white underline underline-offset-2">{p.nom}</Link></span>
          ))}
          ).{" "}
          <a href={whatsapp} target="_blank" rel="noopener noreferrer" className="font-semibold text-white underline underline-offset-2">Demandez sur WhatsApp</a>
        </p>
      )}

      {choisie && (
        <motion.section initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} className="mt-6 rounded-[20px] border border-white/10 bg-noir/40 p-4 sm:p-5">
          <p className="text-sm text-[#d0d0d0]">{choisie.description}</p>
          {choisie.formules.length > 1 && (
            <>
              <p className="surtitre mb-2.5 mt-4">Formule</p>
              <div className="grid gap-2 sm:grid-cols-2" role="radiogroup" aria-label="Formule">
                {choisie.formules.map((f) => {
                  const actif = f.serviceId === etat.serviceId;
                  return (
                    <button key={f.serviceId} type="button" role="radio" aria-checked={actif}
                      onClick={() => maj({ serviceId: f.serviceId, jour: null, debut: null })}
                      className={cn("flex min-h-[60px] items-center gap-3 rounded-2xl px-4 py-2.5 text-left transition-colors",
                        actif ? "bg-white text-noir" : "border border-white/15 hover:border-white/35")}>
                      <span className="flex-1">
                        <b className="block text-[15px]">{f.nom}</b>
                        <span className={cn("text-xs", actif ? "text-[#555]" : "text-metal")}>{f.dureeConnue ? duree(f.dureeMinutes) : "Durée à confirmer"}</span>
                      </span>
                      <span className="text-[13px] font-bold">{etiquettePrix([f], categorieConnue)}</span>
                    </button>
                  );
                })}
              </div>
            </>
          )}
          {choisie.optionsPossibles && (catalogue?.options.length ?? 0) > 0 && (
            <>
              <p className="surtitre mb-2.5 mt-5">Options <span className="font-medium normal-case tracking-normal">· prix confirmé sur place</span></p>
              <div className="flex flex-wrap gap-2">
                {catalogue!.options.map((o) => {
                  const actif = etat.options.includes(o.id);
                  return (
                    <button key={o.id} type="button" aria-pressed={actif}
                      onClick={() => maj({ options: actif ? etat.options.filter((x) => x !== o.id) : [...etat.options, o.id] })}
                      className={cn("min-h-11 rounded-full px-4 text-[13px] font-semibold transition-colors",
                        actif ? "bg-rouge-vif text-white" : "border border-white/15 hover:border-white/35")}>
                      {actif && <Check className="-mt-0.5 mr-1 inline size-3.5" strokeWidth={3} aria-hidden="true" />}{o.nom}
                    </button>
                  );
                })}
              </div>
            </>
          )}
          {etapesChoisies.length > 0 && (
            <details key={`${choisie.cle}-${etat.serviceId}`} className="group mt-5 border-t border-white/10 pt-1">
              <summary className="flex min-h-11 cursor-pointer list-none items-center justify-between gap-3 text-sm font-semibold [&::-webkit-details-marker]:hidden">
                Comment on travaille, en {etapesChoisies.length} étapes
                <ChevronRight className="size-4 text-metal transition-transform group-open:rotate-90" aria-hidden="true" />
              </summary>
              <EtapesPrestation etapes={etapesChoisies} className="mt-3" />
            </details>
          )}
        </motion.section>
      )}
      {erreur && <p role="alert" className="mt-4 text-sm text-[#ff7b82]">{erreur}</p>}
    </div>
  );
}

function dureesDe(f: Formule[]) {
  const connues = f.filter((x) => x.dureeConnue).map((x) => x.dureeMinutes);
  if (connues.length === 0) return "Durée à confirmer";
  const [min, max] = [Math.min(...connues), Math.max(...connues)];
  return min === max ? duree(min) : `${duree(min)} à ${duree(max)}`;
}

/** Prix d'une ou plusieurs formules ; avant de connaître la voiture, seul « Sur devis » est sûr. */
function etiquettePrix(f: Formule[], categorieConnue: boolean) {
  if (f.length > 0 && f.every((x) => x.statutPrix === "SurDevis")) return "Sur devis";
  if (!categorieConnue) return "Prix selon véhicule";
  const fixes = f.filter((x) => x.statutPrix === "Prix" && x.prixTtc != null).map((x) => x.prixTtc!);
  if (fixes.length === 0) return "Prix à confirmer";
  return f.length === 1 ? montant(fixes[0]) : `Dès ${montant(Math.min(...fixes))}`;
}

/* ---------- Étape 2 : le véhicule ; l'appli en déduit le gabarit ---------- */

function EtapeVehicule({ titre, etat, majVehicule, erreurs, vehicules, chargementVehicules, modeles, categorie, reconnu, formule, nomVehicule }: {
  titre: React.RefObject<HTMLHeadingElement | null>; etat: Etat; majVehicule: (p: Partial<Etat["vehicule"]>) => void; erreurs: Erreurs;
  vehicules: VehiculeClient[] | null; chargementVehicules: boolean; modeles: ModeleVehicule[]; categorie: CategorieVehicule | null;
  reconnu: boolean; formule: Formule | null; nomVehicule: string;
}) {
  const v = etat.vehicule;
  const marques = useMemo(() => Array.from(new Set([...modeles.map((m) => m.marque), ...MARQUES_COURANTES])).sort((a, b) => a.localeCompare(b, "fr")), [modeles]);
  const modelesMarque = modeles.filter((m) => m.marque.toLowerCase() === v.marque.trim().toLowerCase());
  const listeAnnees = useMemo(() => annees(), []);
  const aDesVoitures = (vehicules?.length ?? 0) > 0;
  // Vitrine du téléphone : Mercedes Classe C et BMW Série 3, modèles de référence avec photo.
  const raccourcis = modeles.filter((m) => m.photo && ["mercedes-classe-c", "bmw-serie-3"].some((x) => m.photo!.endsWith(x)))
    .sort((a, b) => b.marque.localeCompare(a.marque));
  const montrerGabarit = v.mode === "enregistre" ? !!v.vehiculeId : !!(v.marque.trim() && v.modele.trim());

  return (
    <div>
      <TitreEtape titre={titre} sous="Le gabarit (catégorie) est déduit du modèle : c'est lui qui fixe le prix.">Votre véhicule</TitreEtape>

      {(chargementVehicules || aDesVoitures) && (
        <>
          <p className="surtitre mb-2.5">Mes voitures</p>
          <div className="grid gap-2.5 sm:grid-cols-2" role="radiogroup" aria-label="Mes voitures" id="champ-vehicule" tabIndex={-1}>
            {chargementVehicules && <Chargement className="h-20" />}
            {vehicules?.map((x) => {
              const actif = v.mode === "enregistre" && v.vehiculeId === x.id;
              const src = photo(x.photo);
              return (
                <button key={x.id} type="button" role="radio" aria-checked={actif} onClick={() => majVehicule({ mode: "enregistre", vehiculeId: x.id })}
                  className={cn("flex items-center gap-3 rounded-2xl border bg-noir/40 p-2 pr-4 text-left transition-colors",
                    actif ? "halo-rouge border-transparent" : "border-white/10 hover:border-white/25")}>
                  <span className="relative grid h-14 w-20 shrink-0 place-items-center overflow-hidden rounded-xl bg-noir text-metal">
                    {src ? <Image src={src} alt="" fill sizes="80px" className="object-cover" /> : <Silhouette type={x.silhouette ?? "berline"} />}
                  </span>
                  <span className="min-w-0 flex-1">
                    <b className="block truncate text-[15px]">{x.modele ?? x.immatriculation}</b>
                    <span className="block truncate text-xs text-metal">{x.immatriculation} · {x.categorie ?? "Gabarit à confirmer"}</span>
                  </span>
                </button>
              );
            })}
            <button type="button" role="radio" aria-checked={v.mode === "nouveau"} onClick={() => majVehicule({ mode: "nouveau", vehiculeId: null })}
              className={cn("flex min-h-[72px] items-center gap-3 rounded-2xl border border-dashed px-4 text-left text-[15px] font-semibold transition-colors",
                v.mode === "nouveau" ? "border-rouge-vif bg-rouge-vif/10" : "border-white/20 hover:border-white/40")}>
              <Car className="size-5" aria-hidden="true" /> Une autre voiture
            </button>
          </div>
          {erreurs.vehicule && <p role="alert" className="mt-2 text-[13px] text-[#ff7b82]">{erreurs.vehicule}</p>}
        </>
      )}

      {v.mode === "nouveau" && raccourcis.length > 0 && (
        <div className={cn("lg:hidden", aDesVoitures && "mt-6")}>
          <p className="surtitre mb-2.5">Modèles reconnus</p>
          <div className="grid grid-cols-2 gap-2.5">
            {raccourcis.map((m) => {
              const actif = simplifier(v.marque) === simplifier(m.marque) && simplifier(v.modele) === simplifier(m.modele);
              return (
                <button key={m.id} type="button" aria-pressed={actif} onClick={() => majVehicule({ marque: m.marque, modele: m.modele })}
                  className={cn("relative h-28 overflow-hidden rounded-2xl border text-left", actif ? "halo-rouge border-transparent" : "border-white/10")}>
                  <Image src={photo(m.photo)!} alt="" fill sizes="50vw" className="object-cover" />
                  <span className="absolute inset-0 bg-[linear-gradient(180deg,transparent_35%,rgba(8,8,8,.92))]" />
                  <span className="absolute inset-x-3 bottom-2.5">
                    <b className="block text-sm leading-tight">{m.marque === "Mercedes-Benz" ? "Mercedes" : m.marque} {m.modele}</b>
                    <span className="text-[11px] text-[#cfcfcf]">Photo d&apos;illustration</span>
                  </span>
                  {actif && <span aria-hidden="true" className="absolute right-2.5 top-2.5 grid size-6 place-items-center rounded-full bg-rouge-vif"><Check className="size-3.5" strokeWidth={3} /></span>}
                </button>
              );
            })}
          </div>
          <p className="mt-2 text-xs text-metal">Ou indiquez votre voiture ci-dessous.</p>
        </div>
      )}

      {v.mode === "nouveau" && (
        <div className={cn("grid gap-4 sm:grid-cols-2", (aDesVoitures || raccourcis.length > 0) && "mt-6 lg:mt-0", aDesVoitures && "lg:mt-6")}>
          <Champ label="Marque" id="champ-marque" erreur={erreurs.marque}>
            <input {...etatChamp("champ-marque", erreurs.marque)} className="champ-premium" list="liste-marques" autoComplete="off" maxLength={40}
              placeholder="Ex. : Peugeot" value={v.marque} onChange={(e) => majVehicule({ marque: e.target.value })} />
            <datalist id="liste-marques">{marques.map((m) => <option key={m} value={m} />)}</datalist>
          </Champ>
          <Champ label="Modèle" id="champ-modele" erreur={erreurs.modele}>
            <input {...etatChamp("champ-modele", erreurs.modele)} className="champ-premium" list="liste-modeles" autoComplete="off" maxLength={60}
              placeholder="Ex. : 208" value={v.modele} onChange={(e) => majVehicule({ modele: e.target.value })} />
            <datalist id="liste-modeles">{modelesMarque.map((m) => <option key={m.id} value={m.modele} />)}</datalist>
          </Champ>
          <Champ label="Année" id="champ-annee" erreur={erreurs.annee}>
            <select {...etatChamp("champ-annee", erreurs.annee)} className="champ-premium" value={v.annee} onChange={(e) => majVehicule({ annee: e.target.value })}>
              <option value="" disabled>Choisir l&apos;année</option>
              {listeAnnees.map((a) => <option key={a} value={a}>{a}</option>)}
            </select>
          </Champ>
          <Champ label="Immatriculation (facultative)" id="champ-immatriculation" erreur={erreurs.immatriculation} aide="Pour retrouver votre voiture la prochaine fois.">
            <input {...etatChamp("champ-immatriculation", erreurs.immatriculation, true)} className="champ-premium uppercase placeholder:normal-case" maxLength={30}
              autoComplete="off" placeholder="Ex. : 123 TU 4567" value={v.immatriculation} onChange={(e) => majVehicule({ immatriculation: e.target.value })} />
          </Champ>
          {nettoyerImmatriculation(v.immatriculation) && (
            <label className="flex min-h-11 cursor-pointer items-center gap-3 text-sm sm:col-span-2">
              <input type="checkbox" className="size-5 accent-[#e50914]" checked={v.enregistrer} onChange={(e) => majVehicule({ enregistrer: e.target.checked })} />
              Enregistrer cette voiture dans « Mes voitures »
            </label>
          )}
        </div>
      )}

      {montrerGabarit && (
        <motion.section key={`${nomVehicule}-${categorie?.id}`} initial={{ opacity: 0, y: 8 }} animate={{ opacity: 1, y: 0 }} aria-live="polite"
          className="mt-6 flex items-center gap-4 rounded-[20px] border border-white/10 bg-[linear-gradient(135deg,rgba(229,9,20,.14),rgba(8,8,8,.4)_60%)] p-4">
          <span className="grid h-14 w-20 shrink-0 place-items-center rounded-2xl bg-noir text-white"><Silhouette type={categorie?.silhouette ?? "berline"} /></span>
          <div className="min-w-0 flex-1">
            <p className="text-[13px] font-medium text-[#d6d6d6]">Catégorie du véhicule</p>
            <p className="titre mt-0.5 text-xl font-bold">{categorie?.nom ?? "À confirmer"}</p>
            <p className="text-[13px] text-metal">
              {categorie && reconnu ? `Déterminée automatiquement pour ${nomVehicule}.` : "Modèle pas encore dans notre liste : le garage confirmera la catégorie, donc le prix."}
            </p>
          </div>
          {formule && (
            <div className="hidden text-right sm:block">
              <p className="text-[13px] text-metal">Prix</p>
              <p className="titre text-lg font-bold">{categorie || formule.statutPrix === "SurDevis" ? prix(formule.statutPrix, formule.prixTtc) : "À confirmer"}</p>
            </div>
          )}
        </motion.section>
      )}
    </div>
  );
}

/* ---------- Étape 3 : date et heure, créneaux réels du garage ---------- */

const JOURS_SEMAINE = ["Lun", "Mar", "Mer", "Jeu", "Ven", "Sam", "Dim"];

function EtapeCreneau({ titre, etat, maj, formule, erreur }: {
  titre: React.RefObject<HTMLHeadingElement | null>; etat: Etat; maj: (p: Partial<Etat>) => void; formule: Formule | null; erreur?: string;
}) {
  const calendrier = useApi<Calendrier>(`/api/client/disponibilites?serviceId=${etat.serviceId}`);
  const jours = useMemo(() => calendrier.donnees?.jours ?? [], [calendrier.donnees]);
  const parJour = useMemo(() => new Map(jours.map((j) => [j.jour, j])), [jours]);
  const premierLibre = jours.find((j) => !j.ferme && j.libres > 0)?.jour ?? null;
  const jour = etat.jour && parJour.has(etat.jour) ? etat.jour : premierLibre;
  const listeMois = useMemo(() => moisDe(jours.map((j) => j.jour)), [jours]);
  const [moisVu, setMoisVu] = useState<string | null>(null);
  const mois = moisVu ?? jour?.slice(0, 7) ?? listeMois[0] ?? null;
  const journee = useApi<Journee>(jour ? `/api/client/creneaux?serviceId=${etat.serviceId}&jour=${jour}` : null);

  useEffect(() => {
    if (jour && etat.jour !== jour) maj({ jour });
  }, [etat.jour, jour, maj]);

  const creneaux = journee.donnees?.jour === jour ? journee.donnees.creneaux : [];
  const matin = creneaux.filter((c) => Number(heure(c.debut).slice(0, 2)) < 12);
  const apresMidi = creneaux.filter((c) => Number(heure(c.debut).slice(0, 2)) >= 12);
  const indexMois = mois ? listeMois.indexOf(mois) : -1;
  const nomMois = (m: string) => majuscule(new Intl.DateTimeFormat("fr-FR", { month: "long", year: "numeric", timeZone: "UTC" }).format(new Date(`${m}-15T12:00:00Z`)));
  const aucunJour = calendrier.donnees && !premierLibre;

  return (
    <div>
      <TitreEtape titre={titre} sous={formule ? `Durée estimée : ${formule.dureeConnue ? duree(formule.dureeMinutes) : "à confirmer"}. Seuls les créneaux réellement libres sont proposés.` : undefined}>
        Date et heure
      </TitreEtape>
      {calendrier.erreur && (
        <MessageErreur action={<Button size="moyen" variant="contour" className="h-10 border-white/20" onClick={calendrier.recharger}>Réessayer</Button>}>
          {calendrier.erreur}
        </MessageErreur>
      )}
      {aucunJour && <MessageErreur>Aucun créneau libre dans les 30 prochains jours pour cette prestation. Contactez le garage sur WhatsApp.</MessageErreur>}

      <div className="grid gap-6 md:grid-cols-[minmax(0,1fr)_minmax(0,1fr)]">
        <section aria-label="Calendrier" className="rounded-[20px] border border-white/10 bg-noir/40 p-4">
          <div className="mb-3 flex items-center justify-between">
            <button type="button" aria-label="Mois précédent" disabled={indexMois <= 0} onClick={() => setMoisVu(listeMois[indexMois - 1])}
              className="grid size-11 place-items-center rounded-full hover:bg-white/10 disabled:opacity-25"><ChevronLeft className="size-5" aria-hidden="true" /></button>
            <p className="titre text-lg font-semibold" aria-live="polite">{mois ? nomMois(mois) : "…"}</p>
            <button type="button" aria-label="Mois suivant" disabled={indexMois < 0 || indexMois >= listeMois.length - 1} onClick={() => setMoisVu(listeMois[indexMois + 1])}
              className="grid size-11 place-items-center rounded-full hover:bg-white/10 disabled:opacity-25"><ChevronRight className="size-5" aria-hidden="true" /></button>
          </div>
          {calendrier.chargement ? <Chargement className="h-64" /> : mois && (
            <table className="w-full table-fixed border-separate border-spacing-1 text-center" role="grid">
              <thead>
                <tr>{JOURS_SEMAINE.map((j) => <th key={j} scope="col" className="pb-1 text-[11px] font-semibold uppercase tracking-wide text-metal">{j}</th>)}</tr>
              </thead>
              <tbody>
                {grilleMois(mois).map((semaine, i) => (
                  <tr key={i}>
                    {semaine.map((j, k) => {
                      if (!j) return <td key={k} />;
                      const info = parJour.get(j);
                      const libre = !!info && !info.ferme && info.libres > 0;
                      const actif = j === jour;
                      const etatJour = !info ? "indisponible" : info.ferme ? "fermé" : info.libres === 0 ? "complet" : `${info.libres} créneau${info.libres > 1 ? "x" : ""} libre${info.libres > 1 ? "s" : ""}`;
                      return (
                        <td key={k}>
                          <button type="button" disabled={!libre} aria-pressed={actif} onClick={() => maj({ jour: j, debut: null })}
                            aria-label={`${majuscule(jourLong(`${j}T12:00:00+01:00`))}, ${etatJour}`}
                            className={cn("relative mx-auto grid aspect-square w-full max-w-11 place-items-center rounded-full text-[15px] font-semibold transition-colors",
                              actif ? "bg-rouge-vif text-white shadow-[0_0_20px_rgba(229,9,20,.5)]"
                                : libre ? "text-white hover:bg-white/10" : "text-white/25",
                              info && (info.ferme || info.libres === 0) && "line-through")}>
                            {numeroJour(j)}
                            {libre && !actif && <span aria-hidden="true" className="absolute bottom-1 size-1 rounded-full bg-rouge-vif" />}
                          </button>
                        </td>
                      );
                    })}
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          <p className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-metal">
            <span className="flex items-center gap-1.5"><i className="size-1.5 rounded-full bg-rouge-vif" />disponible</span>
            <span className="line-through">12</span> fermé ou complet
          </p>
        </section>

        <section aria-label="Créneaux horaires" id="champ-creneau" tabIndex={-1} className="outline-none">
          <p className="titre text-lg font-semibold">{jour ? majuscule(jourLong(`${jour}T12:00:00+01:00`)) : "Choisissez un jour"}</p>
          {journee.erreur && <div className="mt-3"><MessageErreur action={<Button size="moyen" variant="contour" className="h-10 border-white/20" onClick={journee.recharger}>Réessayer</Button>}>{journee.erreur}</MessageErreur></div>}
          <p className="surtitre mb-2 mt-4">Matin</p>
          <Creneaux liste={matin} choisi={etat.debut} chargement={journee.chargement && !!jour} onChoisir={(debut) => maj({ debut })} />
          <p className="surtitre mb-2 mt-5">Après-midi</p>
          <Creneaux liste={apresMidi} choisi={etat.debut} chargement={journee.chargement && !!jour} onChoisir={(debut) => maj({ debut })} />
          {erreur && <p role="alert" className="mt-4 text-sm text-[#ff7b82]">{erreur}</p>}
        </section>
      </div>
    </div>
  );
}

function Creneaux({ liste, choisi, chargement, onChoisir }: { liste: { debut: string; libre: boolean }[]; choisi: string | null; chargement: boolean; onChoisir: (d: string) => void }) {
  if (chargement) return <Chargement className="h-24" />;
  if (liste.length === 0) return <p className="text-sm text-metal">Aucun créneau.</p>;
  return (
    <div className="grid grid-cols-4 gap-2" role="radiogroup">
      {liste.map((c) => {
        const actif = c.debut === choisi;
        return (
          <button key={c.debut} type="button" role="radio" aria-checked={actif} disabled={!c.libre}
            aria-label={c.libre ? heure(c.debut) : `${heure(c.debut)}, déjà pris`} onClick={() => onChoisir(c.debut)}
            className={cn("h-12 rounded-[14px] border text-[15px] font-semibold transition-colors",
              actif ? "border-white bg-white text-noir" : c.libre ? "border-white/15 bg-noir/40 hover:border-white/45" : "pris border-transparent text-white/30 line-through")}>
            {heure(c.debut)}
          </button>
        );
      })}
    </div>
  );
}

/* ---------- Étape 4 : coordonnées ---------- */

const formatNumero = (e164: string) => e164.replace(/^\+216(\d{2})(\d{3})(\d{3})$/, "+216 $1 $2 $3");

function EtapeClient({ titre, client, majClient, erreurs, profil }: {
  titre: React.RefObject<HTMLHeadingElement | null>; client: SaisieClient; majClient: (p: Partial<SaisieClient>) => void; erreurs: Erreurs; profil: Profil | null;
}) {
  return (
    <div>
      <TitreEtape titre={titre} sous="Le garage vous confirme le rendez-vous sur WhatsApp.">Vos coordonnées</TitreEtape>
      <div className="grid gap-4 sm:grid-cols-2">
        <Champ label="Nom et prénom" id="champ-nom" erreur={erreurs.nom} className="sm:col-span-2">
          <input {...etatChamp("champ-nom", erreurs.nom)} className="champ-premium" autoComplete="name" maxLength={60}
            placeholder="Ex. : Sami Ben Ali" value={client.nom} onChange={(e) => majClient({ nom: e.target.value })} />
        </Champ>
        <Champ label="WhatsApp" id="champ-whatsapp" aide="Numéro vérifié par le code reçu à la connexion.">
          <div className="relative">
            <input id="champ-whatsapp" aria-describedby="champ-whatsapp-aide" className="champ-premium pr-28" readOnly value={profil ? formatNumero(profil.telephone) : "…"} />
            <span className="absolute right-3 top-1/2 flex -translate-y-1/2 items-center gap-1 rounded-full bg-[#25d366]/15 px-2.5 py-1 text-xs font-semibold text-[#7ee2a8]">
              <ShieldCheck className="size-3.5" aria-hidden="true" /> Vérifié
            </span>
          </div>
        </Champ>
        <div className="flex flex-col gap-1.5">
          <span className="text-[13px] font-medium text-[#d6d6d6]">Téléphone</span>
          <div className="flex min-h-[52px] items-center rounded-[14px] border border-white/10 bg-noir/40 px-4">
            <Interrupteur id="champ-meme" actif={client.memeNumero} onChange={(memeNumero) => majClient({ memeNumero })} label="Même numéro pour m'appeler" />
          </div>
        </div>
        {!client.memeNumero && (
          <Champ label="Téléphone pour vous appeler" id="champ-telephone" erreur={erreurs.telephone} className="sm:col-span-2">
            <input {...etatChamp("champ-telephone", erreurs.telephone)} className="champ-premium" type="tel" inputMode="tel" autoComplete="tel"
              placeholder="Ex. : 22 123 456" maxLength={20} value={client.telephone} onChange={(e) => majClient({ telephone: e.target.value })} />
          </Champ>
        )}
        <Champ label="Commentaire (facultatif)" id="champ-commentaire" erreur={erreurs.commentaire} className="sm:col-span-2"
          aide={`${client.commentaire.length} / ${COMMENTAIRE_MAXIMUM} · bruit, rayure à regarder, contrainte d'horaire…`}>
          <textarea {...etatChamp("champ-commentaire", erreurs.commentaire, true)} rows={3} maxLength={COMMENTAIRE_MAXIMUM}
            className="champ-premium h-auto min-h-[96px] resize-y py-3" placeholder="Ce que le garage doit savoir"
            value={client.commentaire} onChange={(e) => majClient({ commentaire: e.target.value })} />
        </Champ>
      </div>
    </div>
  );
}

/* ---------- Étape 5 : récapitulatif et envoi ---------- */

function EtapeConfirmation({
  titre, prestation, formule, optionsChoisies, nomVehicule, vehiculeConnu, categorie, etat, profil, garage, aller, categorieId, reconnuId,
  surConnexion, surVehiculeEnregistre, surConflit, surEnvoi,
}: Resume & {
  titre: React.RefObject<HTMLHeadingElement | null>; profil: Profil | null; garage: Garage | null; aller: (e: number) => void;
  categorieId: number | null; reconnuId: number | null; surConnexion: (jeton: string) => void; surVehiculeEnregistre: (id: string) => void;
  surConflit: () => void; surEnvoi: (r: Reservation) => void;
}) {
  const [erreur, setErreur] = useState<{ message: string; reseau: boolean } | null>(null);
  const [envoi, setEnvoi] = useState(false);
  const v = etat.vehicule;
  const c = etat.client;
  const whatsapp = lienWhatsApp(garage?.telephone);

  async function confirmer() {
    if (!etat.serviceId || !etat.debut || envoi) return;
    setErreur(null);
    setEnvoi(true);
    try {
      // 1. Nom du compte, s'il a changé.
      const nom = c.nom.trim();
      if (profil && nom !== profil.nom) {
        const r = await api<{ jeton: string }>("/api/client/nom", { methode: "PUT", corps: { nom } });
        surConnexion(r.jeton);
      }
      // 2. Nouvelle voiture avec immatriculation : enregistrée dans « Mes voitures » si le client l'a demandé.
      let vehiculeId = v.mode === "enregistre" ? v.vehiculeId : null;
      const immatriculation = nettoyerImmatriculation(v.immatriculation);
      if (v.mode === "nouveau" && immatriculation && v.enregistrer) {
        try {
          const cree = await api<VehiculeClient>("/api/client/vehicules", { methode: "POST", corps: { immatriculation, modele: nomVehicule } });
          vehiculeId = cree.id;
          surVehiculeEnregistre(cree.id);
        } catch (e) {
          // Déjà enregistrée : on réserve avec la description, sans bloquer le client.
          if (!(e instanceof ErreurApi && e.statut === 409)) throw e;
        }
      }
      // 3. La demande : le serveur recalcule le prix et vérifie que le créneau est encore libre.
      const r = await api<Reservation>("/api/client/reservations", {
        methode: "POST",
        corps: {
          serviceId: etat.serviceId,
          debut: etat.debut,
          vehiculeId,
          modeleVehiculeId: !vehiculeId && reconnuId ? reconnuId : null,
          vehicule: !vehiculeId && !reconnuId ? nomVehicule : null,
          categorieVehiculeId: vehiculeId || reconnuId ? categorieId : null,
          options: etat.options,
          annee: v.mode === "nouveau" && v.annee ? Number(v.annee) : null,
          immatriculation: v.mode === "nouveau" ? immatriculation || null : null,
          telephoneContact: c.memeNumero ? null : c.telephone,
          commentaire: c.commentaire.trim() || null,
        },
      });
      surEnvoi(r);
    } catch (e) {
      if (e instanceof ErreurApi && e.statut === 409) {
        setErreur({ message: `${e.message} Retour au choix du créneau…`, reseau: false });
        setTimeout(surConflit, 1800);
      } else {
        setErreur({ message: e instanceof ErreurApi ? e.message : "Envoi impossible, réessayez.", reseau: !(e instanceof ErreurApi) || e.statut === 0 || e.statut >= 500 });
      }
    } finally {
      setEnvoi(false);
    }
  }

  const sections: { titre: string; etape: number; lignes: [string, React.ReactNode][] }[] = [
    { titre: "Prestation", etape: 1, lignes: [
      ["Prestation", libellePrestation(prestation, formule)],
      ...(optionsChoisies.length ? [["Options", `${optionsChoisies.join(", ")} (prix confirmé sur place)`] as [string, string]] : []),
      ["Durée", formule ? (formule.dureeConnue ? duree(formule.dureeMinutes) : "À confirmer") : null],
    ] },
    { titre: "Véhicule", etape: 2, lignes: [
      ["Véhicule", nomVehicule],
      ...(v.mode === "nouveau" ? [["Année", v.annee] as [string, string]] : []),
      ...(v.mode === "nouveau" && nettoyerImmatriculation(v.immatriculation) ? [["Immatriculation", nettoyerImmatriculation(v.immatriculation)] as [string, string]] : []),
      ["Catégorie", categorie?.nom ?? "À confirmer par le garage"],
    ] },
    { titre: "Date et heure", etape: 3, lignes: [
      ["Date", etat.debut ? majuscule(jourLong(etat.debut)) : null],
      ["Heure", etat.debut ? heure(etat.debut) : null],
    ] },
    { titre: "Coordonnées", etape: 4, lignes: [
      ["Nom", c.nom.trim()],
      ["WhatsApp", profil ? formatNumero(profil.telephone) : null],
      ...(!c.memeNumero ? [["Téléphone", c.telephone] as [string, string]] : []),
      ...(c.commentaire.trim() ? [["Commentaire", c.commentaire.trim()] as [string, string]] : []),
    ] },
  ];

  return (
    <div>
      <TitreEtape titre={titre} sous="Vérifiez votre demande avant de l'envoyer au garage.">Récapitulatif</TitreEtape>
      <div className="grid gap-3 sm:grid-cols-2">
        {sections.map((s) => (
          <section key={s.titre} className="rounded-[20px] border border-white/10 bg-noir/40 p-4">
            <div className="mb-1 flex items-center justify-between">
              <h3 className="text-xs font-semibold uppercase tracking-[.16em] text-metal">{s.titre}</h3>
              <button type="button" onClick={() => aller(s.etape)} aria-label={`Modifier : ${s.titre}`}
                className="flex min-h-11 items-center gap-1 rounded-full px-2 text-[13px] font-semibold text-white hover:text-rouge-vif">
                <Pencil className="size-3.5" aria-hidden="true" /> Modifier
              </button>
            </div>
            <dl>
              {s.lignes.filter(([, x]) => x).map(([cle, valeur]) => (
                <div key={cle} className="flex justify-between gap-4 border-b border-white/[.07] py-2.5 text-sm last:border-0">
                  <dt className="shrink-0 text-metal">{cle}</dt>
                  <dd className="min-w-0 break-words text-right font-medium">{valeur}</dd>
                </div>
              ))}
            </dl>
          </section>
        ))}
      </div>

      <div className="mt-3 flex flex-wrap items-center justify-between gap-3 rounded-[20px] border border-white/10 bg-[linear-gradient(135deg,rgba(229,9,20,.16),rgba(8,8,8,.4)_60%)] p-4">
        <div>
          <p className="text-sm text-metal">Prix</p>
          <p className="titre text-2xl font-bold">{prixAffiche(formule, vehiculeConnu, categorie)}</p>
        </div>
        <p className="flex max-w-xs items-start gap-2 text-[13px] text-[#d0d0d0]">
          <Banknote className="mt-0.5 size-4 shrink-0 text-rouge-vif" aria-hidden="true" />
          Paiement sur place, en espèces uniquement. Le prix est confirmé avant les travaux.
        </p>
      </div>

      <p className="mt-4 text-[13px] text-metal">Votre rendez-vous sera confirmé par le garage sur WhatsApp. Jusque-là, la demande reste en attente.</p>
      {erreur && (
        <div className="mt-4">
          <MessageErreur action={erreur.reseau && whatsapp ? (
            <a href={whatsapp} target="_blank" rel="noopener noreferrer" className="flex min-h-10 items-center gap-1.5 rounded-full border border-white/20 px-3 text-[13px] font-semibold text-white">
              <MessageCircle className="size-4" aria-hidden="true" /> WhatsApp
            </a>
          ) : undefined}>{erreur.message}</MessageErreur>
        </div>
      )}

      <div className="fixed inset-x-0 bottom-0 z-30 border-t border-white/10 bg-noir/90 px-5 pb-[max(16px,env(safe-area-inset-bottom))] pt-3 backdrop-blur-xl lg:static lg:mt-8 lg:border-0 lg:bg-transparent lg:p-0 lg:backdrop-blur-none">
        <div className="mx-auto flex max-w-6xl gap-3">
          <Button variant="contour" className="border-white/20 px-5" onClick={() => history.back()} disabled={envoi}>
            <ArrowLeft className="size-4" aria-hidden="true" /><span className="max-sm:sr-only">Retour</span>
          </Button>
          <Button className="flex-1 bg-rouge-vif shadow-[0_10px_30px_-10px_rgba(229,9,20,.8)] hover:bg-[#c40812] lg:flex-none lg:px-10" onClick={confirmer} disabled={envoi} aria-busy={envoi}>
            {envoi ? <><Loader2 className="size-5 animate-spin" aria-hidden="true" /> Envoi en cours…</> : "Confirmer mon rendez-vous"}
          </Button>
        </div>
      </div>
    </div>
  );
}

/* ---------- Demande envoyée : affichée seulement après la réponse du serveur ---------- */

function Envoyee({ reservation, garage }: { reservation: Reservation; garage: Garage | null }) {
  const whatsapp = lienWhatsApp(garage?.telephone);
  const titre = useRef<HTMLHeadingElement>(null);
  useEffect(() => titre.current?.focus(), []);
  return (
    <div className="relative min-h-dvh bg-noir text-white">
      <FondReservation />
      <main className="relative z-10 mx-auto flex min-h-dvh max-w-lg flex-col justify-center px-5 py-10">
        <div className="verre-fort rounded-[28px] p-6 text-center sm:p-8">
          <svg width="96" height="96" viewBox="0 0 120 120" fill="none" aria-hidden="true" className="mx-auto">
            <circle cx="60" cy="60" r="56" stroke="rgba(255,255,255,.12)" strokeWidth="2" />
            <motion.circle cx="60" cy="60" r="46" stroke="#e50914" strokeWidth="4" transform="rotate(-90 60 60)"
              initial={{ pathLength: 0 }} animate={{ pathLength: 1 }} transition={{ duration: .8, ease: "easeOut" }} />
            <motion.path d="M40 61 L54 75 L81 46" stroke="#fff" strokeWidth="6" strokeLinecap="round" strokeLinejoin="round"
              initial={{ pathLength: 0 }} animate={{ pathLength: 1 }} transition={{ delay: .6, duration: .45 }} />
          </svg>
          <h1 ref={titre} tabIndex={-1} className="titre mt-5 text-[30px] font-bold outline-none">Demande envoyée</h1>
          <p className="mt-2 text-[15px] leading-relaxed text-[#d0d0d0]">
            Le garage a bien reçu votre demande pour <b className="text-white">{jourLong(reservation.debut)} à {heure(reservation.debut)}</b>.
            Vous recevrez la confirmation sur WhatsApp.
          </p>
          <span className="mt-4 inline-flex items-center gap-2 rounded-full bg-[#e0a33a]/15 px-3.5 py-2 text-[13px] text-[#f5d9a8]">
            <span className="size-2 rounded-full bg-[#e0a33a]" />En attente de validation du garage
          </span>
          <dl className="mt-6 rounded-[20px] border border-white/10 bg-noir/40 px-4 py-1 text-left">
            {([
              ["Prestation", reservation.service],
              ["Véhicule", [reservation.vehicule, reservation.annee, reservation.immatriculation].filter(Boolean).join(" · ")],
              ["Catégorie", reservation.categorie ?? "À confirmer"],
              ["Prix", prix(reservation.statutPrix, reservation.prixTtc)],
              ["Paiement", "Espèces, sur place"],
            ] as [string, string][]).filter(([, x]) => x).map(([cle, valeur]) => (
              <div key={cle} className="flex justify-between gap-4 border-b border-white/[.07] py-2.5 text-sm last:border-0">
                <dt className="text-metal">{cle}</dt><dd className="text-right font-medium">{valeur}</dd>
              </div>
            ))}
          </dl>
          <div className="mt-6 flex flex-col gap-2.5">
            {whatsapp && (
              <Button asChild className="bg-[#25d366] text-noir hover:bg-[#1ebe5b]">
                <a href={whatsapp} target="_blank" rel="noopener noreferrer"><MessageCircle className="size-5" aria-hidden="true" /> Écrire au garage sur WhatsApp</a>
              </Button>
            )}
            <Button asChild variant="contour" className="border-white/20"><Link href="/">Retour à l&apos;accueil</Link></Button>
            <a href="/reserver" className="mt-1 text-sm text-metal underline underline-offset-4 hover:text-white">Nouvelle réservation</a>
          </div>
        </div>
      </main>
    </div>
  );
}
