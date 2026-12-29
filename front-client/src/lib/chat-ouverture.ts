// Lien entre le chat (monté une seule fois, dans layout.tsx) et les boutons « Aide » de la barre du bas et des en-têtes.

const EVENEMENT = "aa:ouvrir-chat";
let nonLus = 0;
const abonnes = new Set<() => void>();

export const ouvrirChat = () => window.dispatchEvent(new Event(EVENEMENT));

export function surOuvertureChat(action: () => void) {
  window.addEventListener(EVENEMENT, action);
  return () => window.removeEventListener(EVENEMENT, action);
}

export const messagesNonLus = {
  lire: () => nonLus,
  ecrire: (n: number) => {
    if (n === nonLus) return;
    nonLus = n;
    abonnes.forEach((a) => a());
  },
  abonner: (a: () => void) => {
    abonnes.add(a);
    return () => { abonnes.delete(a); };
  },
};
