"use client";

import { useState, useSyncExternalStore } from "react";
import Image from "next/image";
import Link from "next/link";
import { ArrowRight, Clock, MapPin, Plus, Sparkles, UserRound } from "lucide-react";
import { Button } from "@/components/ui/button";
import { MentionPhoto, NavBas } from "@/components/communs";
import { IconeWhatsApp } from "@/components/icones";
import { iconesPrestations } from "@/components/icones-prestations";
import { Chargement, FOND_MOBILE, MessageErreur } from "@/components/reservation/decor";
import { adresseConnue, conditionsOffre, etatOuverture, gainOffre, horaires, nomDitLeGain } from "@/lib/accueil-public";
import { photo } from "@/lib/format";
import { lienConnexion } from "@/lib/navigation";
import type { CatalogueReservation, Garage, OffrePublique, Prestation } from "@/lib/types";
import { lienWhatsApp, useApi } from "@/lib/use-api";
import { cn } from "@/lib/utils";

const largeur = "mx-auto w-full max-w-7xl px-5 lg:px-10";
const rouge = "rounded-full bg-rouge-vif hover:bg-[#c40812]";
const verre = "rounded-full border border-white/25 bg-noir/40 text-white backdrop-blur-md hover:border-white/50 hover:bg-noir/60";

const ancres = [
  { href: "#services", nom: "Services" },
  { href: "#offres", nom: "Offres" },
  { href: "#deroulement", nom: "Déroulement" },
  { href: "#contact", nom: "Contact" },
];

/** Page d'accueil visible sans connexion. Prestations, offres et coordonnées viennent de la base du garage. */
export function AccueilPublic({ attente }: { attente: boolean }) {
  const garage = useApi<Garage>("/api/garage");
  const offres = useApi<OffrePublique[]>("/api/offres");
  const catalogue = useApi<CatalogueReservation>("/api/prestations");
  const sansOffre = offres.donnees?.length === 0 || offres.erreur !== null;
  const whatsapp = lienWhatsApp(garage.donnees?.telephone);

  return (
    <div data-page-publique data-attente={attente} className="min-h-dvh bg-noir text-white">
      <a href="#contenu" className="sr-only z-50 rounded-full bg-white px-4 py-3 font-semibold text-noir focus:not-sr-only focus:fixed focus:left-4 focus:top-4">
        Aller au contenu
      </a>
      <EnTete garage={garage.donnees} ancres={sansOffre ? ancres.filter((a) => a.href !== "#offres") : ancres} />
      <main id="contenu">
        <Ouverture garage={garage.donnees} />
        {!sansOffre && <Offres offres={offres.donnees} />}
        <Services catalogue={catalogue.donnees} erreur={catalogue.erreur} recharger={catalogue.recharger} whatsapp={whatsapp} />
        <Deroulement />
        <Questions />
        <Contact garage={garage.donnees} whatsapp={whatsapp} />
      </main>
      <PiedDePage />
      <NavBas visiteur className="lg:hidden" />
    </div>
  );
}

function EnTete({ ancres, garage }: { garage: Garage | null; ancres: { href: string; nom: string }[] }) {
  return (
    <header className="fixed inset-x-0 top-0 z-40 border-b border-white/[.07] bg-noir/70 pt-[env(safe-area-inset-top)] backdrop-blur-xl">
      <div className={cn(largeur, "flex h-14 items-center gap-3 lg:h-20")}>
        <a href="#contenu" className="mr-auto flex min-h-11 items-center">
          <Image src="/logo/aoun-auto-logo-fond-sombre.svg" alt="Aoun Auto" width={132} height={40} priority unoptimized className="h-9 w-auto lg:h-11" />
        </a>
        <nav aria-label="Sections de la page" className="mr-4 hidden lg:block">
          <ul className="flex">
            {ancres.map((a) => (
              <li key={a.href}><a href={a.href} className="flex min-h-11 items-center px-4 text-[15px] text-[#d6d6d6] hover:text-white">{a.nom}</a></li>
            ))}
          </ul>
        </nav>
        <Ouverte garage={garage} />
        <Link href="/connexion" className="hidden h-11 items-center justify-center gap-2 rounded-full border border-white/20 px-4 text-[15px] font-medium hover:border-white/50 lg:flex">
          <UserRound className="size-[18px]" strokeWidth={1.8} aria-hidden="true" />
          Espace client
        </Link>
        <Button asChild className={cn(rouge, "h-11 px-5 text-[15px] max-lg:hidden")}><Link href="/reserver">Réserver</Link></Button>
      </div>
    </header>
  );
}

const chaqueMinute = (rappel: () => void) => {
  const minuterie = window.setInterval(rappel, 60_000);
  return () => window.clearInterval(minuterie);
};

/** « Ouvert · ferme à 18 h », calculé avec les horaires du garage et l'heure de Tunis. */
function Ouverte({ garage }: { garage: Garage | null }) {
  const minute = useSyncExternalStore(chaqueMinute, () => Math.floor(Date.now() / 60_000), () => 0);
  if (!garage || !minute) return null;
  const { ouvert, texte } = etatOuverture(garage, new Date(minute * 60_000));
  return (
    <p className="flex items-center gap-2 text-[13px] font-medium text-[#d6d6d6] lg:hidden">
      <span aria-hidden="true" className={cn("size-2 rounded-full", ouvert ? "bg-[#3ccf7e]" : "bg-[#e0a33a]")} />{texte}
    </p>
  );
}

function Ouverture({ garage }: { garage: Garage | null }) {
  const h = garage && horaires(garage);
  const adresse = adresseConnue(garage?.adresse);
  return (
    <section className="relative isolate flex min-h-[min(calc(100svh-68px),680px)] lg:min-h-[min(100svh,860px)] flex-col justify-end overflow-hidden">
      <div className="absolute inset-x-0 top-0 -z-10 h-[62%] lg:left-auto lg:h-full lg:w-[72%]">
        <Image src={FOND_MOBILE} alt="Polissage du capot d'une voiture noire" fill priority sizes="(min-width: 1024px) 72vw, 100vw" quality={75}
          className="object-cover object-[70%_40%] lg:object-[60%_45%]" />
        <div className="absolute inset-0 bg-[linear-gradient(180deg,rgba(8,8,8,.5)_0%,rgba(8,8,8,0)_30%,rgba(8,8,8,.25)_60%,#080808_100%)]" />
        <div className="absolute inset-0 hidden bg-[linear-gradient(90deg,#080808_0%,rgba(8,8,8,.82)_24%,rgba(8,8,8,.1)_62%,rgba(8,8,8,.25)_100%)] lg:block" />
      </div>
      <MentionPhoto className="absolute right-5 top-[calc(68px+env(safe-area-inset-top))] lg:right-10 lg:top-24" />
      <div className={cn(largeur, "pb-7 pt-[38svh] lg:pb-16 lg:pt-40")}>
        <h1 className="titre max-w-[13ch] text-[clamp(2.25rem,1.35rem+4vw,4.5rem)] font-bold leading-[1.02] tracking-[-.02em]">
          Lavage, detailing, mécanique. <span className="block whitespace-nowrap text-[#ff3b45]">Un seul garage.</span>
        </h1>
        <p className="mt-4 max-w-[46ch] text-base leading-relaxed text-[#d6d6d6] lg:text-xl lg:leading-relaxed">
          Choisissez votre prestation et votre créneau en ligne. Un message WhatsApp vous prévient quand la voiture est prête.
        </p>
        <div className="mt-6 flex gap-3">
          <Button asChild className={cn(rouge, "max-sm:flex-1 sm:px-8")}>
            <Link href="/reserver">Réserver <ArrowRight className="size-[18px]" aria-hidden="true" /></Link>
          </Button>
          <Button asChild variant="contour" className={cn(verre, "max-sm:flex-1 sm:px-8")}><a href="#services">Services</a></Button>
        </div>
        {/* Hauteur réservée : la page ne saute pas quand les horaires arrivent. */}
        <ul className="mt-5 flex min-h-6 flex-wrap max-lg:text-sm gap-x-7 gap-y-2 text-[15px] text-[#d0d0d0]">
          {h && <li className="flex items-center gap-2"><Clock className="size-4 text-metal" aria-hidden="true" />{h.heures}, {h.fermeture.toLowerCase()}</li>}
          {adresse && <li className="flex items-center gap-2"><MapPin className="size-4 text-metal" aria-hidden="true" />{adresse}</li>}
        </ul>
      </div>
    </section>
  );
}

function TitreSection({ children, sous }: { children: React.ReactNode; sous?: React.ReactNode }) {
  return (
    <div>
      <h2 className="titre text-balance text-[clamp(1.85rem,1.4rem+2vw,3.25rem)] font-bold leading-[1.08] tracking-[-.015em]">{children}</h2>
      {sous && <p className="mt-3 max-w-[58ch] text-base leading-relaxed text-[#bdbdbd] lg:text-lg">{sous}</p>}
    </div>
  );
}

function Offres({ offres }: { offres: OffrePublique[] | null }) {
  return (
    <section id="offres" className="scroll-mt-20 border-y border-white/[.07] bg-[#101012] py-9 lg:py-20">
      <div className={largeur}>
        <TitreSection>Offres du moment</TitreSection>
        <div className={cn("mt-5 grid gap-4 lg:mt-10", (offres?.length ?? 0) > 1 && "md:grid-cols-2")}>
          {!offres && <Chargement className="h-56" />}
          {offres?.map((o) => <CarteOffre key={o.id} offre={o} seule={offres.length === 1} />)}
        </div>
      </div>
    </section>
  );
}

function CarteOffre({ offre, seule }: { offre: OffrePublique; seule: boolean }) {
  const carte = offre.declencheur === "CumulPassages" && offre.nombrePassages ? offre.nombrePassages : null;
  const conditions = conditionsOffre(offre);
  const nomSeul = nomDitLeGain(offre);
  return (
    <article className={cn("flex flex-col gap-6 rounded-[24px] border border-[#e50914]/35 bg-[linear-gradient(120deg,#2a090c_0%,#160a0b_55%,#121214_100%)] p-5 sm:p-8",
      seule && "lg:flex-row lg:items-center lg:justify-between lg:gap-12 lg:p-10")}>
      <div className="min-w-0">
        <h3>
          {!nomSeul && <span className="block text-base font-semibold text-[#ffb3b7]">{offre.nom}</span>}
          <span className="titre mt-1 block text-balance text-[32px] font-bold leading-tight tracking-tight lg:text-[42px]">{nomSeul ? offre.nom : gainOffre(offre)}</span>
        </h3>
        {offre.description && <p className="mt-2 text-base text-[#dcdcdc]">{offre.description}</p>}
        {conditions.length > 0 && <p className="mt-2 text-sm text-[#b5b0b0]">{conditions.join(" · ")}</p>}
      </div>
      <div className={cn("mt-auto flex flex-col gap-6", seule && "lg:mt-0 lg:items-end")}>
        {carte && carte <= 12 && (
          <div className="flex flex-wrap gap-1.5 lg:gap-2" aria-hidden="true">
            {Array.from({ length: carte }, (_, i) => (
              <span key={i} className="grid size-9 place-items-center rounded-full border border-white/25 text-sm font-semibold text-[#d0d0d0] lg:size-12">{i + 1}</span>
            ))}
            <span className="grid h-9 place-items-center rounded-full bg-rouge-vif px-3.5 text-sm font-semibold lg:h-12">Offert</span>
          </div>
        )}
        <Button asChild variant="clair" size="moyen" className={cn("self-start rounded-full px-6", seule && "lg:self-auto")}>
          <Link href={carte ? lienConnexion("/fidelite") : "/reserver"}>{carte ? "Obtenir ma carte" : "Réserver"}</Link>
        </Button>
      </div>
    </article>
  );
}

const familles = [
  { cle: null, nom: "Tout" },
  { cle: "Lavage", nom: "Lavage" },
  { cle: "Detailing", nom: "Detailing" },
  { cle: "Mecanique", nom: "Mécanique" },
];

function Services({ catalogue, erreur, recharger, whatsapp }: {
  catalogue: CatalogueReservation | null; erreur: string | null; recharger: () => void; whatsapp?: string;
}) {
  const [famille, setFamille] = useState<string | null>(null);
  const reservables = catalogue?.prestations.filter((p) => p.reservable) ?? [];
  const visibles = reservables.filter((p) => !famille || p.poste === famille);
  const utiles = familles.filter((f) => !f.cle || reservables.some((p) => p.poste === f.cle));

  return (
    <section id="services" className="scroll-mt-14 py-10 lg:scroll-mt-20 lg:py-24">
      <div className={largeur}>
        <div className="flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
          <TitreSection sous="Le prix dépend de la taille de votre voiture. Il s'affiche pendant la réservation, ou le garage vous le confirme.">
            De quoi votre voiture a-t-elle besoin ?
          </TitreSection>
          {utiles.length > 2 && (
            <div role="group" aria-label="Filtrer les services" className="-mx-5 flex shrink-0 gap-1.5 sm:gap-2 overflow-x-auto px-5 [scrollbar-width:none] lg:mx-0 lg:px-0">
              {utiles.map((f) => (
                <button key={f.nom} type="button" aria-pressed={famille === f.cle} onClick={() => setFamille(f.cle)}
                  className={cn("min-h-11 shrink-0 cursor-pointer rounded-full border px-3.5 text-[15px] font-medium transition-colors sm:px-5",
                    famille === f.cle ? "border-white bg-white text-noir" : "border-white/20 text-[#d6d6d6] hover:border-white/50")}>
                  {f.nom}
                </button>
              ))}
            </div>
          )}
        </div>

        <div className="mt-5 lg:mt-10">
          {erreur && (
            <MessageErreur action={<Button size="moyen" variant="contour" className="h-11 border-white/20" onClick={recharger}>Réessayer</Button>}>
              {erreur}{whatsapp && <> Vous pouvez aussi <a href={whatsapp} target="_blank" rel="noopener noreferrer" className="font-semibold text-white underline">écrire au garage sur WhatsApp</a>.</>}
            </MessageErreur>
          )}
          <ul className="grid grid-cols-2 gap-3 lg:grid-cols-12 lg:gap-4">
            {!catalogue && !erreur && Array.from({ length: 4 }, (_, i) => <li key={i} className="lg:col-span-6"><Chargement className="h-52 lg:h-80" /></li>)}
            {visibles.map((p, i) => <CarteService key={p.cle} prestation={p} rang={i} total={visibles.length} />)}
          </ul>
          <p className="mt-4 text-xs text-metal">Photos d&apos;illustration.</p>
        </div>
      </div>
    </section>
  );
}

/** Mosaïque : deux cartes par ligne, large puis étroite, en alternance ; une dernière carte seule prend toute la ligne. */
function CarteService({ prestation, rang, total }: { prestation: Prestation; rang: number; total: number }) {
  const Icone = iconesPrestations[prestation.cle] ?? Sparkles;
  const seule = rang === total - 1 && total % 2 === 1;
  const large = seule || rang % 4 === 0 || rang % 4 === 3;
  const src = photo(prestation.photo, 960);
  return (
    <li className={cn(seule ? "col-span-2 lg:col-span-12" : large ? "lg:col-span-7" : "lg:col-span-5")}>
      <Link href={`/prestations/${encodeURIComponent(prestation.cle)}`}
        className="group relative flex h-44 flex-col justify-end overflow-hidden rounded-[22px] border border-white/10 bg-[#121214] p-4 transition-[border-color,transform] active:scale-[.98] hover:border-white/30 lg:h-[340px] lg:p-7">
        {src && <Image src={src} alt="" fill sizes={seule ? "100vw" : "(min-width: 1024px) 58vw, 50vw"} className="object-cover transition-transform duration-700 ease-out group-hover:scale-[1.03]" />}
        <span className="absolute inset-0 bg-[linear-gradient(180deg,rgba(8,8,8,0)_30%,rgba(8,8,8,.55)_62%,rgba(8,8,8,.94)_100%)]" />
        <span className="relative flex items-end justify-between gap-3">
          <span className="min-w-0">
            <Icone className="size-6 text-[#ff3b45] lg:size-7" strokeWidth={1.8} aria-hidden="true" />
            <span className="titre mt-2 block text-[17px] font-semibold leading-tight lg:text-[28px]">{prestation.nom}</span>
            <span className={cn("mt-2 max-w-[46ch] text-[15px] leading-snug text-[#d6d6d6]", seule ? "block" : "hidden lg:block")}>{prestation.description}</span>
          </span>
          <span aria-hidden="true" className="grid size-9 shrink-0 place-items-center rounded-full bg-rouge-vif max-[359px]:hidden lg:size-12">
            <ArrowRight className="size-4 lg:size-5" strokeWidth={2.2} />
          </span>
        </span>
      </Link>
    </li>
  );
}

/** Photo libre de droits, créditée sur /credits. */
const PHOTO_BANDEAU = "/img/accueil/porsche-911-rouge.webp";

const etapes = [
  ["Vous choisissez", "La prestation, votre voiture et un créneau libre."],
  ["Le garage confirme", "Votre demande est vérifiée, puis confirmée sur WhatsApp."],
  ["On s'occupe de la voiture", "Vous suivez son avancement depuis votre espace client."],
  ["Elle est prête", "Un message WhatsApp vous prévient. Vous payez en la récupérant."],
];

function Deroulement() {
  return (
    <section id="deroulement" className="scroll-mt-16 border-t border-white/[.07] pb-8 lg:scroll-mt-20 lg:pb-24">
      {/* Bandeau : la voiture sur toute la largeur, le titre posé en bas sur le dégradé. */}
      <div className="relative isolate flex h-[230px] flex-col justify-end overflow-hidden sm:h-[480px] lg:h-[680px]">
        <Image src={PHOTO_BANDEAU} alt="Porsche 911 rouge, phares allumés dans le noir" fill sizes="100vw" quality={75} className="-z-10 object-cover object-[62%_40%]" />
        <div className="absolute inset-0 -z-10 bg-[linear-gradient(180deg,#080808_0%,rgba(8,8,8,0)_22%,rgba(8,8,8,.1)_55%,#080808_100%)]" />
        <MentionPhoto className="absolute right-5 top-5 lg:right-10 lg:top-8" />
        <div className={cn(largeur, "pb-3")}><TitreSection>Comment ça se passe</TitreSection></div>
      </div>
      <div className={largeur}>
        <ol className="mt-4 grid gap-x-8 lg:mt-12 lg:grid-cols-4">
          {etapes.map(([titre, texte], i) => (
            <li key={titre} className="flex gap-4 border-t border-white/15 py-4 lg:block lg:pb-0">
              <span aria-hidden="true" className="titre w-8 shrink-0 text-[28px] font-bold leading-none text-[#ff3b45]">{i + 1}</span>
              <div className="lg:mt-6">
                <h3 className="titre text-lg font-semibold lg:text-xl">{titre}</h3>
                <p className="mt-0.5 text-[15px] leading-relaxed lg:mt-1.5 lg:text-base text-[#bdbdbd]">{texte}</p>
              </div>
            </li>
          ))}
        </ol>
      </div>
    </section>
  );
}

const questions = [
  ["Quelle est la différence entre un lavage et un detailing ?", "Le lavage enlève la saleté. Le detailing va plus loin : la voiture est nettoyée en profondeur, puis la peinture ou l'habitacle sont remis en état."],
  ["Combien ça coûte ?", "Le prix dépend de la prestation et de la taille de la voiture. Indiquez votre modèle pendant la réservation : le prix s'affiche, ou le garage vous le confirme avant le rendez-vous."],
  ["Mon rendez-vous est-il confirmé tout de suite ?", "Non. Vous envoyez une demande, le garage la vérifie, puis vous recevez la réponse sur WhatsApp."],
  ["Comment je paie ?", "Au garage, en espèces, quand vous récupérez la voiture. Rien n'est demandé en ligne."],
  ["Pourquoi me demander mon numéro ?", "Il remplace le mot de passe : vous recevez un code de connexion sur WhatsApp. Il sert aussi à vous prévenir quand la voiture est prête."],
];

function Questions() {
  return (
    <section className="border-t border-white/[.07] py-10 lg:py-24">
      <div className={cn(largeur, "grid gap-5 lg:grid-cols-[5fr_7fr] lg:gap-16")}>
        <TitreSection>Questions fréquentes</TitreSection>
        <div className="border-b border-white/15">
          {questions.map(([question, reponse]) => (
            <details key={question} className="group border-t border-white/15">
              <summary className="flex min-h-14 cursor-pointer list-none items-center justify-between gap-5 py-3 text-base font-semibold lg:text-xl [&::-webkit-details-marker]:hidden">
                {question}
                <Plus className="size-5 shrink-0 text-[#ff3b45] transition-transform group-open:rotate-45" aria-hidden="true" />
              </summary>
              <p className="max-w-[62ch] pb-6 pr-10 text-base leading-relaxed text-[#bdbdbd]">{reponse}</p>
            </details>
          ))}
        </div>
      </div>
    </section>
  );
}

function Contact({ garage, whatsapp }: { garage: Garage | null; whatsapp?: string }) {
  const h = garage && horaires(garage);
  const adresse = adresseConnue(garage?.adresse);
  return (
    <section id="contact" className="scroll-mt-20 border-t border-white/[.07] bg-[#101012] py-10 lg:py-24">
      <div className={cn(largeur, "flex flex-col gap-7 lg:flex-row lg:items-end lg:justify-between")}>
        <div>
          <TitreSection>Prenez rendez-vous</TitreSection>
          <dl className="mt-6 grid gap-5 text-base sm:grid-cols-2 sm:gap-x-14">
            {h && <div><dt className="text-sm text-metal">Horaires</dt><dd className="mt-1 text-lg">{h.heures}<br />{h.fermeture}</dd></div>}
            {adresse && (
              <div><dt className="text-sm text-metal">Adresse</dt>
                <dd className="mt-1 text-lg">{adresse}
                  {garage?.lienGoogleMaps && <><br /><a href={garage.lienGoogleMaps} target="_blank" rel="noopener noreferrer" className="inline-flex min-h-11 items-center text-base font-semibold underline underline-offset-4">Ouvrir dans Google Maps</a></>}
                </dd>
              </div>
            )}
          </dl>
        </div>
        <div className="flex flex-col gap-3 sm:flex-row">
          <Button asChild className={cn(rouge, "sm:px-8")}><Link href="/reserver">Réserver <ArrowRight className="size-[18px]" aria-hidden="true" /></Link></Button>
          {whatsapp && (
            <Button asChild variant="contour" className={cn(verre, "sm:px-8")}>
              <a href={whatsapp} target="_blank" rel="noopener noreferrer"><IconeWhatsApp /> Écrire sur WhatsApp</a>
            </Button>
          )}
        </div>
      </div>
    </section>
  );
}

function PiedDePage() {
  return (
    <footer className="border-t border-white/[.07] pb-[calc(88px+env(safe-area-inset-bottom))] pt-4 lg:pb-6 lg:pt-6 text-sm text-metal">
      <div className={cn(largeur, "flex flex-wrap items-center justify-between gap-x-6")}>
        <p>Aoun Auto · Lavage, detailing et mécanique rapide</p>
        <div className="flex gap-6">
          <Link href="/connexion" className="flex min-h-11 items-center hover:text-white">Espace client</Link>
          <Link href="/credits" className="flex min-h-11 items-center hover:text-white">Crédits photos</Link>
        </div>
      </div>
    </footer>
  );
}
