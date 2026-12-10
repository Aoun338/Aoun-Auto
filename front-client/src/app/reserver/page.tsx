"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import Image from "next/image";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { AnimatePresence, motion } from "framer-motion";
import { Banknote, Check, Plus } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Alerte, BarreAction, Bloc, BoutonRetour, MentionPhoto, Progression } from "@/components/communs";
import { Silhouette } from "@/components/icones";
import { useClient } from "@/components/session";
import { api, ErreurApi } from "@/lib/api";
import { duree, heure, jourCourt, jourLong, majuscule, mois, numeroJour, photo, prix } from "@/lib/format";
import { useApi } from "@/lib/use-api";
import { cn } from "@/lib/utils";
import type {
  Calendrier, CatalogueReservation, CategorieVehicule, Formule, Journee, ModeleVehicule, Prestation, Reservation, VehiculeClient,
} from "@/lib/types";

/** Voiture choisie : une des siennes, un modèle de référence, ou décrite à la main. */
type Choix =
  | { type: "vehicule"; id: string; nom: string; detail: string; categorieId: number | null; photo: string | null }
  | { type: "modele"; id: number; nom: string; detail: string; categorieId: number; photo: string | null }
  | { type: "autre"; texte: string; nom: string; detail: string; categorieId: number | null; photo: null };

interface Etat {
  etape: 1 | 2 | 3 | 4;
  choix: Choix | null;
  cle: string | null;
  serviceId: number | null;
  options: number[];
  jour: string | null;
  debut: string | null;
}

const vide: Etat = { etape: 1, choix: null, cle: null, serviceId: null, options: [], jour: null, debut: null };
const CLE_BROUILLON = "aa_reservation";
const TOTAL = 4;

const glisse = {
  initial: { opacity: 0, x: 24 },
  animate: { opacity: 1, x: 0 },
  exit: { opacity: 0, x: -24 },
  transition: { duration: .25, ease: "easeOut" as const },
};

export default function Reserver() {
  const session = useClient();
  const router = useRouter();
  const [etat, setEtat] = useState<Etat>(vide);
  const [envoyee, setEnvoyee] = useState<Reservation | null>(null);

  // Les choix survivent au retour arrière et à un rechargement de la page.
  useEffect(() => {
    const brouillon = sessionStorage.getItem(CLE_BROUILLON);
    // eslint-disable-next-line react-hooks/set-state-in-effect
    if (brouillon) setEtat({ ...vide, ...JSON.parse(brouillon) });
    history.replaceState({ etape: 1 }, "");
    const surRetour = (e: PopStateEvent) => {
      const etape = (e.state?.etape ?? 1) as Etat["etape"];
      setEtat((x) => ({ ...x, etape }));
    };
    window.addEventListener("popstate", surRetour);
    return () => window.removeEventListener("popstate", surRetour);
  }, []);
  useEffect(() => {
    if (!envoyee) sessionStorage.setItem(CLE_BROUILLON, JSON.stringify(etat));
  }, [etat, envoyee]);

  const maj = useCallback((partiel: Partial<Etat>) => setEtat((x) => ({ ...x, ...partiel })), []);
  const aller = useCallback((etape: Etat["etape"]) => {
    setEtat((x) => ({ ...x, etape }));
    history.pushState({ etape }, "");
    window.scrollTo({ top: 0 });
  }, []);
  const retour = () => (etat.etape === 1 ? router.push("/") : history.back());

  const categories = useApi<CategorieVehicule[]>("/api/tarifs/categories");
  const categorieId = etat.choix?.categorieId ?? null;
  const catalogue = useApi<CatalogueReservation>(`/api/prestations${categorieId ? `?categorieId=${categorieId}` : ""}`);
  const prestation = catalogue.donnees?.prestations.find((p) => p.cle === etat.cle) ?? null;
  const formule = prestation?.formules.find((f) => f.serviceId === etat.serviceId) ?? null;
  const categorie = categories.donnees?.find((c) => c.id === categorieId) ?? null;

  if (!session.client) return <main className="mx-auto max-w-md p-5"><Bloc className="h-96" /></main>;
  if (envoyee) return <Confirmation reservation={envoyee} />;

  return (
    <main className="mx-auto min-h-dvh max-w-md pb-36">
      <header className="sticky top-0 z-20 bg-nuit/95 px-5 pb-3 pt-4 backdrop-blur">
        <div className="flex items-center justify-between">
          <BoutonRetour onClick={retour} label={etat.etape === 1 ? "Retour à l'accueil" : "Étape précédente"} />
          <span className="surtitre">Étape {etat.etape} sur {TOTAL}</span>
          <span className="w-11" />
        </div>
        <div className="mt-4"><Progression etape={etat.etape} total={TOTAL} /></div>
      </header>

      <AnimatePresence mode="wait">
        <motion.div key={etat.etape} {...glisse}>
          {etat.etape === 1 && (
            <EtapeVehicule etat={etat} maj={maj} categories={categories.donnees} />
          )}
          {etat.etape === 2 && (
            <EtapePrestation etat={etat} maj={maj} aller={aller} catalogue={catalogue.donnees} erreur={catalogue.erreur} categorie={categorie} />
          )}
          {etat.etape === 3 && etat.serviceId && (
            <EtapeCreneau etat={etat} maj={maj} prestation={prestation} formule={formule} />
          )}
          {etat.etape === 4 && (
            <EtapeRecap etat={etat} prestation={prestation} formule={formule} categorie={categorie}
              options={catalogue.donnees?.options.filter((o) => etat.options.includes(o.id)).map((o) => o.nom) ?? []}
              surConflit={() => { maj({ debut: null }); aller(3); }}
              surEnvoi={(r) => { sessionStorage.removeItem(CLE_BROUILLON); setEnvoyee(r); window.scrollTo({ top: 0 }); }} />
          )}
        </motion.div>
      </AnimatePresence>

      {etat.etape < 4 && (
        <BarreAction>
          <div className="min-w-0 flex-1">
            <p className="truncate text-sm font-semibold">
              {etat.etape === 1 && (etat.choix?.nom ?? "Choisissez votre voiture")}
              {etat.etape === 2 && (prestation ? `${prestation.nom} · ${etat.choix?.nom}` : "Choisissez une prestation")}
              {etat.etape === 3 && (etat.debut ? majuscule(jourLong(etat.debut)) : "Choisissez un créneau")}
            </p>
            <p className="truncate text-xs text-gris">
              {etat.etape === 1 && (etat.choix ? (categorie ? `Gabarit ${categorie.nom}` : "Gabarit à confirmer par le garage") : "Marque et modèle")}
              {etat.etape === 2 && (formule ? `${formule.dureeConnue ? duree(formule.dureeMinutes) : "Durée à confirmer"} · ${prix(formule.statutPrix, formule.prixTtc)}` : `Tarifs ${categorie?.nom ?? ""}`)}
              {etat.etape === 3 && etat.debut && formule && `${heure(etat.debut)} → ${heure(new Date(new Date(etat.debut).getTime() + formule.dureeMinutes * 60000).toISOString())}`}
            </p>
          </div>
          <Button className="px-7" disabled={
            (etat.etape === 1 && !etat.choix) ||
            (etat.etape === 2 && !etat.serviceId) ||
            (etat.etape === 3 && !etat.debut)}
            onClick={() => aller((etat.etape + 1) as Etat["etape"])}>
            Continuer
          </Button>
        </BarreAction>
      )}
    </main>
  );
}

/* ---------- Étape 1 : la voiture ; l'appli en déduit le gabarit ---------- */

const champ = "h-12 w-full rounded-[14px] border-[1.5px] border-[#2c2e33] bg-[#111215] px-3.5 text-[15px] text-creme focus:border-rouge-clair focus:outline-none";
const AUTRE = "__autre";

function EtapeVehicule({ etat, maj, categories }: { etat: Etat; maj: (p: Partial<Etat>) => void; categories: CategorieVehicule[] | null }) {
  const vehicules = useApi<VehiculeClient[]>("/api/client/vehicules");
  const modeles = useApi<ModeleVehicule[]>("/api/tarifs/modeles");
  const [ouvert, setOuvert] = useState(etat.choix?.type === "modele" || etat.choix?.type === "autre");
  const [marque, setMarque] = useState(etat.choix?.type === "modele" ? modeles.donnees?.find((m) => m.id === (etat.choix as { id: number }).id)?.marque ?? "" : etat.choix?.type === "autre" ? AUTRE : "");
  const [texte, setTexte] = useState(etat.choix?.type === "autre" ? etat.choix.texte : "");
  const [immat, setImmat] = useState("");
  const [erreur, setErreur] = useState<string | null>(null);
  const [envoi, setEnvoi] = useState(false);

  // Sans voiture enregistrée, le formulaire est ouvert d'emblée.
  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    if (vehicules.donnees?.length === 0) setOuvert(true);
  }, [vehicules.donnees]);
  // Le modèle déjà choisi retrouve sa marque une fois la liste chargée.
  useEffect(() => {
    if (etat.choix?.type === "modele" && !marque && modeles.donnees) {
      const id = etat.choix.id;
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setMarque(modeles.donnees.find((m) => m.id === id)?.marque ?? "");
    }
  }, [modeles.donnees, etat.choix, marque]);

  const marques = useMemo(() => Array.from(new Set((modeles.donnees ?? []).map((m) => m.marque))).sort((a, b) => a.localeCompare(b, "fr")), [modeles.donnees]);
  const modelesMarque = (modeles.donnees ?? []).filter((m) => m.marque === marque).sort((a, b) => a.modele.localeCompare(b.modele, "fr", { numeric: true }));
  const categorie = categories?.find((c) => c.id === etat.choix?.categorieId) ?? null;
  const choisir = (choix: Choix | null) => maj({ choix, cle: null, serviceId: null, options: [], jour: null, debut: null });

  function choisirModele(valeur: string) {
    if (valeur === AUTRE) {
      setMarque(AUTRE);
      choisir(texte.trim() ? autre(texte) : null);
      return;
    }
    const m = modeles.donnees?.find((x) => String(x.id) === valeur);
    if (m) choisir({ type: "modele", id: m.id, nom: `${m.marque} ${m.modele}`, detail: "Votre voiture", categorieId: m.categorieVehiculeId, photo: m.photo });
  }
  const autre = (t: string): Choix => ({ type: "autre", texte: t.trim(), nom: t.trim(), detail: "Votre voiture", categorieId: null, photo: null });

  async function enregistrer() {
    if (!etat.choix || etat.choix.type === "vehicule") return;
    setErreur(null);
    setEnvoi(true);
    try {
      // Le serveur reconnaît le modèle et fixe lui-même le gabarit.
      const v = await api<VehiculeClient>("/api/client/vehicules", { methode: "POST", corps: { immatriculation: immat, modele: etat.choix.nom } });
      vehicules.recharger();
      setOuvert(false);
      setImmat("");
      choisir({ type: "vehicule", id: v.id, nom: v.modele ?? v.immatriculation, detail: v.immatriculation, categorieId: v.categorieVehiculeId, photo: v.photo });
    } catch (e) {
      setErreur(e instanceof ErreurApi ? e.message : "Enregistrement impossible.");
    } finally {
      setEnvoi(false);
    }
  }

  return (
    <div className="px-5">
      <h1 className="titre mt-3 text-[30px] font-bold leading-tight">Quelle voiture amenez-vous ?</h1>
      <p className="mt-2 text-sm text-gris">Indiquez sa marque et son modèle : l&apos;appli en déduit le gabarit, qui fixe le prix.</p>

      {(vehicules.chargement || (vehicules.donnees?.length ?? 0) > 0) && (
        <>
          <h2 className="surtitre mb-2.5 mt-6">Mes voitures</h2>
          <div className="flex flex-col gap-2.5" role="radiogroup" aria-label="Mes voitures">
            {vehicules.chargement && <Bloc className="h-24" />}
            {vehicules.donnees?.map((v) => (
              <CarteVoiture key={v.id} actif={etat.choix?.type === "vehicule" && etat.choix.id === v.id}
                photo={v.photo} nom={v.modele ?? v.immatriculation} detail={v.immatriculation} badge={v.categorie ?? "Gabarit à confirmer"} silhouette={v.silhouette}
                onClick={() => { setOuvert(false); choisir({ type: "vehicule", id: v.id, nom: v.modele ?? v.immatriculation, detail: v.immatriculation, categorieId: v.categorieVehiculeId, photo: v.photo }); }} />
            ))}
          </div>
        </>
      )}

      <section className={cn("mt-5 rounded-[20px] border-[1.5px] p-4", ouvert ? "border-ligne bg-carte" : "border-dashed border-ligne-2")}>
        <button type="button" className="titre flex w-full items-center gap-2 text-left text-[17px] font-semibold" aria-expanded={ouvert}
          onClick={() => setOuvert((o) => !o)}>
          <Plus className="size-5" aria-hidden="true" /> {(vehicules.donnees?.length ?? 0) > 0 ? "Une autre voiture" : "Votre voiture"}
        </button>
        {ouvert && (
          <div className="mt-4 flex flex-col gap-3">
            <label className="flex flex-col gap-1.5 text-xs text-gris">Marque
              <select className={champ} value={marque} onChange={(e) => { setMarque(e.target.value); if (e.target.value === AUTRE) choisirModele(AUTRE); else if (etat.choix?.type !== "vehicule") choisir(null); }}>
                <option value="" disabled>Choisir la marque</option>
                {marques.map((m) => <option key={m} value={m}>{m}</option>)}
                <option value={AUTRE}>Autre marque</option>
              </select>
            </label>
            {marque && marque !== AUTRE && (
              <label className="flex flex-col gap-1.5 text-xs text-gris">Modèle
                <select className={champ} value={etat.choix?.type === "modele" ? String(etat.choix.id) : etat.choix?.type === "autre" ? AUTRE : ""}
                  onChange={(e) => choisirModele(e.target.value)}>
                  <option value="" disabled>Choisir le modèle</option>
                  {modelesMarque.map((m) => <option key={m.id} value={m.id}>{m.modele}</option>)}
                  <option value={AUTRE}>Mon modèle n&apos;est pas dans la liste</option>
                </select>
              </label>
            )}
            {(marque === AUTRE || etat.choix?.type === "autre") && (
              <label className="flex flex-col gap-1.5 text-xs text-gris">Marque et modèle
                <input className={champ} placeholder="Ex. : Peugeot 5008" maxLength={100} value={texte} autoFocus
                  onChange={(e) => { setTexte(e.target.value); choisir(e.target.value.trim() ? autre(e.target.value) : null); }} />
              </label>
            )}
            {etat.choix && etat.choix.type !== "vehicule" && (
              <>
                <label className="flex flex-col gap-1.5 text-xs text-gris">Immatriculation (facultatif, pour la retrouver la prochaine fois)
                  <input className={`${champ} uppercase`} placeholder="123 TU 4567" maxLength={30} value={immat} onChange={(e) => setImmat(e.target.value)} />
                </label>
                {immat.trim() && <Button variant="contour" size="moyen" disabled={envoi} onClick={enregistrer}>Enregistrer dans mes voitures</Button>}
                {erreur && <Alerte>{erreur}</Alerte>}
              </>
            )}
          </div>
        )}
      </section>

      {etat.choix && (
        <motion.section key={`${etat.choix.nom}-${etat.choix.categorieId}`} initial={{ opacity: 0, y: 10 }} animate={{ opacity: 1, y: 0 }}
          className="mt-5 flex items-center gap-4 rounded-[20px] border border-rouge/50 bg-rouge/10 p-4" aria-live="polite">
          <span className="grid h-14 w-20 shrink-0 place-items-center rounded-[14px] bg-nuit text-creme">
            <Silhouette type={categorie?.silhouette ?? "berline"} />
          </span>
          <div>
            <p className="surtitre">Gabarit</p>
            {categorie ? (
              <>
                <p className="titre mt-0.5 text-xl font-bold">{categorie.nom}</p>
                <p className="text-[13px] text-gris-2">Déterminé par l&apos;appli pour {etat.choix.nom}. Les prix suivants sont ceux de ce gabarit.</p>
              </>
            ) : (
              <>
                <p className="titre mt-0.5 text-xl font-bold">À confirmer</p>
                <p className="text-[13px] text-gris-2">Le garage confirmera le gabarit de cette voiture, et donc son prix.</p>
              </>
            )}
          </div>
        </motion.section>
      )}
      <p className="mt-3 text-[11px] text-[#74777d]">Photos d&apos;illustration</p>
    </div>
  );
}

function CarteVoiture({ actif, photo: base, nom, detail, badge, silhouette, onClick }: {
  actif: boolean; photo: string | null; nom: string; detail: string; badge: string | null; silhouette: string | null; onClick: () => void;
}) {
  const src = photo(base);
  return (
    <motion.button type="button" role="radio" aria-checked={actif} onClick={onClick} whileTap={{ scale: .985 }}
      className={cn("flex w-full items-center gap-3.5 rounded-[20px] border-[1.5px] bg-carte py-2 pl-2 pr-3.5 text-left transition-[border-color,box-shadow]",
        actif ? "border-rouge shadow-[0_0_0_3px_rgba(200,16,46,.22)]" : "border-ligne hover:border-ligne-2")}>
      <span className="relative grid h-[78px] w-[120px] shrink-0 place-items-center overflow-hidden rounded-[14px] bg-[#111215] text-gris">
        {src ? <Image src={src} alt="" fill sizes="120px" className="object-cover" /> : <Silhouette type={silhouette ?? "berline"} />}
      </span>
      <span className="min-w-0 flex-1">
        <span className="titre block truncate text-[17px] font-semibold">{nom}</span>
        <span className="mt-0.5 block truncate text-xs text-gris">{detail}</span>
        {badge && <span className={cn("mt-1.5 inline-block rounded-full px-2.5 py-0.5 text-[11px] font-semibold", actif ? "bg-rouge text-white" : "bg-ligne text-gris-2")}>{badge}</span>}
      </span>
      <span aria-hidden="true" className={cn("grid size-6 shrink-0 place-items-center rounded-full", actif ? "bg-rouge" : "border-[1.5px] border-[#4a4d53]")}>
        {actif && <Check className="size-3.5" strokeWidth={3} />}
      </span>
    </motion.button>
  );
}

/* ---------- Étape 2 : la prestation, aux prix du gabarit ---------- */

function EtapePrestation({ etat, maj, aller, catalogue, erreur, categorie }: {
  etat: Etat; maj: (p: Partial<Etat>) => void; aller: (e: Etat["etape"]) => void;
  catalogue: CatalogueReservation | null; erreur: string | null; categorie: CategorieVehicule | null;
}) {
  const choisie = catalogue?.prestations.find((p) => p.cle === etat.cle);
  const choisirPrestation = (p: Prestation) => {
    const seule = p.formules.length === 1 ? p.formules[0].serviceId : null;
    maj({ cle: p.cle, serviceId: seule, options: [], jour: null, debut: null });
  };
  const src = photo(etat.choix?.photo);

  return (
    <div className="px-5">
      <h1 className="titre mt-3 text-[30px] font-bold leading-tight">Choisissez la prestation</h1>
      <button type="button" onClick={() => aller(1)}
        className="mt-4 flex w-full items-center gap-3 rounded-[18px] border border-ligne bg-carte py-2 pl-2 pr-3.5 text-left">
        <span className="relative grid h-12 w-[72px] shrink-0 place-items-center overflow-hidden rounded-xl bg-[#111215] text-gris">
          {src ? <Image src={src} alt="" fill sizes="72px" className="object-cover" /> : <Silhouette type={categorie?.silhouette ?? "berline"} />}
        </span>
        <span className="flex-1">
          <b className="block text-[15px]">{etat.choix?.nom}</b>
          <span className="text-xs text-gris">{categorie ? "Tarifs du gabarit " : "Gabarit à confirmer : prix à confirmer"}</span>{categorie && <span className="text-xs font-semibold text-rose">{categorie.nom}</span>}
        </span>
        <span className="text-[13px] font-semibold text-rouge-clair">Changer</span>
      </button>

      {erreur && <div className="mt-4"><Alerte>{erreur}</Alerte></div>}
      <div className="mt-5 grid grid-cols-2 gap-3">
        {!catalogue && Array.from({ length: 6 }, (_, i) => <Bloc key={i} className="h-52" />)}
        {catalogue?.prestations.map((p) => {
          const actif = p.cle === etat.cle;
          const f = p.formules;
          const etiquette = !p.reservable ? "Sur WhatsApp" : f.length === 1 ? prix(f[0].statutPrix, f[0].prixTtc) : prixMini(f);
          return (
            <motion.button key={p.cle} type="button" aria-pressed={actif} disabled={!p.reservable} whileTap={{ scale: .98 }}
              onClick={() => choisirPrestation(p)}
              className={cn("relative overflow-hidden rounded-[18px] border-[1.5px] bg-carte text-left transition-[border-color,box-shadow]",
                actif ? "border-rouge shadow-[0_0_0_3px_rgba(200,16,46,.22)]" : "border-ligne hover:border-ligne-2", !p.reservable && "opacity-55")}>
              <Image src={photo(p.photo)!} alt="" width={480} height={270} className="h-[100px] w-full object-cover" />
              {actif && <span aria-hidden="true" className="absolute left-2.5 top-2.5 grid size-6 place-items-center rounded-full bg-rouge"><Check className="size-3.5" strokeWidth={3} /></span>}
              <span className="block px-3 pb-3 pt-2.5">
                <span className="titre block text-[15px] font-semibold leading-snug">{p.nom}</span>
                <span className="mb-2 mt-0.5 block text-xs text-gris">{dureesDe(f)}</span>
                <span className="inline-block whitespace-nowrap rounded-full bg-ligne px-2 py-0.5 text-[11px] font-semibold text-gris-2">{etiquette}</span>
              </span>
            </motion.button>
          );
        })}
      </div>
      <p className="mt-2.5 text-[11px] text-[#74777d]">Photos d&apos;illustration · les prix viennent de la grille du garage</p>

      {choisie && (
        <motion.section initial={{ opacity: 0, y: 10 }} animate={{ opacity: 1, y: 0 }} className="mt-5 rounded-[20px] border border-ligne bg-carte p-4">
          <p className="surtitre mb-1.5">{choisie.nom}</p>
          <p className="mb-3 text-[13px] text-gris">{choisie.description}</p>
          {choisie.formules.length > 1 && (
            <div className="flex flex-col gap-2" role="radiogroup" aria-label="Formule">
              {choisie.formules.map((f) => {
                const actif = f.serviceId === etat.serviceId;
                return (
                  <button key={f.serviceId} type="button" role="radio" aria-checked={actif}
                    onClick={() => maj({ serviceId: f.serviceId, jour: null, debut: null })}
                    className={cn("flex min-h-[60px] items-center gap-3 rounded-[14px] px-3.5 py-2.5 text-left transition-colors",
                      actif ? "bg-creme text-[#141517]" : "border-[1.5px] border-[#2c2e33] text-creme hover:border-ligne-2")}>
                    <span className="flex-1">
                      <b className="block text-[15px]">{f.nom}</b>
                      <span className={cn("text-xs", actif ? "text-[#5a5d63]" : "text-gris")}>{f.dureeConnue ? duree(f.dureeMinutes) : "Durée à confirmer"}</span>
                    </span>
                    <span className="text-[13px] font-bold">{prix(f.statutPrix, f.prixTtc)}</span>
                  </button>
                );
              })}
            </div>
          )}
          {choisie.optionsPossibles && (catalogue?.options.length ?? 0) > 0 && (
            <>
              <p className="surtitre mb-2.5 mt-4">Options <span className="normal-case tracking-normal font-medium">· prix confirmé sur place</span></p>
              <div className="flex flex-wrap gap-2">
                {catalogue!.options.map((o) => {
                  const actif = etat.options.includes(o.id);
                  return (
                    <button key={o.id} type="button" aria-pressed={actif}
                      onClick={() => maj({ options: actif ? etat.options.filter((x) => x !== o.id) : [...etat.options, o.id] })}
                      className={cn("h-10 rounded-full px-3.5 text-[13px] font-semibold transition-colors",
                        actif ? "bg-rouge text-white" : "border-[1.5px] border-[#2c2e33] hover:border-ligne-2")}>
                      {actif && "✓ "}{o.nom}
                    </button>
                  );
                })}
              </div>
            </>
          )}
        </motion.section>
      )}
    </div>
  );
}

function dureesDe(f: Formule[]) {
  const connues = f.filter((x) => x.dureeConnue).map((x) => x.dureeMinutes);
  if (connues.length === 0) return "Durée à confirmer";
  const [min, max] = [Math.min(...connues), Math.max(...connues)];
  return min === max ? duree(min) : `${duree(min)} à ${duree(max)}`;
}

function prixMini(f: Formule[]) {
  const prixFixes = f.filter((x) => x.statutPrix === "Prix" && x.prixTtc != null).map((x) => x.prixTtc!);
  if (prixFixes.length === 0) return f.every((x) => x.statutPrix === "SurDevis") ? "Sur devis" : "Prix à confirmer";
  return `Dès ${prix("Prix", Math.min(...prixFixes))}`;
}

/* ---------- Étape 3 : le jour et l'heure, créneaux réels ---------- */

function EtapeCreneau({ etat, maj, prestation, formule }: {
  etat: Etat; maj: (p: Partial<Etat>) => void; prestation: Prestation | null; formule: Formule | null;
}) {
  const calendrier = useApi<Calendrier>(`/api/client/disponibilites?serviceId=${etat.serviceId}`);
  const jours = calendrier.donnees?.jours ?? [];
  const jour = etat.jour ?? jours.find((j) => !j.ferme && j.libres > 0)?.jour ?? null;
  const journee = useApi<Journee>(jour ? `/api/client/creneaux?serviceId=${etat.serviceId}&jour=${jour}` : null);

  useEffect(() => {
    if (!etat.jour && jour) maj({ jour });
  }, [etat.jour, jour, maj]);

  const creneaux = journee.donnees?.jour === jour ? journee.donnees.creneaux : [];
  const matin = creneaux.filter((c) => Number(heure(c.debut).slice(0, 2)) < 12);
  const apresMidi = creneaux.filter((c) => Number(heure(c.debut).slice(0, 2)) >= 12);
  const fermes = jours.filter((j) => j.ferme).map((j) => majuscule(jourCourt(j.jour)));
  const src = photo(etat.choix?.photo, 960);

  return (
    <div className="px-5">
      <section className="relative mt-3 h-[120px] overflow-hidden rounded-[20px] bg-carte">
        {src && <Image src={src} alt="" fill sizes="448px" className="object-cover object-[50%_45%]" />}
        <div className="absolute inset-0 bg-[linear-gradient(90deg,rgba(11,12,14,.95)_0%,rgba(11,12,14,.55)_60%,rgba(11,12,14,.2)_100%)]" />
        <div className="absolute inset-y-0 left-4 flex flex-col justify-center">
          <p className="surtitre">{etat.choix?.nom}</p>
          <p className="titre mt-1 text-xl font-semibold">{prestation?.nom}</p>
          <p className="mt-0.5 text-[13px] text-gris-2">{formule && (formule.dureeConnue ? `Durée estimée ${duree(formule.dureeMinutes)}` : "Durée à confirmer")}</p>
        </div>
      </section>

      <h1 className="titre mb-3 mt-6 text-[26px] font-bold">{jour ? majuscule(mois(jour)) : "Choisissez un jour"}</h1>
      {calendrier.erreur && <Alerte>{calendrier.erreur}</Alerte>}
      <div className="-mx-5 flex snap-x scroll-px-5 gap-2 overflow-x-auto px-5 pb-1 [scrollbar-width:none]" role="radiogroup" aria-label="Jour">
        {calendrier.chargement && Array.from({ length: 6 }, (_, i) => <Bloc key={i} className="h-[78px] w-[58px] shrink-0" />)}
        {jours.map((j) => {
          const actif = j.jour === jour;
          const indispo = j.ferme || j.libres === 0;
          return (
            <button key={j.jour} type="button" role="radio" aria-checked={actif} disabled={indispo}
              aria-label={`${jourCourt(j.jour)} ${numeroJour(j.jour)}${j.ferme ? ", fermé" : j.libres === 0 ? ", complet" : ""}`}
              onClick={() => maj({ jour: j.jour, debut: null })}
              className={cn("flex h-[78px] w-[58px] shrink-0 snap-start flex-col items-center justify-center gap-0.5 rounded-[18px] border-[1.5px] transition-colors",
                actif ? "border-rouge bg-rouge" : "border-ligne bg-carte hover:border-ligne-2", indispo && "opacity-40")}>
              <small className={cn("text-[11px] uppercase tracking-wide", actif ? "text-[#ffd5db]" : "text-gris")}>{jourCourt(j.jour)}</small>
              <b className={cn("titre text-[22px]", indispo && "line-through")}>{numeroJour(j.jour)}</b>
            </button>
          );
        })}
      </div>
      {fermes.length > 0 && <p className="mt-2.5 text-xs text-gris">Fermé : {Array.from(new Set(fermes)).join(", ")}</p>}

      <div className="mt-6 flex items-center justify-between">
        <h2 className="titre text-lg font-semibold">Matin</h2>
        <span className="flex items-center gap-1.5 text-xs text-gris">
          <i className="size-3 rounded border-[1.5px] border-ligne-2" />libre
          <i className="pris ml-2 size-3 rounded" />pris
        </span>
      </div>
      <Grille creneaux={matin} choisi={etat.debut} chargement={journee.chargement && !!jour} onChoisir={(debut) => maj({ debut })} />
      <h2 className="titre mb-3 mt-6 text-lg font-semibold">Après-midi</h2>
      <Grille creneaux={apresMidi} choisi={etat.debut} chargement={journee.chargement && !!jour} onChoisir={(debut) => maj({ debut })} />
    </div>
  );
}

function Grille({ creneaux, choisi, chargement, onChoisir }: { creneaux: { debut: string; libre: boolean }[]; choisi: string | null; chargement: boolean; onChoisir: (d: string) => void }) {
  if (chargement) return <Bloc className="mt-3 h-28" />;
  if (creneaux.length === 0) return <p className="mt-3 text-sm text-gris">Aucun créneau.</p>;
  return (
    <div className="mt-3 grid grid-cols-4 gap-2" role="radiogroup">
      {creneaux.map((c) => {
        const actif = c.debut === choisi;
        return (
          <button key={c.debut} type="button" role="radio" aria-checked={actif} disabled={!c.libre}
            aria-label={c.libre ? heure(c.debut) : `${heure(c.debut)} déjà pris`} onClick={() => onChoisir(c.debut)}
            className={cn("h-12 rounded-[14px] border-[1.5px] text-[15px] font-semibold transition-colors",
              actif ? "border-creme bg-creme text-[#141517]" : c.libre ? "border-ligne-2 bg-carte hover:border-gris" : "pris border-transparent text-[#6b6e74] line-through")}>
            {heure(c.debut)}
          </button>
        );
      })}
    </div>
  );
}

/* ---------- Étape 4 : récapitulatif et envoi ---------- */

function EtapeRecap({ etat, prestation, formule, categorie, options, surConflit, surEnvoi }: {
  etat: Etat; prestation: Prestation | null; formule: Formule | null; categorie: CategorieVehicule | null; options: string[];
  surConflit: () => void; surEnvoi: (r: Reservation) => void;
}) {
  const [erreur, setErreur] = useState<string | null>(null);
  const [envoi, setEnvoi] = useState(false);
  const src = photo(etat.choix?.photo, 960);

  async function envoyer() {
    if (!etat.choix || !etat.serviceId || !etat.debut) return;
    setErreur(null);
    setEnvoi(true);
    const c = etat.choix;
    try {
      const r = await api<Reservation>("/api/client/reservations", {
        methode: "POST",
        corps: {
          serviceId: etat.serviceId,
          debut: etat.debut,
          vehiculeId: c.type === "vehicule" ? c.id : null,
          modeleVehiculeId: c.type === "modele" ? c.id : null,
          vehicule: c.type === "autre" ? c.texte : null,
          categorieVehiculeId: c.categorieId,
          options: etat.options,
        },
      });
      surEnvoi(r);
    } catch (e) {
      if (e instanceof ErreurApi && e.statut === 409) {
        setErreur(e.message);
        setTimeout(surConflit, 1600);
      } else {
        setErreur(e instanceof ErreurApi ? e.message : "Envoi impossible, réessayez.");
      }
    } finally {
      setEnvoi(false);
    }
  }

  const lignes: [string, React.ReactNode][] = [
    ["Véhicule", etat.choix?.nom],
    ["Gabarit", categorie?.nom ?? "À confirmer par le garage"],
    ["Prestation", formule && prestation && prestation.formules.length > 1 ? formule.nom : prestation?.nom],
    ...(options.length ? [["Options", options.join(", ")] as [string, React.ReactNode]] : []),
    ["Date", etat.debut && majuscule(jourLong(etat.debut))],
    ["Heure", etat.debut && `${heure(etat.debut)}${formule?.dureeConnue ? ` · durée ${duree(formule.dureeMinutes)}` : ""}`],
    ["Prix", <span key="p">{prix(formule?.statutPrix, formule?.prixTtc)}{options.length > 0 && <span className="block text-xs font-medium text-gris">+ options, prix confirmé sur place</span>}</span>],
  ];

  return (
    <div>
      <section className="relative -mt-2 h-[220px] overflow-hidden">
        {src && <Image src={src} alt="" fill sizes="448px" className="object-cover" />}
        <div className="absolute inset-0 bg-[linear-gradient(180deg,rgba(11,12,14,.3)_0%,rgba(11,12,14,.1)_35%,#0b0c0e_100%)]" />
        {src && <MentionPhoto className="absolute right-5 top-4" />}
        <h1 className="titre absolute inset-x-5 bottom-4 text-[30px] font-bold leading-tight">Vérifiez votre demande</h1>
      </section>
      <div className="px-5">
        <dl className="rounded-[20px] border border-ligne bg-carte px-4 py-1">
          {lignes.map(([cle, valeur]) => (
            <div key={cle} className="flex justify-between gap-4 border-b border-ligne py-3 text-sm last:border-0">
              <dt className="text-gris">{cle}</dt>
              <dd className="text-right font-semibold">{valeur}</dd>
            </div>
          ))}
        </dl>

        <div className="mt-3.5 flex items-start gap-3.5 rounded-[20px] border border-[#4a1520] bg-[linear-gradient(135deg,#2a0910_0%,#17181b_70%)] p-4">
          <Banknote className="size-[30px] shrink-0 text-rouge-clair" strokeWidth={1.6} aria-hidden="true" />
          <div>
            <p className="font-semibold">Paiement sur place, en espèces uniquement</p>
            <p className="mt-1 text-[13px] leading-relaxed text-gris">Pas de carte, pas de TPE, pas de paiement en ligne. Le prix vous est confirmé avant les travaux.</p>
          </div>
        </div>
        <p className="mx-0.5 mt-4 text-[13px] leading-relaxed text-gris">Le garage valide votre demande et vous envoie la confirmation sur WhatsApp.</p>
        {erreur && <div className="mt-4"><Alerte>{erreur}</Alerte></div>}
      </div>

      <BarreAction>
        <Button variant="contour" className="px-5" onClick={() => history.back()}>Retour</Button>
        <Button className="flex-1" disabled={envoi} onClick={envoyer}>{envoi ? "Envoi…" : "Envoyer la demande"}</Button>
      </BarreAction>
    </div>
  );
}

/* ---------- Demande envoyée : affichée seulement après la réponse du serveur ---------- */

function Confirmation({ reservation }: { reservation: Reservation }) {
  return (
    <main className="mx-auto flex min-h-dvh max-w-md flex-col items-center bg-[radial-gradient(120%_60%_at_50%_0%,#2a0910_0%,#0b0c0e_60%)] px-6 pb-8 pt-24 text-center">
      <svg width="120" height="120" viewBox="0 0 120 120" fill="none" aria-hidden="true">
        <circle cx="60" cy="60" r="56" stroke="#2c2e33" strokeWidth="2" />
        <motion.circle cx="60" cy="60" r="46" stroke="#c8102e" strokeWidth="4" transform="rotate(-90 60 60)"
          initial={{ pathLength: 0 }} animate={{ pathLength: 1 }} transition={{ duration: .8, ease: "easeOut" }} />
        <motion.path d="M40 61 L54 75 L81 46" stroke="#f5f3ef" strokeWidth="6" strokeLinecap="round" strokeLinejoin="round"
          initial={{ pathLength: 0 }} animate={{ pathLength: 1 }} transition={{ delay: .6, duration: .45 }} />
      </svg>
      <motion.div initial={{ opacity: 0, y: 10 }} animate={{ opacity: 1, y: 0 }} transition={{ delay: .5 }} className="flex w-full flex-col items-center">
        <h1 className="titre mt-7 text-[32px] font-bold">Demande envoyée</h1>
        <p className="mt-3 max-w-[310px] text-[15px] leading-relaxed text-[#c9c7c2]">
          Le garage a reçu votre demande pour <b className="text-creme">{jourLong(reservation.debut)} à {heure(reservation.debut)}</b>. Vous recevez la confirmation sur WhatsApp.
        </p>
        <div className="mt-7 w-full rounded-[20px] border border-ligne bg-carte p-4 text-left">
          <p className="titre font-semibold">{reservation.service}</p>
          <p className="mt-0.5 text-[13px] text-gris">{[reservation.vehicule, reservation.categorie, prix(reservation.statutPrix, reservation.prixTtc), "espèces sur place"].filter(Boolean).join(" · ")}</p>
        </div>
        <span className="mt-3 inline-flex items-center gap-2 rounded-full bg-[#9a5b00]/20 px-3.5 py-2 text-[13px] text-[#f5d9a8]">
          <span className="size-2 rounded-full bg-[#e0a33a]" />En attente de validation du garage
        </span>
      </motion.div>
      <div className="mt-auto flex w-full flex-col gap-2.5 pt-10">
        <Button asChild><Link href="/">Retour à l&apos;accueil</Link></Button>
        <Button asChild variant="contour"><a href="/reserver">Nouvelle réservation</a></Button>
      </div>
    </main>
  );
}
