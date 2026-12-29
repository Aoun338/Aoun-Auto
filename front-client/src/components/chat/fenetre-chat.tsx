"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import Image from "next/image";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { AnimatePresence, motion } from "framer-motion";
import { ArrowRight, CalendarCheck, Camera, ChevronDown, FileText, ImageIcon, MessageCircle } from "lucide-react";
import { FormulaireCoordonnees } from "@/components/chat/formulaire-coordonnees";
import { useZoneVisible } from "@/components/feuille";
import { useSession } from "@/components/session";
import { ErreurApi } from "@/lib/api";
import {
  ACCUEIL, ASSISTANT, envoyerCoordonnees, envoyerMessage, envoyerPhoto, lireDiscussion, lirePhoto, souvenir, type Discussion, type Raccourci,
} from "@/lib/chat";
import { formulaireOuvert, morceaux, type MessageChat } from "@/lib/chat-outils";
import { messagesNonLus, surOuvertureChat } from "@/lib/chat-ouverture";
import { cn } from "@/lib/utils";

/** Pages sans chat : l'affiche à imprimer et le devis reçu par lien. */
const SANS_CHAT = ["/affiche", "/devis"];

/**
 * Écrans qui ont leur propre bouton « Aide » sur téléphone (barre du bas ou en-tête) : le bouton flottant n'y paraît
 * que sur grand écran, car il cachait les boutons et le texte de la page.
 */
const AIDE_INTEGREE = ["/", "/reserver", "/suivi", "/fidelite", "/connexion", "/prestations"];

const outil = "grid size-11 cursor-pointer place-items-center rounded-xl text-gris-2 hover:bg-ligne hover:text-creme disabled:opacity-45";
const raccourciBas = "flex h-11 cursor-pointer items-center gap-1.5 rounded-xl px-2.5 text-[15px] font-semibold text-rouge-clair hover:bg-ligne disabled:opacity-45";

const recus = (messages: MessageChat[]) => messages.filter((m) => m.auteur !== "Client").length;

export function FenetreChat() {
  const chemin = usePathname();
  const session = useSession();
  if (!session.pret || SANS_CHAT.some((p) => chemin === p || chemin.startsWith(`${p}/`))) return null;
  // Connexion ou déconnexion : la fenêtre repart de zéro et décide si l'ancienne discussion est encore à cette personne.
  return <Chat key={session.client ? "client" : "visiteur"} connecte={session.client} integree={AIDE_INTEGREE.some((p) => chemin === p || (p !== "/" && chemin.startsWith(`${p}/`)))} />;
}

function Chat({ connecte, integree }: { connecte: boolean; integree: boolean }) {
  const [ouvert, setOuvert] = useState(false);
  const [discussion, setDiscussion] = useState<Discussion | null>(null);
  const [vus, setVus] = useState(0);
  const [envoiTexte, setEnvoiTexte] = useState<string | null>(null);
  const [texte, setTexte] = useState("");
  const [erreur, setErreur] = useState<string | null>(null);
  const jeton = useRef<string | null>(null);
  const occupe = useRef(false);
  const fin = useRef<HTMLDivElement>(null);
  const champ = useRef<HTMLTextAreaElement>(null);
  const lanceur = useRef<HTMLButtonElement>(null);
  const appareilPhoto = useRef<HTMLInputElement>(null);
  const galerie = useRef<HTMLInputElement>(null);

  const messages = discussion?.messages ?? [];
  const envoi = envoiTexte !== null;
  const nonLus = ouvert ? 0 : Math.max(0, recus(messages) - vus);
  const suivre = discussion?.suivre ?? false;
  const zone = useZoneVisible();

  useEffect(() => surOuvertureChat(() => setOuvert(true)), []);
  useEffect(() => messagesNonLus.ecrire(nonLus), [nonLus]);

  const rafraichir = useCallback(async () => {
    if (!jeton.current || occupe.current || document.hidden) return;
    try {
      const lue = await lireDiscussion(jeton.current);
      if (!occupe.current) setDiscussion(lue);
    } catch (e) {
      if (e instanceof ErreurApi && e.statut === 404) {
        jeton.current = null;
        souvenir.effacer();
        setDiscussion(null);
      }
    }
  }, []);

  useEffect(() => {
    const garde = souvenir.lire();
    if (!garde) return;
    // Discussion commencée par un client connecté : la personne suivante sur ce téléphone ne doit pas la lire.
    if (garde.connecte && !connecte) {
      souvenir.effacer();
      return;
    }
    jeton.current = garde.jeton;
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setVus(garde.vus);
    void rafraichir();
  }, [connecte, rafraichir]);

  // Le garage va répondre : on regarde souvent quand la fenêtre est ouverte, rarement sinon.
  useEffect(() => {
    if (!suivre) return;
    const minuterie = window.setInterval(() => void rafraichir(), ouvert ? 5000 : 30000);
    return () => window.clearInterval(minuterie);
  }, [suivre, ouvert, rafraichir]);

  const nombre = messages.length;
  const nombreRecus = recus(messages);
  useEffect(() => {
    if (!ouvert) return;
    fin.current?.scrollIntoView({ block: "end" });
    if (jeton.current) souvenir.ecrire({ jeton: jeton.current, connecte, vus: nombreRecus });
  }, [ouvert, nombre, nombreRecus, envoiTexte, connecte]);

  useEffect(() => {
    if (!ouvert) return;
    // Clavier d'ordinateur : on peut écrire tout de suite. Sur téléphone, le clavier ne doit pas couvrir la fenêtre.
    if (window.matchMedia("(pointer: fine)").matches) champ.current?.focus();
  }, [ouvert]);

  const fermer = useCallback(() => {
    setVus(nombreRecus);
    setOuvert(false);
    requestAnimationFrame(() => lanceur.current?.focus({ preventScroll: true }));
  }, [nombreRecus]);

  useEffect(() => {
    if (!ouvert) return;
    const touche = (e: KeyboardEvent) => { if (e.key === "Escape") fermer(); };
    window.addEventListener("keydown", touche);
    return () => window.removeEventListener("keydown", touche);
  }, [ouvert, fermer]);

  async function executer(apercu: string, action: () => Promise<Discussion>): Promise<boolean> {
    if (occupe.current) return false;
    occupe.current = true;
    setErreur(null);
    setEnvoiTexte(apercu);
    try {
      const recue = await action();
      if (recue.jeton) jeton.current = recue.jeton;
      setDiscussion(recue);
      return true;
    } catch (e) {
      setErreur(e instanceof ErreurApi ? e.message : "Une erreur est survenue, réessayez.");
      return false;
    } finally {
      occupe.current = false;
      setEnvoiTexte(null);
    }
  }

  const raccourci = (r: Raccourci, libelle: string) => void executer(libelle, () => envoyerMessage(jeton.current, { raccourci: r }));

  async function envoyer() {
    const ecrit = texte.trim();
    if (!ecrit || envoi) return;
    setTexte("");
    if (!(await executer(ecrit, () => envoyerMessage(jeton.current, { texte: ecrit })))) setTexte(ecrit);
  }

  function choisirPhoto(e: React.ChangeEvent<HTMLInputElement>) {
    const fichier = e.target.files?.[0];
    e.target.value = ""; // permet de renvoyer la même photo
    if (fichier) void executer("Envoi de la photo…", () => envoyerPhoto(jeton.current, fichier));
  }

  return (
    <>
      {!ouvert && (
        <button ref={lanceur} type="button" onClick={() => setOuvert(true)}
          aria-label={nonLus ? `Ouvrir le chat, ${nonLus} message${nonLus > 1 ? "s" : ""} non lu${nonLus > 1 ? "s" : ""}` : "Ouvrir le chat du garage"}
          className={cn("fixed right-4 z-40 size-14 cursor-pointer place-items-center rounded-full bg-rouge text-white shadow-[0_10px_30px_-8px_rgba(0,0,0,.8)] hover:bg-[#b00e28] sm:right-6",
            integree ? "hidden bottom-6 lg:grid" : "grid bottom-[calc(20px+env(safe-area-inset-bottom))]")}>
          <MessageCircle className="size-6" strokeWidth={1.9} aria-hidden="true" />
          {nonLus > 0 && (
            <span aria-hidden="true" className="absolute -right-0.5 -top-0.5 grid size-5 place-items-center rounded-full bg-creme text-[11px] font-bold text-rouge">{nonLus}</span>
          )}
        </button>
      )}

      <AnimatePresence>
        {ouvert && (
          <motion.section role="dialog" data-chat-ouvert style={zone ? { "--hauteur": `${zone.hauteur}px`, "--haut": `${zone.haut}px` } as React.CSSProperties : undefined} aria-label={`Chat avec ${ASSISTANT.garage}`}
            initial={{ opacity: 0, y: 24 }} animate={{ opacity: 1, y: 0 }} exit={{ opacity: 0, y: 24 }} transition={{ duration: .2 }}
            className="fixed inset-x-0 top-[var(--haut,0px)] z-50 flex h-[var(--hauteur,100dvh)] flex-col overflow-hidden bg-nuit sm:inset-x-auto sm:top-auto sm:h-[min(620px,calc(100dvh-72px))] sm:rounded-3xl sm:border sm:border-ligne-2 sm:shadow-[0_30px_80px_-20px_rgba(0,0,0,.9)] sm:bottom-6 sm:right-6 sm:w-[392px]">
            <header className="flex items-center gap-3 border-b border-ligne bg-carte px-4 pb-3 pt-[max(12px,env(safe-area-inset-top))]">
              <Image src="/logo/aoun-auto-icone.svg" alt="" width={40} height={40} unoptimized className="size-10 rounded-full bg-nuit object-contain p-1" />
              <div className="min-w-0 flex-1">
                <h2 className="titre font-semibold leading-tight">{ASSISTANT.nom} · {ASSISTANT.garage}</h2>
                <p className="text-xs text-gris">Assistante automatique du garage</p>
              </div>
              <button type="button" onClick={fermer} aria-label="Fermer le chat" className={outil}>
                <ChevronDown className="size-5" aria-hidden="true" />
              </button>
            </header>

            <div className="flex-1 overflow-y-auto overscroll-contain px-3.5 py-4">
              <div role="log" aria-live="polite" className="flex flex-col gap-2.5">
                <Bulle><Texte valeur={ACCUEIL} /></Bulle>
                {messages.map((m) => (
                  <Bulle key={m.id} client={m.auteur === "Client"} auteur={m.auteur === "Gerant" ? "Le garage" : undefined}>
                    {m.photo ? <Photo jeton={jeton} id={m.id} /> : <Texte valeur={m.texte} />}
                    {m.action === "Reserver" && (
                      <Link href="/reserver" onClick={fermer}
                        className="mt-3 flex h-11 items-center justify-center gap-2 rounded-xl bg-rouge font-semibold text-white hover:bg-[#b00e28]">
                        Voir les créneaux <ArrowRight className="size-4" aria-hidden="true" />
                      </Link>
                    )}
                  </Bulle>
                ))}
                {envoi && (
                  <>
                    <Bulle client><Texte valeur={envoiTexte} /></Bulle>
                    <Bulle>
                      <span className="sr-only">Réponse en cours</span>
                      <span aria-hidden="true" className="flex h-5 items-center gap-1">
                        {[0, 150, 300].map((d) => <span key={d} className="size-1.5 animate-pulse rounded-full bg-gris" style={{ animationDelay: `${d}ms` }} />)}
                      </span>
                    </Bulle>
                  </>
                )}
              </div>
              {!envoi && formulaireOuvert(messages) && (
                <FormulaireCoordonnees connecte={connecte} envoi={envoi}
                  onEnvoyer={(c) => void executer(c.besoin || "Rappelez-moi, s'il vous plaît.", () => envoyerCoordonnees(jeton.current, c))} />
              )}
              {nombre === 0 && !envoi && (
                <div className="mt-3 flex flex-wrap gap-2">
                  {([["Prix", "Prestations et prix", "Vos prestations et vos prix ?"], ["Adresse", "Adresse et horaires", "Adresse et horaires ?"]] as const).map(([cle, nom, phrase]) => (
                    <button key={cle} type="button" onClick={() => raccourci(cle, phrase)}
                      className="h-11 cursor-pointer rounded-full border border-ligne-2 px-4 text-sm font-medium hover:bg-carte">{nom}</button>
                  ))}
                </div>
              )}
              {erreur && <p role="alert" className="mt-3 rounded-xl border border-[#4a1520] bg-[#2a0910] px-3.5 py-2.5 text-sm text-rose">{erreur}</p>}
              <div ref={fin} />
            </div>

            <div className="border-t border-ligne bg-carte px-3 pb-[max(12px,env(safe-area-inset-bottom))] pt-1.5">
              <div className="flex items-center">
                <button type="button" disabled={envoi} onClick={() => raccourci("Rdv", "Je veux un rendez-vous")} aria-label="Prendre rendez-vous" className={raccourciBas}>
                  <CalendarCheck className="size-[18px]" aria-hidden="true" /> RDV
                </button>
                <button type="button" disabled={envoi} onClick={() => raccourci("Devis", "Je veux un devis")} aria-label="Demander un devis" className={raccourciBas}>
                  <FileText className="size-[18px]" aria-hidden="true" /> Devis
                </button>
                <span className="flex-1" />
                <button type="button" disabled={envoi} onClick={() => appareilPhoto.current?.click()} aria-label="Prendre une photo" className={outil}>
                  <Camera className="size-[22px]" strokeWidth={1.7} aria-hidden="true" />
                </button>
                <button type="button" disabled={envoi} onClick={() => galerie.current?.click()} aria-label="Choisir une image" className={outil}>
                  <ImageIcon className="size-[22px]" strokeWidth={1.7} aria-hidden="true" />
                </button>
                <input ref={appareilPhoto} type="file" accept="image/*" capture="environment" hidden onChange={choisirPhoto} />
                <input ref={galerie} type="file" accept="image/*" hidden onChange={choisirPhoto} />
              </div>
              <form onSubmit={(e) => { e.preventDefault(); void envoyer(); }}
                className="flex items-end gap-1.5 rounded-[26px] border border-ligne-2 bg-nuit p-1 pl-4 focus-within:border-rouge-clair">
                <textarea ref={champ} rows={1} value={texte} maxLength={1000} onChange={(e) => setTexte(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === "Enter" && !e.shiftKey && !e.nativeEvent.isComposing) { e.preventDefault(); void envoyer(); }
                  }}
                  placeholder="Votre message…" aria-label="Votre message"
                  className="field-sizing-content max-h-28 min-h-11 flex-1 resize-none bg-transparent py-2.5 text-base outline-none placeholder:text-[#85888e]" />
                <button type="submit" disabled={envoi || !texte.trim()} aria-label="Envoyer"
                  className={cn("grid size-11 shrink-0 place-items-center rounded-full transition-colors",
                    texte.trim() && !envoi ? "cursor-pointer bg-rouge text-white hover:bg-[#b00e28]" : "bg-ligne text-gris")}>
                  <ArrowRight className="size-5" aria-hidden="true" />
                </button>
              </form>
            </div>
          </motion.section>
        )}
      </AnimatePresence>
    </>
  );
}

function Bulle({ client = false, auteur, children }: { client?: boolean; auteur?: string; children: React.ReactNode }) {
  return (
    <div className={cn("max-w-[86%] rounded-2xl px-3.5 py-2.5 text-[15px] leading-snug",
      client ? "self-end rounded-br-md bg-rouge text-white" : "self-start rounded-bl-md border border-ligne bg-carte")}>
      {auteur && <p className="mb-1 text-xs font-semibold text-rouge-clair">{auteur}</p>}
      {children}
    </div>
  );
}

function Texte({ valeur }: { valeur: string }) {
  return (
    <p className="whitespace-pre-wrap [overflow-wrap:anywhere]">
      {morceaux(valeur).map((m, i) => m.lien
        ? <a key={i} href={m.texte} target="_blank" rel="noopener noreferrer" className="underline">{m.texte}</a>
        : m.texte)}
    </p>
  );
}

function Photo({ jeton, id }: { jeton: React.RefObject<string | null>; id: string }) {
  const [source, setSource] = useState<string | null>(null);
  useEffect(() => {
    let actif = true;
    let adresse: string | null = null;
    if (jeton.current)
      void lirePhoto(jeton.current, id).then((lue) => {
        adresse = lue;
        if (actif) setSource(lue);
        else if (lue) URL.revokeObjectURL(lue);
      });
    return () => {
      actif = false;
      if (adresse) URL.revokeObjectURL(adresse);
    };
  }, [jeton, id]);
  if (!source) return <p>Photo envoyée</p>;
  // eslint-disable-next-line @next/next/no-img-element -- photo privée lue avec le jeton, pas optimisable par Next
  return <img src={source} alt="Photo envoyée" className="max-h-56 rounded-lg object-cover" />;
}
