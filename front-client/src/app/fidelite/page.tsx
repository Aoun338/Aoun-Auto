"use client";

import Link from "next/link";
import { motion } from "framer-motion";
import { Check } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Alerte, Bloc, BoutonRetour, NavBas, Page } from "@/components/communs";
import { useClient } from "@/components/session";
import { montant } from "@/lib/format";
import { useApi } from "@/lib/use-api";
import type { AccueilClient } from "@/lib/types";

const date = (iso: string) => new Intl.DateTimeFormat("fr-FR", { day: "numeric", month: "long", timeZone: "Africa/Tunis" }).format(new Date(iso));
const postes: Record<string, string> = { Lavage: "Lavage", Detailing: "Detailing", Mecanique: "Mécanique" };

export default function Fidelite() {
  const session = useClient();
  const accueil = useApi<AccueilClient>("/api/client/accueil", session.client);
  const d = accueil.donnees;

  return (
    <Page>
      <header className="flex items-center justify-between px-5 pt-4">
        <BoutonRetour href="/" label="Retour à l'accueil" />
        <span className="surtitre">Fidélité</span>
        <span className="w-11" />
      </header>
      <h1 className="titre mx-5 mt-5 text-[30px] font-bold leading-tight">Votre carte lavage</h1>

      <div className="px-5">
        {accueil.erreur && <div className="mt-4"><Alerte>{accueil.erreur}</Alerte></div>}
        {accueil.chargement && <Bloc className="mt-5 h-60" />}
        {d && d.cartes.length === 0 && (
          <p className="mt-5 rounded-[20px] border border-ligne bg-carte p-5 text-sm text-gris">Pas encore de carte fidélité : elle démarre à votre premier lavage payé au garage.</p>
        )}
        {d?.cartes.map((c) => {
          const reste = Math.max(0, c.sur - c.tampons);
          return (
            <motion.section key={c.offreId} initial={{ opacity: 0, y: 14, rotateX: 8 }} animate={{ opacity: 1, y: 0, rotateX: 0 }} transition={{ duration: .5 }}
              className="relative mt-5 overflow-hidden rounded-[26px] border border-[#4a1520] bg-[radial-gradient(130%_90%_at_100%_0%,#5a0b18_0%,#24070d_45%,#141518_100%)] p-5">
              <svg width="220" height="220" viewBox="0 0 220 220" fill="none" aria-hidden="true" className="absolute -bottom-16 -right-12 opacity-[.14]">
                <circle cx="110" cy="110" r="100" stroke="#f5f3ef" strokeWidth="2" /><circle cx="110" cy="110" r="70" stroke="#f5f3ef" strokeWidth="2" /><circle cx="110" cy="110" r="40" stroke="#f5f3ef" strokeWidth="2" />
              </svg>
              <div className="flex items-center justify-between">
                {/* eslint-disable-next-line @next/next/no-img-element -- logo SVG léger, sans optimisation */}
                <img src="/logo/aoun-auto-logo-blanc.svg" alt="Aoun Auto" width={104} height={32} className="h-8 w-auto" />
                <span className="text-xs text-[#f2c9d0]">{c.nom}</span>
              </div>
              <p className="titre mt-6 text-[46px] font-extrabold leading-none">{c.tampons}<span className="text-[22px] font-semibold text-[#d8a9b1]"> / {c.sur} lavages</span></p>
              <p className="mt-2 text-sm text-[#f2c9d0]">{reste === 0 ? "Votre prochain lavage est offert" : `Encore ${reste} lavage${reste > 1 ? "s" : ""} payé${reste > 1 ? "s" : ""} et le suivant est offert`}</p>
              <div className="mt-5 grid gap-2" style={{ gridTemplateColumns: `repeat(${c.sur + 1}, minmax(0, 1fr))` }} role="img"
                aria-label={`${c.tampons} tampons sur ${c.sur}, le lavage suivant est offert`}>
                {Array.from({ length: c.sur }, (_, i) => (
                  <motion.span key={i} initial={{ scale: .6, opacity: 0 }} animate={{ scale: 1, opacity: 1 }} transition={{ delay: .3 + i * .08, type: "spring" }}
                    className={i < c.tampons ? "grid aspect-square place-items-center rounded-full bg-creme text-rouge" : "aspect-square rounded-full border-2 border-dashed border-creme/40"}>
                    {i < c.tampons && <Check className="size-5" strokeWidth={2.6} />}
                  </motion.span>
                ))}
                <span className="grid aspect-square place-items-center rounded-full bg-rouge text-center text-[10px] font-bold leading-tight">{c.sur + 1}e<br />offert</span>
              </div>
            </motion.section>
          );
        })}
        {d && d.cartes.length > 0 && (
          <p className="mx-0.5 mt-3 text-[13px] leading-relaxed text-gris">Un tampon par lavage payé, ajouté par le garage à la récupération.</p>
        )}

        {d && d.visites.length > 0 && (
          <>
            <h2 className="titre mb-3 mt-6 text-xl font-bold">Vos visites</h2>
            <ul className="rounded-[20px] border border-ligne bg-carte px-4">
              {d.visites.map((v, i) => (
                <li key={i} className="flex items-center gap-3 border-b border-ligne py-3 last:border-0">
                  <div className="flex-1">
                    <p className="font-semibold">{postes[v.poste] ?? v.poste}</p>
                    <p className="mt-0.5 text-xs text-gris">{date(v.payeeLe)}{v.avantage ? ` · ${v.avantage}` : ""}</p>
                  </div>
                  <span className="text-[13px] font-semibold text-gris-2">{montant(v.montant)}</span>
                </li>
              ))}
            </ul>
          </>
        )}
        <Button asChild className="mt-5 w-full"><Link href="/reserver">Réserver le prochain lavage</Link></Button>
      </div>
      <NavBas />
    </Page>
  );
}
