// Contrats de l'API .NET (JSON en camelCase, énumérations en texte).

export type StatutTarif = "Prix" | "SurDevis" | "AConfirmer";
export type EtapePassage = "Recue" | "EnCours" | "Prete" | "Payee";
export type StatutRdv = "EnAttente" | "Valide" | "ARappeler";

export interface ReponseCode { message: string; codeSimulation: string | null }
export interface ReponseConnexion { jeton: string; nom: string; roles: string[]; nomARenseigner: boolean }

export interface Carte { offreId: number; nom: string; tampons: number; sur: number; inscrit: boolean; complete: boolean }
export interface Avantage { ref: string; offreId: number; nom: string; cadeau: string; pourcentage: number | null; poste: string | null; expireLe: string | null }
export interface VoitureEnCours { immatriculation: string; etape: EtapePassage; finPrevueLe: string; montant: number | null }
export interface Visite { payeeLe: string; poste: string; montant: number; avantage: string | null }
export interface AccueilClient { nom: string; cartes: Carte[]; avantages: Avantage[]; enCours: VoitureEnCours[]; visites: Visite[] }

export interface CategorieVehicule { id: number; nom: string; silhouette: string; ordre: number; actif: boolean }
export interface ModeleVehicule { id: number; marque: string; modele: string; categorieVehiculeId: number; photo: string | null }
export interface VehiculeClient {
  id: string; immatriculation: string; modele: string | null; categorieVehiculeId: number | null;
  categorie: string | null; silhouette: string | null; photo: string | null;
}

export interface Formule { serviceId: number; nom: string; dureeMinutes: number; dureeConnue: boolean; statutPrix: StatutTarif; prixTtc: number | null; etapes: EtapeClient[] }
/** Une étape du travail, expliquée au client. */
export interface EtapeClient { titre: string; detail: string }
export interface Prestation {
  cle: string; nom: string; description: string; photo: string; poste: string;
  reservable: boolean; optionsPossibles: boolean; formules: Formule[]; etapes: EtapeClient[];
}
export interface CatalogueReservation { categorieVehiculeId: number | null; prestations: Prestation[]; options: { id: number; nom: string }[] }

export interface JourDisponible { jour: string; ferme: boolean; libres: number }
export interface Calendrier { dureeMinutes: number; jours: JourDisponible[] }
export interface Creneau { debut: string; libre: boolean }
export interface Journee { jour: string; dureeMinutes: number; creneaux: Creneau[] }

export interface Reservation {
  id: string; statut: StatutRdv; service: string; debut: string; fin: string; vehicule: string | null;
  categorie: string | null; statutPrix: StatutTarif | null; prixTtc: number | null; options: string | null;
  annee: number | null; immatriculation: string | null; telephoneContact: string | null; commentaire: string | null;
}

export interface Profil { nom: string; telephone: string; dateNaissance: string | null; accepteOffres: boolean }

export interface OffrePublique {
  id: number; nom: string; description: string | null;
  declencheur: "CumulPassages" | "PremierPassage" | "ApresPassage" | "Anniversaire" | "Campagne";
  posteDeclencheur: "Lavage" | "Mecanique" | "Detailing" | null; nombrePassages: number | null;
  cadeau: "PassageOffert" | "Remise"; posteCadeau: "Lavage" | "Mecanique" | "Detailing" | null;
  quantite: number; pourcentage: number | null; maxClients: number | null; validiteJours: number | null; finLe: string | null;
}

export interface Garage { nom: string; adresse: string; lienGoogleMaps: string | null; telephone: string | null; ouverture: string; fermeture: string; joursFermeture: string[] }

export interface Profil { nom: string; telephone: string; dateNaissance: string | null; accepteOffres: boolean }
export interface CarteMembre { numero: string; nom: string; membreDepuis: string; googleWallet: boolean; notificationsActives: boolean }
