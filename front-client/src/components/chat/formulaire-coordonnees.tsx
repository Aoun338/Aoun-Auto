"use client";

import { useId, useState } from "react";
import { telephoneMemorise } from "@/lib/appareil";
import type { Coordonnees } from "@/lib/chat";

const champ = "w-full rounded-xl border border-ligne-2 bg-nuit px-3 text-base text-creme placeholder:text-[#85888e] focus:border-rouge-clair focus:outline-none";

/** Demande de devis ou de rappel. Un client connecté n'a pas à redonner son prénom ni son numéro. */
export function FormulaireCoordonnees({ connecte, envoi, onEnvoyer }: {
  connecte: boolean; envoi: boolean; onEnvoyer: (c: Coordonnees) => void;
}) {
  const id = useId();
  const [besoin, setBesoin] = useState("");
  const [voiture, setVoiture] = useState("");
  const [nom, setNom] = useState("");
  const [telephone, setTelephone] = useState(() => telephoneMemorise.lire());

  return (
    <form className="mt-2 flex flex-col gap-2.5 rounded-2xl border border-ligne-2 bg-carte p-3.5"
      onSubmit={(e) => {
        e.preventDefault();
        onEnvoyer({ besoin, voiture, ...(connecte ? {} : { nom, telephone }) });
      }}>
      <label htmlFor={`${id}-besoin`} className="text-[13px] font-semibold">Ce que vous voulez faire</label>
      <textarea id={`${id}-besoin`} rows={2} maxLength={1000} value={besoin} onChange={(e) => setBesoin(e.target.value)}
        placeholder="Exemple : rayures sur la portière" className={`${champ} resize-none py-2.5`} />
      <label htmlFor={`${id}-voiture`} className="text-[13px] font-semibold">Votre voiture</label>
      <input id={`${id}-voiture`} maxLength={100} value={voiture} onChange={(e) => setVoiture(e.target.value)}
        placeholder="Marque et modèle" className={`${champ} h-11`} />
      {!connecte && (
        <div className="grid grid-cols-2 gap-2.5">
          <div>
            <label htmlFor={`${id}-nom`} className="text-[13px] font-semibold">Prénom</label>
            <input id={`${id}-nom`} required maxLength={100} autoComplete="given-name" value={nom} onChange={(e) => setNom(e.target.value)}
              className={`${champ} mt-1.5 h-11`} />
          </div>
          <div>
            <label htmlFor={`${id}-tel`} className="text-[13px] font-semibold">Téléphone</label>
            <input id={`${id}-tel`} required type="tel" inputMode="tel" autoComplete="tel" value={telephone}
              onChange={(e) => setTelephone(e.target.value)} placeholder="22 123 456" className={`${champ} mt-1.5 h-11`} />
          </div>
        </div>
      )}
      <button type="submit" disabled={envoi}
        className="mt-1 h-11 cursor-pointer rounded-xl bg-creme font-semibold text-[#141517] hover:bg-white disabled:opacity-50">
        Envoyer au garage
      </button>
    </form>
  );
}
