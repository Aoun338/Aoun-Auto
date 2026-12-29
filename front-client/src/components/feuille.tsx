"use client";

import { useEffect, useRef, useSyncExternalStore } from "react";
import { AnimatePresence, motion, useDragControls, useReducedMotion } from "framer-motion";
import { X } from "lucide-react";
import { cn } from "@/lib/utils";

const abonnerFenetre = (rappel: () => void) => {
  const vue = window.visualViewport;
  vue?.addEventListener("resize", rappel);
  vue?.addEventListener("scroll", rappel);
  return () => {
    vue?.removeEventListener("resize", rappel);
    vue?.removeEventListener("scroll", rappel);
  };
};

/**
 * Partie de l'écran réellement visible, clavier déduit. Sur iPhone, le clavier recouvre la page sans la
 * raccourcir : sans cette mesure, un champ collé en bas passerait dessous.
 */
export function useZoneVisible(): { hauteur: number; haut: number } | null {
  const mesure = useSyncExternalStore(
    abonnerFenetre,
    () => (window.visualViewport ? `${Math.round(window.visualViewport.height)}|${Math.round(window.visualViewport.offsetTop)}` : ""),
    () => "",
  );
  if (!mesure) return null;
  const [hauteur, haut] = mesure.split("|").map(Number);
  return { hauteur, haut };
}

interface ProprietesFeuille {
  titre: string;
  surFermeture: () => void;
  children: React.ReactNode;
  /** Bouton d'action, toujours visible en bas de la feuille. */
  pied?: React.ReactNode;
  /** Zone fixe sous le titre (champ de recherche). */
  tete?: React.ReactNode;
  haute?: boolean;
}

/** Feuille qui monte du bas de l'écran. On la ferme avec la croix, en touchant le fond ou en la tirant vers le bas. */
export function Feuille({ ouverte, ...reste }: ProprietesFeuille & { ouverte: boolean }) {
  return <AnimatePresence>{ouverte && <Contenu {...reste} />}</AnimatePresence>;
}

function Contenu({ titre, surFermeture, children, pied, tete, haute = false }: ProprietesFeuille) {
  const dialogue = useRef<HTMLDialogElement>(null);
  const glisser = useDragControls();
  const reduit = useReducedMotion();
  const zone = useZoneVisible();

  useEffect(() => {
    // showModal : focus gardé dans la feuille, reste de la page inactif, geste « retour » d'Android qui la ferme.
    const d = dialogue.current;
    if (d && !d.open) d.showModal();
    return () => d?.close();
  }, []);

  return (
    <dialog ref={dialogue} aria-label={titre} onCancel={(e) => { e.preventDefault(); surFermeture(); }}
      className="fixed inset-0 m-0 h-dvh max-h-none w-full max-w-none overflow-hidden bg-transparent p-0 text-creme backdrop:bg-transparent">
      <motion.div aria-hidden="true" onClick={surFermeture} initial={{ opacity: 0 }} animate={{ opacity: 1 }} exit={{ opacity: 0 }}
        transition={{ duration: .2 }} className="absolute inset-0 bg-black/65" />
      <motion.div
        initial={reduit ? { opacity: 0 } : { y: "100%" }} animate={reduit ? { opacity: 1 } : { y: 0 }} exit={reduit ? { opacity: 0 } : { y: "100%" }}
        transition={{ type: "tween", duration: .26, ease: [.32, .72, 0, 1] }}
        drag={reduit ? false : "y"} dragListener={false} dragControls={glisser} dragConstraints={{ top: 0, bottom: 0 }} dragElastic={{ top: 0, bottom: 1 }}
        onDragEnd={(_, info) => { if (info.offset.y > 110 || info.velocity.y > 600) surFermeture(); }}
        style={zone ? { maxHeight: zone.hauteur - 24, height: haute ? zone.hauteur - 24 : undefined, bottom: `calc(100dvh - ${zone.haut + zone.hauteur}px)` } : undefined}
        className={cn("absolute inset-x-0 bottom-0 mx-auto flex max-h-[92dvh] max-w-lg flex-col rounded-t-[28px] border-t border-white/12 bg-[#141518]", haute && "h-[92dvh]")}>
        <div onPointerDown={(e) => glisser.start(e)} className="shrink-0 cursor-grab touch-none px-5 pt-2.5">
          <span aria-hidden="true" className="mx-auto block h-1 w-10 rounded-full bg-white/25" />
          <div className="flex items-center gap-3 py-2">
            <h2 className="titre min-w-0 flex-1 text-xl font-bold leading-tight">{titre}</h2>
            <button type="button" onClick={surFermeture} onPointerDown={(e) => e.stopPropagation()} aria-label="Fermer"
              className="-mr-2 grid size-11 shrink-0 place-items-center rounded-full text-gris active:bg-white/10"><X className="size-5" aria-hidden="true" /></button>
          </div>
        </div>
        {tete && <div className="shrink-0 px-5 pb-3">{tete}</div>}
        <div className={cn("min-h-0 flex-1 overflow-y-auto overscroll-contain px-5", pied ? "pb-4" : "pb-[max(20px,env(safe-area-inset-bottom))]")}>{children}</div>
        {pied && <div className="shrink-0 border-t border-white/10 px-5 pb-[max(16px,env(safe-area-inset-bottom))] pt-3">{pied}</div>}
      </motion.div>
    </dialog>
  );
}
