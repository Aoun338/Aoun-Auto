import type { LigneDevis, StatutTarif } from "./types.ts";

const fuseau = "Africa/Tunis";

export const heure = (iso: string) =>
  new Intl.DateTimeFormat("fr-FR", { hour: "2-digit", minute: "2-digit", timeZone: fuseau }).format(new Date(iso));

export const jourLong = (iso: string) =>
  new Intl.DateTimeFormat("fr-FR", { weekday: "long", day: "numeric", month: "long", timeZone: fuseau }).format(new Date(iso));

/** Date seule « AAAA-MM-JJ » renvoyée par l'API (sans fuseau). */
export const dateSeule = (jour: string) => new Date(`${jour}T12:00:00Z`);

export const jourCourt = (jour: string) =>
  new Intl.DateTimeFormat("fr-FR", { weekday: "short", timeZone: "UTC" }).format(dateSeule(jour)).replace(".", "");

export const numeroJour = (jour: string) => dateSeule(jour).getUTCDate();

export const mois = (jour: string) =>
  new Intl.DateTimeFormat("fr-FR", { month: "long", year: "numeric", timeZone: "UTC" }).format(dateSeule(jour));

export const majuscule = (texte: string) => texte.charAt(0).toUpperCase() + texte.slice(1);

export function duree(minutes: number) {
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  if (h === 0) return `${m} min`;
  return m === 0 ? `${h} h` : `${h} h ${String(m).padStart(2, "0")}`;
}

export const montant = (valeur: number) =>
  `${new Intl.NumberFormat("fr-FR", { maximumFractionDigits: 3 }).format(valeur)} DT`;

/** « 2 × 45 DT » pour une pièce, « 1 h 30 à 40 DT l'heure » pour la main-d'œuvre. */
export const quantiteDevis = (l: Pick<LigneDevis, "type" | "quantite" | "prixUnitaire">) =>
  l.type === "MainOeuvre"
    ? `${duree(Math.round(l.quantite * 60))} à ${montant(l.prixUnitaire)} l'heure`
    : `${new Intl.NumberFormat("fr-FR", { maximumFractionDigits: 3 }).format(l.quantite)} × ${montant(l.prixUnitaire)}`;

/** Le prix vient toujours de la grille du garage : rien n'est inventé côté appli. */
export function prix(statut: StatutTarif | null | undefined, valeur: number | null | undefined) {
  if (statut === "Prix" && valeur != null) return montant(valeur);
  if (statut === "SurDevis") return "Sur devis";
  return "Prix à confirmer";
}

export const photo = (base: string | null | undefined, taille: 480 | 960 = 480) =>
  base ? `/${base.replace(/^\//, "")}-${taille}.webp` : null;
