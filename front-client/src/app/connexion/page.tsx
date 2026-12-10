"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import Image from "next/image";
import { AnimatePresence, motion } from "framer-motion";
import { Button } from "@/components/ui/button";
import { Alerte, MentionPhoto } from "@/components/communs";
import { IconeWhatsApp } from "@/components/icones";
import { useSession } from "@/components/session";
import { api, ErreurApi } from "@/lib/api";
import type { ReponseCode, ReponseConnexion } from "@/lib/types";

type Etape = "numero" | "code" | "prenom";

const champ = "h-14 w-full rounded-2xl border-[1.5px] border-[#2c2e33] bg-[#111215] px-4 text-lg text-creme placeholder:text-[#6b6e74] focus:border-rouge-clair focus:outline-none";

export default function Connexion() {
  const router = useRouter();
  const session = useSession();
  const [etape, setEtape] = useState<Etape>("numero");
  const [telephone, setTelephone] = useState("");
  const [code, setCode] = useState("");
  const [prenom, setPrenom] = useState("");
  const [simulation, setSimulation] = useState<string | null>(null);
  const [erreur, setErreur] = useState<string | null>(null);
  const [envoi, setEnvoi] = useState(false);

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
    if (r.nomARenseigner) setEtape("prenom");
    else router.replace("/");
  });

  const enregistrerPrenom = () => executer(async () => {
    const r = await api<{ jeton: string }>("/api/client/nom", { methode: "PUT", corps: { nom: prenom } });
    session.connecter(r.jeton);
    router.replace("/");
  });

  return (
    <main className="relative mx-auto flex min-h-dvh max-w-md flex-col">
      <div className="relative h-[42dvh] min-h-72 overflow-hidden">
        <Image src="/img/vehicules/bmw-serie-3-960.webp" alt="" fill priority sizes="(max-width: 448px) 100vw, 448px"
          className="object-cover object-[55%_50%]" />
        <div className="absolute inset-0 bg-gradient-to-b from-nuit/50 via-transparent to-nuit" />
        <div className="absolute left-5 top-5 flex items-center gap-2.5">
          <span className="titre grid size-[34px] place-items-center rounded-[10px] bg-rouge text-sm font-extrabold">AA</span>
          <span className="titre text-[15px] font-bold tracking-[.12em]">AOUN <span className="font-medium text-gris">AUTO</span></span>
        </div>
        <MentionPhoto className="absolute right-5 top-6" />
      </div>

      <div className="-mt-10 flex flex-1 flex-col px-5 pb-10">
        <AnimatePresence mode="wait">
          <motion.form key={etape} initial={{ opacity: 0, y: 12 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: -8 }}
            transition={{ duration: .25 }} className="relative flex flex-col gap-4"
            onSubmit={(e) => { e.preventDefault(); if (etape === "numero") demanderCode(); else if (etape === "code") verifier(); else enregistrerPrenom(); }}>
            {etape === "numero" && (
              <>
                <h1 className="titre text-[32px] font-bold leading-tight">Votre voiture,<br />entre de bonnes mains.</h1>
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
            {etape === "prenom" && (
              <>
                <h1 className="titre text-[30px] font-bold leading-tight">Bienvenue chez Aoun Auto</h1>
                <p className="text-[15px] text-gris">Comment doit-on vous appeler ?</p>
                <label className="flex flex-col gap-2 text-sm text-gris">Votre prénom
                  <input className={champ} autoComplete="given-name" maxLength={60} required value={prenom}
                    onChange={(e) => setPrenom(e.target.value)} autoFocus />
                </label>
              </>
            )}
            {erreur && <Alerte>{erreur}</Alerte>}
            <Button type="submit" disabled={envoi}>
              {etape === "numero" && <><IconeWhatsApp /> Recevoir mon code</>}
              {etape === "code" && "Se connecter"}
              {etape === "prenom" && "Continuer"}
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
