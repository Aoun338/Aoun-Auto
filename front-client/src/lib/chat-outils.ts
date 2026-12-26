// Règles du chat sans navigateur ni réseau (testées dans chat-outils.test.ts).

export interface MessageChat { id: string; auteur: "Client" | "Agent" | "Gerant"; texte: string; action: "Reserver" | "Coordonnees" | null; photo: boolean; le: string }

/** Dimensions réduites, proportions gardées, pour que le plus grand côté tienne dans la limite. */
export function dimensionsReduites(largeur: number, hauteur: number, maximum = 1600) {
  const echelle = Math.min(1, maximum / Math.max(largeur, hauteur));
  return { largeur: Math.max(1, Math.round(largeur * echelle)), hauteur: Math.max(1, Math.round(hauteur * echelle)) };
}

/** Découpe un texte pour rendre cliquables ses adresses https (plan du garage). */
export function morceaux(texte: string): { texte: string; lien: boolean }[] {
  return texte.split(/(https:\/\/[^\s]+)/).filter(Boolean).map((t) => ({ texte: t, lien: /^https:\/\/[^\s]+$/.test(t) }));
}

/** Le formulaire ne s'affiche que sous la dernière demande de coordonnées restée sans réponse du visiteur. */
export function formulaireOuvert(messages: Pick<MessageChat, "auteur" | "action">[]): boolean {
  return messages.at(-1)?.action === "Coordonnees";
}
