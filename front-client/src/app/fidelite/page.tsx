"use client";

import Link from "next/link";
import { motion } from "framer-motion";
import { Check } from "lucide-react";
import { Button } from "@/components/ui/button";
import { useEffect, useState } from "react";
import { Alerte, Bloc, BoutonRetour, ModuleEteint, NavBas, Page } from "@/components/communs";
import { BlocNotifications } from "@/components/bloc-notifications";
import { BlocOffres } from "@/components/bloc-offres";
import { CarteMembre } from "@/components/carte-membre";
import { useClient } from "@/components/session";
import { api, ErreurApi } from "@/lib/api";
import { estInstallee, estIos } from "@/lib/appareil";
import { montant } from "@/lib/format";
import { useApi, useGarage } from "@/lib/use-api";
import type { AccueilClient, CarteMembre as CarteMembreDto } from "@/lib/types";

const date = (iso: string) => new Intl.DateTimeFormat("fr-FR", { day: "numeric", month: "long", timeZone: "Africa/Tunis" }).format(new Date(iso));

export default function Fidelite() {
  const session = useClient();
  const accueil = useApi<AccueilClient>("/api/client/accueil", session.client);
  const membre = useApi<CarteMembreDto>("/api/client/carte", session.client);
  const { garage, actif } = useGarage();
  const d = accueil.donnees;
  const m = membre.donnees;
  const [iphone, setIphone] = useState<{ ios: boolean; installee: boolean } | null>(null);
  const [wallet, setWallet] = useState<{ envoi: boolean; erreur: string | null }>({ envoi: false, erreur: null });

  useEffect(() => {
    // Lu dans le navigateur seulement, après le premier rendu.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setIphone({ ios: estIos(), installee: estInstallee() });
  }, []);

  async function ajouterGoogleWallet() {
    setWallet({ envoi: true, erreur: null });
    try {
      const { lien } = await api<{ lien: string }>("/api/client/wallet/google", { methode: "POST" });
      window.location.href = lien;
    } catch (e) {
      setWallet({ envoi: false, erreur: e instanceof ErreurApi ? e.message : "Google Wallet est indisponible pour le moment." });
    }
  }

  if (!actif("offres")) return <ModuleEteint titre="Pas de carte fidélité">Ce garage ne propose pas de carte fidélité pour le moment.</ModuleEteint>;

  return (
    <Page>
      <header className="flex items-center justify-between px-5 pt-4">
        <BoutonRetour href="/" label="Retour à l'accueil" />
        <span className="surtitre">Fidélité</span>
        <span className="w-11" />
      </header>
      <h1 className="titre mx-5 mt-5 text-[30px] font-bold leading-tight">Votre carte fidélité</h1>

      <div className="px-5">
        {(accueil.erreur || membre.erreur) && <div className="mt-4"><Alerte>{accueil.erreur ?? membre.erreur}</Alerte></div>}
        {membre.chargement && <Bloc className="mt-5 aspect-[1.586]" />}
        {m && (
          <div className="mt-5">
            <CarteMembre numero={m.numero} nom={m.nom} membreDepuis={m.membreDepuis} tampons={d?.cartes[0]?.tampons} sur={d?.cartes[0]?.sur} />
          </div>
        )}
        {m?.googleWallet && iphone && !iphone.ios && (
          <>
            <button type="button" onClick={ajouterGoogleWallet} disabled={wallet.envoi}
              className="mt-4 flex h-14 w-full items-center justify-center gap-3 rounded-full bg-black text-[15px] font-medium text-white ring-1 ring-[#3c4043] hover:bg-[#202124] disabled:opacity-50">
              <IconeGoogleWallet /> Ajouter à Google Wallet
            </button>
            {wallet.erreur && <div className="mt-3"><Alerte>{wallet.erreur}</Alerte></div>}
          </>
        )}
        {iphone?.ios && !iphone.installee && (
          <p className="mt-4 rounded-[20px] border border-ligne bg-carte p-4 text-sm text-gris">
            Sur iPhone : touchez Partager puis « Sur l&apos;écran d&apos;accueil » pour garder votre carte à portée de main.
          </p>
        )}
        {accueil.chargement && <Bloc className="mt-5 h-40" />}
        {d && d.cartes.length === 0 && (
          <p className="mt-5 rounded-[20px] border border-ligne bg-carte p-5 text-sm text-gris">Pas encore de carte fidélité : elle démarre à votre premier lavage payé au garage.</p>
        )}
        {d?.cartes.map((c) => {
          const reste = Math.max(0, c.sur - c.tampons);
          return (
            <motion.section key={c.offreId} initial={{ opacity: 0, y: 14, rotateX: 8 }} animate={{ opacity: 1, y: 0, rotateX: 0 }} transition={{ duration: .5 }}
              className="relative mt-6 overflow-hidden rounded-[26px] border border-rouge/35 bg-[radial-gradient(130%_90%_at_100%_0%,color-mix(in_srgb,var(--color-rouge)_42%,#0b0c0e)_0%,color-mix(in_srgb,var(--color-rouge)_15%,#0b0c0e)_45%,#141518_100%)] p-5">
              <svg width="220" height="220" viewBox="0 0 220 220" fill="none" aria-hidden="true" className="absolute -bottom-16 -right-12 opacity-[.14]">
                <circle cx="110" cy="110" r="100" stroke="#f5f3ef" strokeWidth="2" /><circle cx="110" cy="110" r="70" stroke="#f5f3ef" strokeWidth="2" /><circle cx="110" cy="110" r="40" stroke="#f5f3ef" strokeWidth="2" />
              </svg>
              <div className="flex items-center justify-between">
                <span className="surtitre !text-[#e6e1da]">Vos tampons</span>
                <span className="text-xs text-[#e6e1da]">{c.nom}</span>
              </div>
              <p className="titre mt-4 text-[46px] font-extrabold leading-none">{c.tampons}<span className="text-[22px] font-semibold text-[#c4beb6]"> / {c.sur} lavages</span></p>
              <p className="mt-2 text-sm text-[#e6e1da]">{reste === 0 ? "Votre prochain lavage est offert" : `Encore ${reste} lavage${reste > 1 ? "s" : ""} payé${reste > 1 ? "s" : ""} et le suivant est offert`}</p>
              <div className="mt-5 grid gap-2" style={{ gridTemplateColumns: `repeat(${c.sur + 1}, minmax(0, 1fr))` }} role="img"
                aria-label={`${c.tampons} tampons sur ${c.sur}, le lavage suivant est offert`}>
                {Array.from({ length: c.sur }, (_, i) => (
                  <motion.span key={i} initial={{ scale: .6, opacity: 0 }} animate={{ scale: 1, opacity: 1 }} transition={{ delay: .3 + i * .08, type: "spring" }}
                    className={i < c.tampons ? "grid aspect-square place-items-center rounded-full bg-creme text-rouge" : "aspect-square rounded-full border-2 border-dashed border-creme/40"}>
                    {i < c.tampons && <Check className="size-5" strokeWidth={2.6} />}
                  </motion.span>
                ))}
                <span className="grid aspect-square place-items-center rounded-full bg-rouge text-sur-rouge text-center text-[10px] font-bold leading-tight">{c.sur + 1}e<br />offert</span>
              </div>
            </motion.section>
          );
        })}
        {d && d.cartes.length > 0 && (
          <p className="mx-0.5 mt-3 text-[13px] leading-relaxed text-gris">Un tampon par lavage payé, ajouté par le garage à la récupération.</p>
        )}

        {session.client && <div className="mt-6 space-y-3"><BlocNotifications /><BlocOffres /></div>}

        {d && d.visites.length > 0 && (
          <>
            <h2 className="titre mb-3 mt-6 text-xl font-bold">Vos visites</h2>
            <ul className="rounded-[20px] border border-ligne bg-carte px-4">
              {d.visites.map((v, i) => (
                <li key={i} className="flex items-center gap-3 border-b border-ligne py-3 last:border-0">
                  <div className="flex-1">
                    <p className="font-semibold">{garage?.postes.find((p) => p.cle === v.poste)?.nom ?? (v.poste === "Mecanique" ? "Mécanique" : v.poste)}</p>
                    <p className="mt-0.5 text-xs text-gris">{date(v.payeeLe)}{v.avantage ? ` · ${v.avantage}` : ""}</p>
                  </div>
                  <span className="text-[13px] font-semibold text-gris-2">{montant(v.montant)}</span>
                </li>
              ))}
            </ul>
          </>
        )}
        {actif("rendez-vous") && <Button asChild className="mt-5 w-full"><Link href="/reserver">Réserver le prochain lavage</Link></Button>}
      </div>
      <NavBas />
    </Page>
  );
}

/** Logo Google Wallet simplifié (portefeuille aux couleurs de Google). */
function IconeGoogleWallet() {
  return (
    <svg viewBox="0 0 24 24" className="size-6" aria-hidden="true">
      <rect x="2" y="5" width="20" height="5" rx="2" fill="#4285F4" />
      <rect x="2" y="8" width="20" height="5" rx="2" fill="#34A853" />
      <rect x="2" y="11" width="20" height="5" rx="2" fill="#FBBC04" />
      <path d="M2 14h7.5a3 3 0 0 0 5 0H22v4a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2z" fill="#EA4335" />
    </svg>
  );
}
