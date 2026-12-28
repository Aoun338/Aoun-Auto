"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import Image from "next/image";
import { AnimatePresence, motion } from "framer-motion";
import { Button } from "@/components/ui/button";
import { Alerte, MentionPhoto } from "@/components/communs";
import { IconeWhatsApp } from "@/components/icones";
import { BlocNotifications } from "@/components/bloc-notifications";
import { useSession } from "@/components/session";
import { api, ErreurApi } from "@/lib/api";
import { signalerAppareil, telephoneMemorise } from "@/lib/appareil";
import { etatNotifications } from "@/lib/notifications";
import { Logo, useMarque, usePhoto } from "@/components/marque";
import { useGarage } from "@/lib/use-api";
import type { Profil, ReponseCode, ReponseConnexion } from "@/lib/types";

type Etape = "numero" | "code" | "profil" | "notifications";

const aujourdhui = () => new Date().toISOString().slice(0, 10);

const champ = "h-14 w-full rounded-2xl border-[1.5px] border-[#2c2e33] bg-[#111215] px-4 text-lg text-creme placeholder:text-[#6b6e74] focus:border-rouge-clair focus:outline-none";

export default function Connexion() {
  const router = useRouter();
  const session = useSession();
  const { actif } = useGarage();
  const { nom: nomGarage } = useMarque();
  const fond = usePhoto("client-accueil", "/img/vehicules/bmw-serie-3-960.webp");
  const avecOffres = actif("offres"); // carte fidélité, anniversaire et promos
  const [etape, setEtape] = useState<Etape>("numero");
  const [telephone, setTelephone] = useState("");
  const [code, setCode] = useState("");
  const [prenom, setPrenom] = useState("");
  const [naissance, setNaissance] = useState("");
  const [naissanceConnue, setNaissanceConnue] = useState(false);
  const [nouveau, setNouveau] = useState(false);
  const [offres, setOffres] = useState(true);
  const [depuisQr, setDepuisQr] = useState(false);
  const [simulation, setSimulation] = useState<string | null>(null);
  const [erreur, setErreur] = useState<string | null>(null);
  const [envoi, setEnvoi] = useState(false);

  useEffect(() => {
    // Lu dans le navigateur : numéro déjà saisi sur ce téléphone, et arrivée par le QR code du garage.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setTelephone((t) => t || telephoneMemorise.lire());
    setDepuisQr(new URLSearchParams(window.location.search).get("depuis") === "qr");
  }, []);

  /** Fin du parcours : la carte fidélité pour qui arrive au garage, l'accueil sinon. */
  const terminer = () => router.replace(depuisQr && avecOffres ? "/fidelite" : "/");

  /** Après le profil : proposer les notifications, sauf si elles sont déjà actives ou impossibles. */
  async function apresProfil() {
    if (!avecOffres) return terminer(); // les notifications ne portent que les promos
    const etat = await etatNotifications().catch(() => "non-supporte" as const);
    if (etat === "possible" || etat === "ios-a-installer") setEtape("notifications");
    else terminer();
  }

  async function executer(action: () => Promise<void>) {
    setErreur(null);
    setEnvoi(true);
    try {
      await action();
    } catch (e) {
      setErreur(e instanceof ErreurApi ? e.message : "Une erreur est survenue.");
    } finally {
      setEnvoi(false);
    }
  }

  const demanderCode = () => executer(async () => {
    const r = await api<ReponseCode>("/api/auth/code", { methode: "POST", corps: { telephone } });
    setSimulation(r.codeSimulation);
    setEtape("code");
  });

  const verifier = () => executer(async () => {
    let r: ReponseConnexion;
    try {
      r = await api<ReponseConnexion>("/api/auth/connexion", { methode: "POST", corps: { telephone, code } });
    } catch (e) {
      if (e instanceof ErreurApi && e.statut === 401) throw new ErreurApi(401, "Code incorrect ou expiré.");
      throw e;
    }
    if (!r.roles.includes("client")) {
      throw new ErreurApi(403, "Ce numéro est celui d'un compte du garage : utilisez l'outil du gérant.");
    }
    session.connecter(r.jeton);
    telephoneMemorise.ecrire(telephone);
    void signalerAppareil();
    // Nouveau client (ou fiche incomplète) : prénom et date de naissance, pour le cadeau d'anniversaire.
    const profil = await api<Profil>("/api/client/profil");
    setPrenom(profil.nom);
    setNaissance(profil.dateNaissance ?? "");
    setNaissanceConnue(profil.dateNaissance !== null);
    setNouveau(r.nomARenseigner);
    setOffres(r.nomARenseigner ? avecOffres : profil.accepteOffres);
    if (r.nomARenseigner || (avecOffres && !profil.dateNaissance)) setEtape("profil");
    else if (depuisQr) await apresProfil();
    else terminer();
  });

  const enregistrerProfil = () => executer(async () => {
    const r = await api<{ jeton: string }>("/api/client/nom", { methode: "PUT", corps: { nom: prenom } });
    session.connecter(r.jeton);
    await api("/api/client/profil", {
      methode: "PUT",
      corps: { dateNaissance: naissanceConnue ? null : naissance || null, accepteOffres: offres },
    });
    await apresProfil();
  });

  return (
    <main className="relative mx-auto flex min-h-dvh max-w-md flex-col">
      <div className="relative h-[42dvh] min-h-72 overflow-hidden">
        <Image src={fond.src} unoptimized={fond.propre} alt="" fill priority sizes="(max-width: 448px) 100vw, 448px"
          className="object-cover object-[55%_50%]" />
        <div className="absolute inset-0 bg-gradient-to-b from-nuit/50 via-transparent to-nuit" />
        <Logo className="absolute left-5 top-5 h-12 w-auto" />
        {!fond.propre && <MentionPhoto className="absolute right-5 top-6" />}
      </div>

      <div className="-mt-10 flex flex-1 flex-col px-5 pb-10">
        <AnimatePresence mode="wait">
          <motion.form key={etape} initial={{ opacity: 0, y: 12 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: -8 }}
            transition={{ duration: .25 }} className="relative flex flex-col gap-4"
            onSubmit={(e) => {
              e.preventDefault();
              if (etape === "numero") demanderCode();
              else if (etape === "code") verifier();
              else if (etape === "profil") enregistrerProfil();
              else terminer();
            }}>
            {etape === "numero" && (
              <>
                {depuisQr ? (
                  <h1 className="titre text-[32px] font-bold leading-tight">Bienvenue au garage.<br />Votre carte fidélité en 1 minute.</h1>
                ) : (
                  <h1 className="titre text-[32px] font-bold leading-tight">Votre voiture,<br />entre de bonnes mains.</h1>
                )}
                <p className="text-[15px] text-gris">Entrez votre numéro : vous recevez un code de connexion sur WhatsApp.</p>
                <label className="flex flex-col gap-2 text-sm text-gris">Numéro de téléphone
                  <input className={champ} type="tel" inputMode="tel" autoComplete="tel" placeholder="20 123 456" required
                    value={telephone} onChange={(e) => setTelephone(e.target.value)} />
                </label>
              </>
            )}
            {etape === "code" && (
              <>
                <h1 className="titre text-[30px] font-bold leading-tight">Code reçu sur WhatsApp</h1>
                <p className="text-[15px] text-gris">Envoyé au {telephone}. <button type="button" className="font-semibold text-rouge-clair underline-offset-2 hover:underline" onClick={() => { setEtape("numero"); setCode(""); }}>Changer de numéro</button></p>
                {simulation && <p className="rounded-xl bg-carte px-3 py-2 text-sm text-gris-2">Mode test : le code est <b>{simulation}</b></p>}
                <label className="flex flex-col gap-2 text-sm text-gris">Code à 6 chiffres
                  <input className={`${champ} tracking-[.4em]`} inputMode="numeric" autoComplete="one-time-code" maxLength={6} required
                    pattern="[0-9]{6}" value={code} onChange={(e) => setCode(e.target.value.replace(/\D/g, ""))} autoFocus />
                </label>
              </>
            )}
            {etape === "profil" && (
              <>
                <h1 className="titre text-[30px] font-bold leading-tight">{nouveau ? `Bienvenue chez ${nomGarage}` : "Complétez votre carte"}</h1>
                {avecOffres && <p className="text-[15px] text-gris">Votre carte fidélité est créée. Un lavage vous attend le jour de votre anniversaire.</p>}
                <label className="flex flex-col gap-2 text-sm text-gris">Votre prénom
                  <input className={champ} autoComplete="given-name" maxLength={60} required value={prenom}
                    onChange={(e) => setPrenom(e.target.value)} autoFocus />
                </label>
                {avecOffres && !naissanceConnue && (
                  <label className="flex flex-col gap-2 text-sm text-gris">Date de naissance
                    <input className={`${champ} [color-scheme:dark]`} type="date" autoComplete="bday" min="1920-01-01" max={aujourdhui()}
                      required={nouveau} value={naissance} onChange={(e) => setNaissance(e.target.value)} />
                  </label>
                )}
                {avecOffres && <label className="flex min-h-11 items-start gap-3 text-sm text-gris-2">
                  <input type="checkbox" className="mt-0.5 size-5 shrink-0 accent-rouge" checked={offres} onChange={(e) => setOffres(e.target.checked)} />
                  Je veux recevoir les promos du garage (notification ou WhatsApp). « STOP » sur WhatsApp pour arrêter.
                </label>}
              </>
            )}
            {etape === "notifications" && (
              <>
                <h1 className="titre text-[30px] font-bold leading-tight">Ne ratez pas nos offres</h1>
                <p className="text-[15px] text-gris">Activez les notifications : les promos et votre cadeau d&apos;anniversaire arrivent directement sur ce téléphone.</p>
                <BlocNotifications compact onChange={(e) => { if (e === "actif") terminer(); }} />
              </>
            )}
            {erreur && <Alerte>{erreur}</Alerte>}
            <Button type="submit" disabled={envoi} variant={etape === "notifications" ? "contour" : "principal"}>
              {etape === "numero" && <><IconeWhatsApp /> Recevoir mon code</>}
              {etape === "code" && "Se connecter"}
              {etape === "profil" && "Continuer"}
              {etape === "notifications" && "Plus tard"}
            </Button>
          </motion.form>
        </AnimatePresence>
        {etape === "numero" && (
          <p className="mt-auto pt-8 text-center text-xs text-[#74777d]">Paiement au garage, en espèces uniquement.</p>
        )}
      </div>
    </main>
  );
}
