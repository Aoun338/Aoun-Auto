// Textes de la page d'accueil publique tirés des données du garage, sans React : testés dans accueil-public.test.ts.
import type { Garage, OffrePublique } from "./types.ts";

const postes = { Lavage: "le lavage", Detailing: "le detailing", Mecanique: "la mécanique" } as const;
const auPoste = { Lavage: " au lavage", Detailing: " au detailing", Mecanique: " en mécanique" } as const;

/** Ce que l'offre donne, en grand sur la carte : « −15 % » ou « 1 lavage offert ». */
export function gainOffre(o: OffrePublique) {
  if (o.cadeau === "Remise") return `−${new Intl.NumberFormat("fr-FR").format(o.pourcentage ?? 0)} %`;
  const nom = o.posteCadeau === "Lavage" ? "lavage" : "passage";
  const n = o.declencheur === "ApresPassage" ? o.quantite : 1;
  return n > 1 ? `${n} ${nom}s offerts` : `1 ${nom} offert`;
}

const compact = (t: string) => t.replace(/[-−–]/g, "-").replace(/\s/g, "").toLowerCase();

/** « −20 % sur le premier detailing » dit déjà le gain : le nom sert alors de titre, sans répéter « −20 % ». */
export const nomDitLeGain = (o: OffrePublique) => compact(o.nom).includes(compact(gainOffre(o)));

/** Limites de l'offre, toutes dites avant de réserver. */
export function conditionsOffre(o: OffrePublique) {
  const c: string[] = [];
  if (o.cadeau === "Remise" && o.posteCadeau) c.push(`Sur ${postes[o.posteCadeau]}`);
  const poste = o.posteDeclencheur ? auPoste[o.posteDeclencheur] : "";
  if (o.declencheur === "PremierPassage") c.push(`Pour votre premier passage${poste}`);
  if (o.declencheur === "ApresPassage") c.push(`Après un passage payé${poste}`);
  if (o.declencheur === "Anniversaire") c.push("Le mois de votre anniversaire");
  if (o.maxClients) c.push(`Pour les ${o.maxClients} premiers clients`);
  if (o.validiteJours) c.push(`Valable ${o.validiteJours} jours`);
  if (o.finLe) {
    // La fin est exclue : une offre qui finit le 1er à minuit se termine la veille pour le client.
    const dernier = new Date(new Date(o.finLe).getTime() - 1000);
    c.push(`Jusqu'au ${new Intl.DateTimeFormat("fr-FR", { day: "numeric", month: "long", timeZone: "Africa/Tunis" }).format(dernier)}`);
  }
  return c;
}

const heureCourte = (h: string) => {
  const [heures, minutes] = h.split(":");
  return `${Number(heures)} h${minutes === "00" ? "" : ` ${minutes}`}`;
};

export function horaires(g: Pick<Garage, "ouverture" | "fermeture" | "joursFermeture">) {
  const jours = g.joursFermeture.map((j) => j.toLowerCase());
  const liste = jours.length > 1 ? `${jours.slice(0, -1).join(", ")} et ${jours.at(-1)}` : jours[0];
  return {
    heures: `${heureCourte(g.ouverture)} – ${heureCourte(g.fermeture)}`,
    fermeture: liste ? `Fermé le ${liste}` : "Ouvert tous les jours",
  };
}

const minutesDe = (h: string) => Number(h.slice(0, 2)) * 60 + Number(h.slice(3, 5));

/** Ouvert ou fermé à cet instant, à l'heure de Tunis. */
export function etatOuverture(g: Pick<Garage, "ouverture" | "fermeture" | "joursFermeture">, maintenant: Date) {
  const morceaux = Object.fromEntries(new Intl.DateTimeFormat("fr-FR", { weekday: "long", hour: "2-digit", minute: "2-digit", hourCycle: "h23", timeZone: "Africa/Tunis" })
    .formatToParts(maintenant).map((p) => [p.type, p.value]));
  const minutes = Number(morceaux.hour) * 60 + Number(morceaux.minute);
  const jourFerme = g.joursFermeture.some((j) => j.toLowerCase() === morceaux.weekday.toLowerCase());
  if (!jourFerme && minutes >= minutesDe(g.ouverture) && minutes < minutesDe(g.fermeture)) return { ouvert: true, texte: `Ouvert · ferme à ${heureCourte(g.fermeture)}` };
  if (!jourFerme && minutes < minutesDe(g.ouverture)) return { ouvert: false, texte: `Fermé · ouvre à ${heureCourte(g.ouverture)}` };
  return { ouvert: false, texte: jourFerme ? "Fermé aujourd'hui" : "Fermé pour ce soir" };
}

/** L'adresse de départ de la base est « À compléter » : on ne l'affiche pas à un visiteur. */
export const adresseConnue = (adresse: string | null | undefined) =>
  adresse && !/^à compléter/i.test(adresse.trim()) ? adresse.trim() : null;
