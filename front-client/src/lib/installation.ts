// Ajout de l'appli à l'écran d'accueil. Chrome (Android) donne un vrai bouton ; Safari (iPhone) demande de passer par « Partager ».

import { estInstallee, estIos } from "./appareil";

interface InvitationInstallation extends Event { prompt: () => Promise<void>; userChoice: Promise<{ outcome: "accepted" | "dismissed" }> }
export type EtatInstallation = "aucune" | "bouton" | "iphone";

const CLE_REFUS = "aa_installation_refusee";
let invitation: InvitationInstallation | null = null;
let refusee: boolean | null = null;
const abonnes = new Set<() => void>();
const prevenir = () => abonnes.forEach((a) => a());

if (typeof window !== "undefined") {
  // L'événement arrive une seule fois, souvent avant l'affichage de la carte : on le garde.
  window.addEventListener("beforeinstallprompt", (e) => {
    e.preventDefault();
    invitation = e as InvitationInstallation;
    prevenir();
  });
  window.addEventListener("appinstalled", () => { invitation = null; prevenir(); });
}

export const installation = {
  abonner: (a: () => void) => {
    abonnes.add(a);
    return () => { abonnes.delete(a); };
  },
  etat: (): EtatInstallation => (estInstallee() ? "aucune" : invitation ? "bouton" : estIos() ? "iphone" : "aucune"),
  refusee: () => (refusee ??= window.localStorage.getItem(CLE_REFUS) !== null),
  refuser: () => {
    refusee = true;
    window.localStorage.setItem(CLE_REFUS, "1");
    prevenir();
  },
  demander: async () => {
    const i = invitation;
    if (!i) return;
    invitation = null; // Chrome n'accepte l'invitation qu'une fois.
    await i.prompt();
    await i.userChoice;
    prevenir();
  },
};
