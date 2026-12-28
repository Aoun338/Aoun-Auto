"use client";

import { motion } from "framer-motion";
import { Logo, useMarque } from "@/components/marque";

const moisAnnee = (iso: string) =>
  new Intl.DateTimeFormat("fr-FR", { month: "2-digit", year: "2-digit", timeZone: "Africa/Tunis" }).format(new Date(iso));

/** Puce dorée, dessinée en SVG (aucune image externe). */
function Puce() {
  return (
    <svg viewBox="0 0 50 38" className="h-[30px] w-[40px]" aria-hidden="true">
      <defs>
        <linearGradient id="or" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#f3dfa6" /><stop offset=".45" stopColor="#c9a55a" /><stop offset="1" stopColor="#8d6d30" />
        </linearGradient>
      </defs>
      <rect x=".5" y=".5" width="49" height="37" rx="7" fill="url(#or)" stroke="#6f5524" strokeWidth=".8" />
      <path d="M17 .5v11.5H.5M33 .5v11.5h16.5M17 37.5V26H.5M33 37.5V26h16.5M17 12h16v14H17z" fill="none" stroke="#6f5524" strokeWidth=".9" />
    </svg>
  );
}

function SansContact() {
  return (
    <svg viewBox="0 0 24 24" className="size-6 text-creme/80" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" aria-hidden="true">
      <path d="M8.5 7.5a6.5 6.5 0 0 1 0 9M12 5a10 10 0 0 1 0 14M15.5 2.5a13.5 13.5 0 0 1 0 19M5 10a3 3 0 0 1 0 4" />
    </svg>
  );
}

/** Carte fidélité au format d'une carte bancaire (85,6 × 54 mm), numéro de membre et nom du client. */
export function CarteMembre({ numero, nom, membreDepuis, tampons, sur }: {
  numero: string; nom: string; membreDepuis: string; tampons?: number; sur?: number;
}) {
  const { nom: garage } = useMarque();
  return (
    <motion.div initial={{ opacity: 0, y: 18, rotateX: 14 }} animate={{ opacity: 1, y: 0, rotateX: 0 }} transition={{ duration: .6, ease: "easeOut" }}
      style={{ perspective: 900 }} className="relative">
      <div role="img" aria-label={`Carte fidélité ${garage}, membre ${numero}, ${nom}${sur ? `, ${tampons} lavages sur ${sur}` : ""}`}
        className="relative aspect-[1.586] w-full overflow-hidden rounded-[18px] border border-white/10 p-[6%] shadow-[0_24px_50px_-18px_color-mix(in_srgb,var(--color-rouge)_45%,transparent),0_10px_24px_-12px_rgba(0,0,0,.8)]"
        style={{
          background:
            "radial-gradient(120% 140% at 105% -10%, color-mix(in srgb, var(--color-rouge) 85%, transparent) 0%, color-mix(in srgb, color-mix(in srgb, var(--color-rouge) 60%, black) 55%, transparent) 28%, rgba(20,21,24,0) 58%)," +
            "radial-gradient(90% 90% at -10% 120%, rgba(255,255,255,.07) 0%, rgba(255,255,255,0) 60%)," +
            "linear-gradient(135deg, #1d1f23 0%, #0e0f11 55%, #17181b 100%)",
        }}>
        {/* Lignes fines, comme le guillochage d'une carte métal */}
        <svg className="pointer-events-none absolute inset-0 size-full opacity-[.07]" aria-hidden="true">
          <defs>
            <pattern id="lignes" width="7" height="7" patternUnits="userSpaceOnUse" patternTransform="rotate(-32)">
              <line x1="0" y1="0" x2="0" y2="7" stroke="#f5f3ef" strokeWidth=".6" />
            </pattern>
          </defs>
          <rect width="100%" height="100%" fill="url(#lignes)" />
        </svg>
        {/* Reflet qui passe une fois à l'ouverture */}
        <motion.span aria-hidden="true" initial={{ x: "-120%" }} animate={{ x: "160%" }} transition={{ delay: .5, duration: 1.4, ease: "easeInOut" }}
          className="pointer-events-none absolute inset-y-0 w-1/2 -skew-x-12 bg-gradient-to-r from-transparent via-white/12 to-transparent" />

        <div className="relative flex h-full flex-col">
          <div className="flex items-start justify-between">
            <Logo fond="carte" className="h-7 w-auto" />
            <div className="flex items-center gap-2">
              <span className="text-[10px] font-semibold uppercase tracking-[.18em] text-creme/70">Fidélité</span>
              <SansContact />
            </div>
          </div>

          <div className="mt-[7%] flex items-center gap-3">
            <Puce />
            {sur ? (
              <span className="rounded-full border border-creme/20 bg-black/25 px-2.5 py-1 text-[11px] font-semibold text-creme/90">
                {tampons} / {sur} lavages
              </span>
            ) : null}
          </div>

          <p className="titre mt-auto text-[clamp(18px,6.2vw,24px)] font-semibold tracking-[.16em] text-creme [text-shadow:0_1px_0_rgba(0,0,0,.6),0_-1px_0_rgba(255,255,255,.12)]">
            {numero}
          </p>

          <div className="mt-[4%] flex items-end justify-between gap-3">
            <div className="min-w-0">
              <p className="text-[8px] font-semibold uppercase tracking-[.2em] text-creme/50">Titulaire</p>
              <p className="truncate text-[13px] font-semibold uppercase tracking-[.12em] text-creme/95">{nom || `Client ${garage}`}</p>
            </div>
            <div className="shrink-0 text-right">
              <p className="text-[8px] font-semibold uppercase tracking-[.2em] text-creme/50">Membre depuis</p>
              <p className="text-[13px] font-semibold tracking-[.12em] text-creme/95">{moisAnnee(membreDepuis)}</p>
            </div>
          </div>
        </div>
      </div>
    </motion.div>
  );
}
