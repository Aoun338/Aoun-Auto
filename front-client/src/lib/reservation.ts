// Règles du parcours de réservation, sans React : testées dans reservation.test.ts.
// Les limites reprennent celles de l'API (ReservationEndpoints, EspaceClientEndpoints).

export const ANNEE_MINIMUM = 1950;
export const NOM_MAXIMUM = 60;
export const COMMENTAIRE_MAXIMUM = 500;
export const IMMATRICULATION_MAXIMUM = 30;
export const VEHICULE_MAXIMUM = 100;

/** Minuscules, sans accents ni ponctuation, espaces simples : « Série 3 » = « serie-3 ». */
export function simplifier(texte: string) {
  return texte
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, " ")
    .trim();
}

/** Années proposées, de la plus récente (année prochaine, comme l'API) à 1950. */
export function annees(aujourdhui = new Date()) {
  const derniere = aujourdhui.getFullYear() + 1;
  return Array.from({ length: derniere - ANNEE_MINIMUM + 1 }, (_, i) => derniere - i);
}

/** Numéro de mobile tunisien : 8 chiffres, avec ou sans +216 / 00216, espaces, points ou tirets tolérés. */
export function numeroTunisienValide(saisie: string) {
  let n = saisie.replace(/[\s.-]/g, "");
  if (n.startsWith("+")) n = n.slice(1);
  else if (n.startsWith("00")) n = n.slice(2);
  if (n.length === 11 && n.startsWith("216")) n = n.slice(3);
  return /^\d{8}$/.test(n);
}

export const nettoyerImmatriculation = (saisie: string) => saisie.trim().split(/\s+/).filter(Boolean).join(" ").toUpperCase();

interface ModeleRef { id: number; marque: string; modele: string; categorieVehiculeId: number; photo: string | null }

/** Modèle de référence qui correspond exactement à la marque et au modèle saisis (sinon le garage confirme le gabarit). */
export function modeleReconnu<T extends ModeleRef>(marque: string, modele: string, modeles: T[]): T | null {
  const m = simplifier(marque);
  const mo = simplifier(modele);
  if (!m || !mo) return null;
  return modeles.find((x) => simplifier(x.marque) === m && simplifier(x.modele) === mo) ?? null;
}

export type Erreurs = Partial<Record<string, string>>;

export interface SaisieVehicule {
  mode: "enregistre" | "nouveau";
  vehiculeId: string | null;
  marque: string;
  modele: string;
  annee: string;
  immatriculation: string;
}

export function erreursVehicule(v: SaisieVehicule, aujourdhui = new Date()): Erreurs {
  const e: Erreurs = {};
  if (v.mode === "enregistre") {
    if (!v.vehiculeId) e.vehicule = "Choisissez une de vos voitures, ou ajoutez-en une autre.";
    return e;
  }
  if (!v.marque.trim()) e.marque = "Indiquez la marque.";
  if (!v.modele.trim()) e.modele = "Indiquez le modèle.";
  else if (`${v.marque.trim()} ${v.modele.trim()}`.length > VEHICULE_MAXIMUM) e.modele = "Marque et modèle trop longs.";
  const annee = Number(v.annee);
  if (!v.annee) e.annee = "Choisissez l'année.";
  else if (!Number.isInteger(annee) || annee < ANNEE_MINIMUM || annee > aujourdhui.getFullYear() + 1) e.annee = "Année invalide.";
  if (nettoyerImmatriculation(v.immatriculation).length > IMMATRICULATION_MAXIMUM) e.immatriculation = "30 caractères au maximum.";
  return e;
}

export interface SaisieClient { nom: string; memeNumero: boolean; telephone: string; commentaire: string }

export function erreursClient(c: SaisieClient): Erreurs {
  const e: Erreurs = {};
  const nom = c.nom.trim();
  if (!nom) e.nom = "Indiquez votre nom et prénom.";
  else if (nom.length > NOM_MAXIMUM) e.nom = `${NOM_MAXIMUM} caractères au maximum.`;
  if (!c.memeNumero) {
    if (!c.telephone.trim()) e.telephone = "Indiquez le numéro où vous appeler.";
    else if (!numeroTunisienValide(c.telephone)) e.telephone = "8 chiffres tunisiens, par exemple 22 123 456.";
  }
  if (c.commentaire.trim().length > COMMENTAIRE_MAXIMUM) e.commentaire = `${COMMENTAIRE_MAXIMUM} caractères au maximum.`;
  return e;
}

/** « 2026-12-21 » → jour de la semaine, lundi = 0. */
const jourSemaine = (jour: string) => (new Date(`${jour}T12:00:00Z`).getUTCDay() + 6) % 7;

const ajouterJours = (jour: string, n: number) => {
  const d = new Date(`${jour}T12:00:00Z`);
  d.setUTCDate(d.getUTCDate() + n);
  return d.toISOString().slice(0, 10);
};

/**
 * Grille de calendrier (semaines du lundi au dimanche) pour le mois de `mois` (« AAAA-MM »).
 * Les cases hors du mois valent null.
 */
export function grilleMois(mois: string): (string | null)[][] {
  const premier = `${mois}-01`;
  const decalage = jourSemaine(premier);
  const cases: (string | null)[] = Array.from({ length: decalage }, () => null);
  for (let j = premier; j.startsWith(mois); j = ajouterJours(j, 1)) cases.push(j);
  while (cases.length % 7 !== 0) cases.push(null);
  return Array.from({ length: cases.length / 7 }, (_, i) => cases.slice(i * 7, i * 7 + 7));
}

/** Mois (« AAAA-MM ») couverts par une liste de jours, dans l'ordre. */
export const moisDe = (jours: string[]) => Array.from(new Set(jours.map((j) => j.slice(0, 7)))).sort();
