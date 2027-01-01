namespace AounAuto.UI.Services;

// Contrats JSON de l'API (mêmes noms de champs, en camelCase côté JSON).

public sealed record ReponseCode(string Message, string? CodeSimulation);

public sealed record ReponseConnexion(string Jeton, string Nom, string[] Roles, bool NomARenseigner = false);

public sealed class ServiceGerant
{
    public int Id { get; set; }
    public string Categorie { get; set; } = "";
    public string Nom { get; set; } = "";
    public int? DureeMinutes { get; set; }
    public decimal? PrixTtc { get; set; }
    public bool SurDevis { get; set; }
    public bool Actif { get; set; }
    public int Ordre { get; set; }
    public bool EstForfait { get; set; }
    public bool Vidange { get; set; }
}

public sealed class OptionGerant
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public decimal? PrixFixe { get; set; }
    public decimal? PourcentageSupplement { get; set; }
    public bool SurDevis { get; set; }
    public bool Actif { get; set; }
    public int Ordre { get; set; }
}

public sealed class ReglagesGarage
{
    public string Nom { get; set; } = "";
    public string Adresse { get; set; } = "";
    public string? LienGoogleMaps { get; set; }
    public string? Telephone { get; set; }
    public string Ouverture { get; set; } = "08:00";
    public string Fermeture { get; set; } = "18:00";
    public DayOfWeek[] JoursFermeture { get; set; } = [];
    public int PostesLavage { get; set; }
    public int PostesDetailing { get; set; }
    public int PostesMecanique { get; set; }
    public decimal TauxTva { get; set; }
    public decimal TauxMainOeuvreHoraire { get; set; }
    public decimal MargePieces { get; set; }
    public int DelaiRelanceMinutes { get; set; }
}

public sealed record ConversationResume(
    Guid Id, string? Client, string Telephone, string Statut,
    string? DernierMessage, DateTimeOffset DernierMessageLe, string? RaisonATraiter, bool FenetreOuverte);

public sealed record MessageConversation(Guid Id, string Sens, string Auteur, string Texte, DateTimeOffset Le);

public sealed record ConversationDetail(ConversationResume Conversation, List<MessageConversation> Messages);

public sealed record PassageAtelier(
    Guid Id, string? Client, string Telephone, string Immatriculation, string? Modele, string Travaux,
    string Etape, decimal? MontantTtc, DateTimeOffset RecueLe, string Poste, string FinPrevue, bool EnRetard,
    string? Avantage = null, decimal? MontantAvantRemise = null, int NombreAvantages = 0,
    string? CategorieVehicule = null, string? Silhouette = null, string? Photo = null, Guid VehiculeId = default, bool Inspectee = false,
    string? Couleur = null, int? ModeleId = null, string? Controle = null, string? ControlePar = null,
    int EtapesFaites = 0, int EtapesTotal = 0, List<SignalementAtelier>? Blocages = null);

// Inspection à la réception (mêmes noms que l'API ; énumérations en texte).
public sealed record DegatInspection(string Zone, string Type, string? Note, double? X = null, double? Y = null, double? Z = null);
public sealed record PhotoInspection(Guid Id, DateTimeOffset AjouteeLe);
public sealed record InspectionVehicule(Guid PassageId, int? Kilometrage, string? Carburant, List<DegatInspection> Degats, List<PhotoInspection> Photos,
    string? ObjetsLaisses, string? Remarque, DateTimeOffset FaiteLe, string? FaitePar, bool Modifiable);
public sealed record PassageHistorique(Guid Id, DateTimeOffset RecueLe, string Travaux, string Etape, decimal? MontantTtc, InspectionVehicule? Inspection,
    TravailPasse Travail, bool AutreProprietaire);
public sealed record HistoriqueVehicule(Guid Id, string Immatriculation, string? Modele, string? Client, string Telephone, string? Photo, string? Silhouette,
    List<PassageHistorique> Passages);

public sealed class NouveauPassage
{
    public string Telephone { get; set; } = "";
    public string? Nom { get; set; }
    public string Immatriculation { get; set; } = "";
    public string? Modele { get; set; }
    public string Travaux { get; set; } = "";
    public decimal? MontantTtc { get; set; }
    public string? Poste { get; set; }
    public int? DureeMinutes { get; set; }
    public int? CategorieVehiculeId { get; set; }
    public string? Couleur { get; set; }

    /// <summary>Service du catalogue choisi (null pour « Autre ») : sa fiche de consommation sort les produits du stock.</summary>
    public int? ServiceId { get; set; }

    /// <summary>Moteur et filtres demandés, pour une vidange.</summary>
    public ChoixVidange? Vidange { get; set; }
}

/// <summary>Couleurs proposées (mêmes clés que l'API) ; la vue 3D de l'inspection prend la teinte.</summary>
public static class CouleursVehicule
{
    public static readonly (string Cle, string Nom, string Hex)[] Toutes =
    [
        ("blanc", "Blanc", "#F4F5F7"), ("noir", "Noir", "#16181D"), ("gris", "Gris", "#6B7280"), ("argent", "Argent", "#C0C4CA"),
        ("bleu", "Bleu", "#1D4ED8"), ("rouge", "Rouge", "#B91C1C"), ("vert", "Vert", "#166534"), ("beige", "Beige", "#D6C7A1"),
        ("marron", "Marron", "#6B4226"), ("jaune", "Jaune", "#EAB308"), ("orange", "Orange", "#EA580C"),
    ];

    public static string? Hex(string? cle) => Toutes.FirstOrDefault(c => c.Cle == cle).Hex;
    public static string? Nom(string? cle) => Toutes.FirstOrDefault(c => c.Cle == cle).Nom;
}

public sealed record ResultatEtape(string? EnvoiWhatsApp, bool BonDejaUtilise = false);

// Caisse

public sealed record ColonneCaisse(string Nom, decimal Recettes, decimal Depenses, decimal Benefice);

public sealed record ResumeCaisse(ColonneCaisse LavageDetailing, ColonneCaisse Mecanique, ColonneCaisse Commun,
    decimal TotalRecettes, decimal TotalDepenses, decimal Benefice, decimal TvaIncluse, int NombreVoitures);

public sealed record RecetteCaisse(Guid PassageId, string Immatriculation, string? Client, string Poste, decimal Montant, DateTimeOffset PayeeLe,
    string? Avantage = null, decimal? MontantAvantRemise = null);

public sealed record DepenseCaisse(Guid Id, string Libelle, decimal Montant, string Colonne, Guid? AchatId = null);

public sealed record AEncaisser(Guid PassageId, string Immatriculation, string? Client, string Telephone, decimal Montant, DateTimeOffset? PreteLe);

public sealed record CaisseJour(DateOnly Jour, bool Fermee, DateTimeOffset? FermeeLe, string? FermeePar, ResumeCaisse Resume,
    ResumeCaisse? ALaFermeture, decimal? EcartDepuisFermeture, bool ModifieApresFermeture, List<RecetteCaisse> Recettes,
    List<DepenseCaisse> Depenses, List<AEncaisser> AEncaisser, bool ModifiableParComptoir, List<DemandeCorrection> Demandes,
    decimal TotalRemises = 0m);

public sealed class SaisieDepense
{
    public string Libelle { get; set; } = "";
    public decimal Montant { get; set; }
    public string Colonne { get; set; } = "Lavage";
}

public sealed class NouvelleDemande
{
    public DateOnly Jour { get; set; }
    public string Type { get; set; } = "AjoutDepense";
    public Guid? DepenseId { get; set; }
    public Guid? PassageId { get; set; }
    public string? Libelle { get; set; }
    public decimal? Montant { get; set; }
    public string? Colonne { get; set; }
    public decimal? MontantTtc { get; set; }
    public string? Poste { get; set; }
    public string Motif { get; set; } = "";
}

public sealed record DemandeCorrection(Guid Id, DateOnly Jour, string Type, string Statut, string Motif, string DemandeePar,
    DateTimeOffset DemandeeLe, string? Avant, string Apres);

public sealed record CompteEquipe(Guid Id, string Nom, string Telephone, string Role, bool Actif);

public sealed record RdvGerant(
    Guid Id, string? Client, string Telephone, string Service, DateTimeOffset Debut, DateTimeOffset Fin, string Quand,
    string Statut, bool Passe, bool ClientAPrevenir, string? Origine = null, string? Vehicule = null, int? Annee = null,
    string? Immatriculation = null, string? Categorie = null, string? StatutPrix = null, decimal? PrixTtc = null, string? Options = null,
    string? TelephoneContact = null, string? Commentaire = null);

// Tarifs par catégorie de véhicule : le statut et le prix viennent toujours de l'API.
public sealed record CategorieVehicule(int Id, string Nom, string Silhouette, int Ordre, bool Actif);

public sealed record ModeleVehicule(int Id, string Marque, string Modele, int CategorieVehiculeId, string? Photo);

/// <summary>Prestation du catalogue ; Categorie = Lavage, Detailing ou Mecanique (c'est aussi le poste).</summary>
public sealed record ServiceCatalogue(int Id, string Categorie, string Nom, int? DureeMinutes, decimal? PrixTtc, bool SurDevis, bool Vidange = false);

public sealed record PrixTarif(string Statut, decimal? PrixTtc);

public sealed record CelluleTarif(int CategorieVehiculeId, string Statut, decimal? PrixTtc);

public sealed record LigneGrille(int ServiceId, string Famille, string Nom, int? DureeMinutes, List<CelluleTarif> Cellules);

public sealed record GrilleTarifs(List<CategorieVehicule> Categories, List<LigneGrille> Services);

// Espace client et offres

public sealed record Avantage(string Ref, int OffreId, string Nom, string Cadeau, decimal? Pourcentage, string? Poste, DateTimeOffset? ExpireLe);

public sealed record CarteFidelite(int OffreId, string Nom, int Tampons, int Sur, bool Inscrit, bool Complete);

public sealed record VoitureEnCours(string Immatriculation, string Etape, DateTimeOffset FinPrevueLe, decimal? Montant);

public sealed record Visite(DateTimeOffset PayeeLe, string Poste, decimal Montant, string? Avantage);

public sealed record AccueilClient(string Nom, List<CarteFidelite> Cartes, List<Avantage> Avantages, List<VoitureEnCours> EnCours, List<Visite> Visites);

public sealed record ProfilDuClient(string Nom, string Telephone, DateOnly? DateNaissance, bool AccepteOffres);

public sealed record NouveauJeton(string Jeton);

public sealed record OffreGerant(int Id, string Nom, string? Description, string Etat, DateTimeOffset? DebutLe, DateTimeOffset? FinLe,
    string Declencheur, string? PosteDeclencheur, int? NombrePassages, string Cadeau, string? PosteCadeau, int Quantite,
    decimal? Pourcentage, int? MaxClients, int? ValiditeJours, int Participants, int BonsUtilises, bool Utilisee);

public sealed record ApercuEnvoi(int Destinataires, decimal CoutEstimeUsd, int ParNotification = 0, int ParWhatsApp = 0);

public sealed record OffreCreee(int Id);

/// <summary>Formulaire d'offre de l'admin (création ou modification).</summary>
public sealed class SaisieOffre
{
    public string? Nom { get; set; }
    public string? Description { get; set; }
    public string Declencheur { get; set; } = "Campagne";
    public string? PosteDeclencheur { get; set; }
    public int? NombrePassages { get; set; }
    public string Cadeau { get; set; } = "Remise";
    public string? PosteCadeau { get; set; }
    public int? Quantite { get; set; } = 1;
    public decimal? Pourcentage { get; set; }
    public int? MaxClients { get; set; }
    public int? ValiditeJours { get; set; }
    public DateTimeOffset? DebutLe { get; set; }
    public DateTimeOffset? FinLe { get; set; }

    public static SaisieOffre Depuis(OffreGerant o) => new()
    {
        Nom = o.Nom, Description = o.Description, Declencheur = o.Declencheur, PosteDeclencheur = o.PosteDeclencheur,
        NombrePassages = o.NombrePassages, Cadeau = o.Cadeau, PosteCadeau = o.PosteCadeau, Quantite = o.Quantite,
        Pourcentage = o.Pourcentage, MaxClients = o.MaxClients, ValiditeJours = o.ValiditeJours, DebutLe = o.DebutLe, FinLe = o.FinLe,
    };
}

// Page du matin du gérant : tout est calculé par l'API (GET api/gerant/matin).
public sealed record CompteursMatin(int VoituresDuJour, int RdvAValider, int MessagesATraiter, int AEncaisser, decimal MontantAEncaisser);

public sealed record DecisionMatin(string Sorte, string Texte, string Action, string Lien, Guid? RdvId);

public sealed record VoitureDuJour(
    string Heure, DateTimeOffset Le, string? Voiture, string? Plaque, string? Client, string Prestation, string Poste,
    string Etape, bool EnRetard, Guid? PassageId, Guid? RdvId);

public sealed record DemandeMatin(Guid Id, string Qui, string Prestation, string Quand, string Origine);

public sealed record JourneeMatin(
    string Date, string Horaires, bool Ferme, CompteursMatin Compteurs, List<DecisionMatin> Decisions,
    List<VoitureDuJour> Voitures, List<DemandeMatin> Demandes);

// Tableau de bord de l'admin

public sealed record BilanServiceAdmin(string Nom, decimal Recettes, decimal Depenses, decimal Benefice, int NombreVoitures, decimal? Marge);

public sealed record BilanAdmin(List<BilanServiceAdmin> Services, decimal DepensesCommunes, decimal TotalRecettes, decimal TotalDepenses,
    decimal Benefice, decimal? Marge, int NombreVoitures, decimal? PanierMoyen, decimal Remises);

public sealed record ComparaisonAdmin(DateOnly Du, DateOnly Au, decimal TotalRecettes, decimal Benefice, int NombreVoitures,
    decimal? EvolutionRecettes, decimal? EvolutionBenefice);

public sealed record AValiderAdmin(int CorrectionsEnAttente, List<DemandeCorrection> Corrections, int RendezVousEnAttente,
    int ConversationsATraiter, int VoituresAEncaisser, decimal MontantAEncaisser, List<DateOnly> JoursNonFermes, int AchatsAValider = 0,
    int RemboursementsAValider = 0, decimal MontantRemboursementsAValider = 0, int FacturesAPayer = 0);

public sealed record TableauDeBordAdmin(string Periode, DateOnly Du, DateOnly Au, BilanAdmin Bilan, ComparaisonAdmin Precedente,
    int NouveauxClients, AValiderAdmin AValider);

// Personnel

public sealed record HorairesGarage(string Ouverture, string Fermeture);

public sealed class EmployeEquipe
{
    public Guid Id { get; set; }
    public string Nom { get; set; } = "";
    public string? Telephone { get; set; }
    public string[] Postes { get; set; } = [];
    public bool Actif { get; set; } = true;
    public DateOnly? EmbaucheLe { get; set; }
    public string? Note { get; set; }

    /// <summary>Toujours null pour le gérant.</summary>
    public decimal? SalaireMensuel { get; set; }
}

public sealed record CaseJour(DateOnly Jour, string? Poste, TimeOnly? Debut, TimeOnly? Fin, string? Statut);

public sealed record LigneSemaine(Guid EmployeId, string Nom, string[] Postes, bool Actif, List<CaseJour> Jours);

public sealed record JourSemaine(DateOnly Jour, string Nom, bool Ferme);

public sealed record SemainePersonnel(DateOnly Lundi, List<JourSemaine> Jours, List<LigneSemaine> Employes);

public sealed record LigneJour(Guid EmployeId, string Nom, string? Telephone, string[] Postes, string? Poste, TimeOnly? Debut, TimeOnly? Fin,
    string? Statut, TimeOnly? Arrivee, TimeOnly? Depart, string? Note);

public sealed record PosteJour(string Poste, int Prevus, int Presents, int NonNotes);

public sealed record JourneePersonnel(DateOnly Jour, bool Ferme, List<LigneJour> Employes, List<PosteJour> Postes);

public sealed record BilanMois(int JoursPrevus, int JoursTravailles, int Retards, int Absences, int Conges, int Maladies, int NonNotes,
    double HeuresPrevues);

public sealed record BilanEmploye(Guid EmployeId, string Nom, bool Actif, decimal? SalaireMensuel, BilanMois Bilan);

// Achats et stock

public sealed record CategorieProduitDto(int Id, string Nom, string ColonneCaisse, bool Active);
public sealed record ProduitChoix(Guid Id, string Nom, string? Marque, string? Reference, int CategorieId, string Unite, decimal Quantite);
public sealed record Choix(Guid Id, string Nom);
public sealed record ReferencesAchat(List<CategorieProduitDto> Categories, List<Choix> Fournisseurs, List<Choix> Employes, List<ProduitChoix> Produits);

public sealed record AchatResume(Guid Id, DateOnly Date, string? Fournisseur, string? NumeroFacture, string Categorie, decimal TotalTtc,
    string PayePar, string? Employe, string ModePaiement, bool Paye, string Statut, int Justificatifs, string SaisiPar);

public sealed record LigneAchatDetail(Guid Id, Guid? ProduitId, string Libelle, decimal Quantite, string? Unite, decimal PrixUnitaireHt, decimal TauxTva,
    decimal Remise, decimal TotalHt, decimal TotalTva, decimal TotalTtc);

public sealed record Justificatif(Guid Id, string TypeContenu, long Octets, DateTimeOffset AjouteLe);

public sealed record AchatDetail(Guid Id, DateOnly Date, Guid? FournisseurId, string? Fournisseur, string? MatriculeFournisseur, string? NumeroFacture,
    int CategorieId, string Categorie, List<LigneAchatDetail> Lignes, decimal TotalHt, decimal TotalTva, decimal Timbre, decimal TotalTtc,
    decimal? TotalFacture, decimal? Ecart, string PayePar, string? Employe, string ModePaiement, bool Paye, string Statut, string? Note,
    string SaisiPar, DateTimeOffset SaisiLe, string? ValidePar, DateTimeOffset? ValideLe, string? AnnulePar, DateTimeOffset? AnnuleLe,
    string? MotifAnnulation, Guid? DepenseId, List<Justificatif> Justificatifs, bool PeutValider);

public sealed class SaisieLigneAchat
{
    public Guid? ProduitId { get; set; }
    public string? Libelle { get; set; }
    public decimal? Quantite { get; set; } = 1;
    public decimal? PrixUnitaireHt { get; set; }
    public decimal TauxTva { get; set; } = 19;
    public decimal? Remise { get; set; }
}

public sealed class SaisieAchat
{
    public Guid? FournisseurId { get; set; }
    public DateOnly Date { get; set; }
    public string? NumeroFacture { get; set; }
    public int CategorieId { get; set; }
    public List<SaisieLigneAchat> Lignes { get; set; } = [new()];
    public decimal? Timbre { get; set; }
    public decimal? TotalFacture { get; set; }
    public string PayePar { get; set; } = "Garage";
    public Guid? EmployeId { get; set; }
    public string ModePaiement { get; set; } = "EspecesCaisse";
    public bool Paye { get; set; } = true;
    public string? Note { get; set; }
    public bool ConfirmerDoublon { get; set; }
    public bool ConfirmerEspeces { get; set; }
    public bool DemanderRemboursement { get; set; } = true;
}

public sealed record ProduitStock(Guid Id, string Nom, int CategorieId, string Categorie, string? Marque, string? Reference, string? Compatibilite,
    string Unite, decimal Quantite, decimal CoutMoyen, decimal Valeur, decimal? PrixVente, decimal? SeuilMinimum, bool SousLeSeuil,
    Guid? FournisseurId, string? Fournisseur, string? Emplacement, bool Actif);

public sealed record MouvementStock(Guid Id, string Type, decimal Quantite, decimal CoutUnitaire, decimal QuantiteApres, Guid? AchatId,
    string? Motif, string FaitPar, DateTimeOffset Le);

public sealed record FicheProduit(ProduitStock Produit, List<MouvementStock> Mouvements);
public sealed record EtatStock(List<ProduitStock> Produits, decimal ValeurTotale, int SousLeSeuil, bool VoitLesCouts);

public sealed class SaisieProduit
{
    public string? Nom { get; set; }
    public int CategorieId { get; set; }
    public string? Marque { get; set; }
    public string? Reference { get; set; }
    public string? Compatibilite { get; set; }
    public string Unite { get; set; } = "Piece";
    public decimal? PrixVente { get; set; }
    public decimal? SeuilMinimum { get; set; }
    public Guid? FournisseurId { get; set; }
    public string? Emplacement { get; set; }
    public bool Actif { get; set; } = true;
}

public sealed class FournisseurFiche
{
    public Guid Id { get; set; }
    public string Nom { get; set; } = "";
    public string? MatriculeFiscal { get; set; }
    public string? Telephone { get; set; }
    public string? Adresse { get; set; }
    public string? Note { get; set; }
    public bool Actif { get; set; } = true;
    public int NombreAchats { get; set; }
    public decimal TotalAchats { get; set; }
    public decimal AchatsAPayer { get; set; }
}

// Remboursements et factures à payer
public sealed record Reglement(Guid Id, string Type, decimal Montant, DateOnly Jour, string Mode, string? Note, string FaitPar, DateTimeOffset FaitLe,
    bool Annule, bool EstAnnulation, Guid? DepenseId);

public sealed record Remboursement(Guid Id, Guid AchatId, string Beneficiaire, decimal MontantDemande, decimal? MontantApprouve, decimal TotalVerse,
    decimal Reste, string Statut, string? Note, string? MotifRefus, bool AutoApprouvee, string CreePar, DateTimeOffset CreeLe,
    DateTimeOffset? SoumiseLe, string? DecidePar, DateTimeOffset? DecideLe, List<Reglement> Versements);

public sealed record EcritureJournal(string Objet, string Action, string? Details, string? Motif, string FaitPar, DateTimeOffset Le);

public sealed record SuiviAchat(decimal? ResteAPayer, List<Reglement> Paiements, Remboursement? Remboursement, int DemandesRefusees,
    bool PeutDemander, bool PeutApprouver, bool PeutPayer, List<EcritureJournal> Historique);

public sealed record RemboursementResume(Guid Id, Guid AchatId, DateOnly DateAchat, string? Fournisseur, string Beneficiaire,
    decimal MontantDemande, decimal? MontantApprouve, decimal TotalVerse, decimal Reste, string Statut, DateTimeOffset? SoumiseLe);

public sealed record ListeRemboursements(List<RemboursementResume> Demandes, decimal AVerser, decimal EnAttente);

public sealed record FactureAPayer(Guid AchatId, DateOnly Date, string? Fournisseur, string? NumeroFacture, decimal TotalTtc, decimal DejaPaye,
    decimal Reste);

public sealed class SaisieReglement
{
    public decimal? Montant { get; set; }
    public DateOnly Jour { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string Mode { get; set; } = "EspecesCaisse";
    public string? Note { get; set; }
    public bool ConfirmerEspeces { get; set; }
}

// Consommation par service et sorties vers les voitures
public sealed record LigneFiche(Guid Id, Guid ProduitId, string Produit, string Unite, int? CategorieVehiculeId, string? CategorieVehicule,
    decimal QuantiteParVoiture, decimal VoituresParUnite, decimal? CoutParVoiture, string? Note);

public sealed record ServiceFiche(int ServiceId, string Service, List<LigneFiche> Lignes);
public sealed record ChoixProduit(Guid Id, string Nom, string Unite, decimal Quantite);
public sealed record ChoixCategorie(int Id, string Nom);

public sealed record Fiches(List<ServiceFiche> Services, List<ChoixProduit> Produits, List<ChoixCategorie> Categories, bool Automatique,
    bool PeutModifier, bool VoitLesCouts);

public sealed record SortieStock(Guid Id, Guid ProduitId, string Produit, string Unite, decimal Quantite, decimal? Cout, string Type, string? Motif,
    string FaitPar, DateTimeOffset Le, bool Annulee);

public sealed record PropositionFiche(Guid ProduitId, string Produit, string Unite, decimal Quantite, decimal Disponible);

public sealed record VoitureStock(Guid PassageId, string Immatriculation, string? Modele, string Travaux, string? Service, string Etape,
    decimal? MontantTtc, List<SortieStock> Sorties, decimal? CoutProduits, decimal? Marge, List<PropositionFiche> Fiche, bool FicheAppliquee,
    List<ChoixProduit> Produits, bool VoitLesCouts);

public sealed class SaisieLigneFiche
{
    public int ServiceId { get; set; }
    public Guid? ProduitId { get; set; }
    public int? CategorieVehiculeId { get; set; }
    public decimal? QuantiteParVoiture { get; set; }
    public string? Note { get; set; }
}

/// <summary>Réponse 409 d'un achat : doublon possible ou gros paiement en espèces, à confirmer.</summary>
public sealed record ConflitAchat(string Erreur, Guid? AchatId, string? Confirmation);
// Postes de travail et contrôle qualité (mêmes noms que l'API ; énumérations en texte).
public sealed record DefautControle(string Section, string Libelle, string? Note);

public sealed record VoiturePoste(
    Guid Id, string Immatriculation, string? Modele, string? Couleur, string Travaux, string Poste, string Etape,
    string FinPrevue, bool EnRetard, string? Controle, int Tour, string? RemarqueControle, List<DefautControle> Defauts,
    string? ObjetsLaisses, int Degats, int EtapesFaites, int EtapesTotal, int Blocages, string? Moteur = null, bool AControlerParMoi = false);

public sealed record AccesMecanique(Guid Id, string Nom, string? Motif, DateOnly Jour, string Statut, DateTimeOffset DemandeeLe,
    string? DecideePar, DateTimeOffset? DecideeLe);

public sealed record MonPoste(string[] Postes, bool PeutAgir, bool PeutDemanderMecanique, AccesMecanique? AccesMecanique, List<VoiturePoste> Voitures, Reussites Reussites);

public sealed record Reussites(int Controlees, int PremierCoup);

public sealed record VoitureQualite(Guid PassageId, string Immatriculation, string? Modele, string? Couleur, string Poste, string Travaux,
    string Etape, string? Statut, int Tour, DateTimeOffset? DemandeLe, string? DemandePar, string? ControlePar, DateTimeOffset? ControleLe);

public sealed class PointFiche
{
    public int Id { get; set; }
    public string Section { get; set; } = "";
    public string Libelle { get; set; } = "";
    public string? Resultat { get; set; }
    public string? Note { get; set; }
    /// <summary>Point vital : « N/A » n'est pas proposé.</summary>
    public bool Vital { get; set; }
}

public sealed record RappelReception(int? Kilometrage, string? Carburant, string? ObjetsLaisses, int Degats, int Photos);

public sealed record FicheControle(VoitureQualite Voiture, string? Remarque, bool Modifiable, List<PointFiche> Points, RappelReception? Reception,
    List<LigneTravail> Etapes, bool CocheesTropVite, CompteRendu? CompteRendu, Vidange? Vidange = null, string? Refus = null);

public sealed class PointControleEdition
{
    public int Id { get; set; }
    public string Section { get; set; } = "";
    public string Libelle { get; set; } = "";
    public string[] Postes { get; set; } = [];
    public int Ordre { get; set; }
    public bool Actif { get; set; } = true;
    public int[] SaufServices { get; set; } = [];
    public bool VidangeSeulement { get; set; }
    public bool Vital { get; set; }
}

public sealed record ReglageQualite(bool Obligatoire);

// Accès des profils
public sealed record ProfilEquipe(string Role, string Nom);

public sealed record ModuleAppli(string Cle, string Nom, string Description, string Groupe);

public sealed record DroitsProfils(List<ProfilEquipe> Profils, List<ModuleAppli> Modules, Dictionary<string, string[]> Acces);

// ---------- Tableau de bord des achats (lot 4) ----------

public sealed record MontantParNom(string Nom, decimal Montant, int Nombre);

public sealed record RemboursementsPeriode(int Demandes, decimal MontantDemande, decimal MontantApprouve, int Refusees, decimal Verse,
    int EnAttenteDecision, decimal ResteARembourser);

public sealed record StockPeriode(decimal ValeurActuelle, int Produits, int SousLeSeuil, decimal Entrees, decimal SortiesVoitures, decimal Corrections);

public sealed record ProduitConsomme(string Nom, string Unite, decimal Quantite, decimal Cout);

public sealed record ConsommationParService(string Service, int Voitures, decimal Cout, decimal CoutMoyen);

public sealed record TableauAchats(DateOnly Du, DateOnly Au, decimal TotalTtc, decimal TotalHt, decimal TotalTva, decimal Timbres,
    int NombreAchats, int AValider, decimal MontantAValider, int Annules, decimal FacturesAPayer, int NombreFacturesAPayer,
    List<MontantParNom> ParCategorie, List<MontantParNom> ParFournisseur, List<MontantParNom> ParPayeur, List<MontantParNom> ParMode,
    List<MontantParNom> ParMois, RemboursementsPeriode Remboursements, StockPeriode Stock, List<ProduitConsomme> ProduitsConsommes,
    List<ConsommationParService> ConsommationParService);

/// <summary>Un fichier reçu de l'API, à enregistrer sur l'appareil.</summary>
public sealed record FichierTelecharge(string Nom, string Type, byte[] Contenu);

// Fiche de travail d'une voiture, historique, méthodes
public sealed record LigneTravail(Guid Id, string Section, string Libelle, string? Consigne, bool Securite, string Statut, string? Par,
    DateTimeOffset? Le, string? Note);

public sealed record CompteRendu(int Kilometrage, string? Constat, string TravauxFaits, string? Pieces, string? AFairePlusTard,
    int? ProchainKilometrage, DateOnly? ProchaineDate, string? Par, DateTimeOffset Le);

public sealed class SaisieCompteRendu
{
    public int? Kilometrage { get; set; }
    public string? Constat { get; set; }
    public string? TravauxFaits { get; set; }
    public string? Pieces { get; set; }
    public string? AFairePlusTard { get; set; }
    public int? ProchainKilometrage { get; set; }
    public DateOnly? ProchaineDate { get; set; }
    public bool Confirmer { get; set; }
}

public sealed record SignalementAtelier(Guid Id, string Type, string Titre, string Texte, string? Par, DateTimeOffset Le, string? Reponse,
    string? ReponduPar, DateTimeOffset? ReponduLe);

public sealed record ControlePasse(string Statut, int Tour, string? Par, DateTimeOffset? Le, string? Remarque, List<string> Defauts, bool AutoControle);

public sealed record TravailPasse(Guid PassageId, DateTimeOffset RecueLe, string Poste, string Travaux, string Etape, int? Kilometrage,
    CompteRendu? CompteRendu, List<LigneTravail> Etapes, ControlePasse? Controle, List<string> Produits, List<SignalementAtelier> Signalements,
    string? Exception);

public sealed record FicheTravail(Guid PassageId, string Immatriculation, string? Modele, string? Couleur, string Travaux, string Poste, string Etape,
    bool PeutAgir, bool Commencee, string? Controle, string? RemarqueControle, List<DefautControle> Defauts, List<LigneTravail> Etapes,
    CompteRendu? CompteRendu, int? KilometrageReception, List<SignalementAtelier> Signalements, RappelReception? Reception, List<TravailPasse> Historique,
    bool ParBloc, List<string> SouventRepris, bool EstVidange = false, Vidange? Vidange = null,
    bool ControleParUnAutre = false);

// Vidange guidée

/// <summary>Valeurs techniques d'un moteur ; un champ vide = pas trouvé, à lire dans le carnet.</summary>
public sealed class ValeursVidange
{
    public string? Viscosite { get; set; }
    public string? Norme { get; set; }
    public decimal? Litres { get; set; }
    public string? NoteLitres { get; set; }
    public string? FiltreHuile { get; set; }
    public string? FiltreAir { get; set; }
    public string? FiltreHabitacle { get; set; }
    public string? FiltreCarburant { get; set; }
    /// <summary>Constructeur, MemeMoteur ou NonOfficiel ; null sans quantité.</summary>
    public string? NiveauLitres { get; set; }
    /// <summary>Inconnu, Cartouche ou Visse.</summary>
    public string TypeFiltre { get; set; } = "Inconnu";
    public string? OutilFiltre { get; set; }
    public decimal? CoupleFiltre { get; set; }
    public string? OutilBouchon { get; set; }
    public decimal? CoupleBouchon { get; set; }
    public string? JointBouchon { get; set; }
    public string? AutresOutils { get; set; }
    public string? Attention { get; set; }

    public string? Huile => Viscosite is null && Norme is null ? null : $"{Viscosite} {Norme}".Trim();
    public static string Nombre(decimal v) => v.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));
}

public sealed class FicheMoteur
{
    public int Id { get; set; }
    public string Marque { get; set; } = "";
    public string Modele { get; set; } = "";
    public string Moteur { get; set; } = "";
    public string? CodeMoteur { get; set; }
    /// <summary>Essence ou Diesel.</summary>
    public string Carburant { get; set; } = "Diesel";
    public int? AnneeDebut { get; set; }
    public int? AnneeFin { get; set; }
    public ValeursVidange Valeurs { get; set; } = new();
    public bool Verifiee { get; set; }
    public string? VerifieePar { get; set; }
    public DateTimeOffset? VerifieeLe { get; set; }
    public string? Sources { get; set; }
    public bool Actif { get; set; } = true;
    /// <summary>Quantités notées par les techniciens, la plus récente d'abord.</summary>
    public List<decimal>? LitresVerses { get; set; }
    public List<SourceFiche>? SourcesLues { get; set; }

    public string Annees => (AnneeDebut, AnneeFin) switch
    {
        ({ } a, { } b) => $"{a} à {b}",
        ({ } a, null) => $"depuis {a}",
        (null, { } b) => $"jusqu'à {b}",
        _ => "",
    };
}

public sealed record MoteurSansFiche(string Moteur, string Carburant, int Voitures, decimal? Litres, string? Huile, string? Filtres);

public sealed record FichesMoteur(List<FicheMoteur> Fiches, List<MoteurSansFiche> SansFiche);

public sealed record DerniereVidange(int FicheId);

/// <summary>Une valeur lue dans une source. Niveau : Constructeur, MemeMoteur ou NonOfficiel.</summary>
public sealed record SourceFiche(string Donnee, string Valeur, string Nom, string? Lien, string Niveau);

public sealed record SaisieRecherche(string? Marque, string? Modele, string? Moteur, string? Carburant, int? Annee);

public sealed record DisponibiliteRecherche(bool Disponible);

/// <summary>Etat : EnCours, Trouvee, RienTrouve ou Echec.</summary>
public sealed record RechercheFiche(int Id, string Etat, FicheMoteur? Fiche);

public sealed class ChoixVidange
{
    public int? FicheId { get; set; }
    public string? MoteurLibre { get; set; }
    public string? Carburant { get; set; }
    public bool FiltreAir { get; set; }
    public bool FiltreHabitacle { get; set; }
    public bool FiltreCarburant { get; set; }

    public bool Complet => FicheId is not null || (!string.IsNullOrWhiteSpace(MoteurLibre) && Carburant is not null);
}

public sealed record Vidange(int? FicheId, string Moteur, string Carburant, bool FicheVerifiee, ValeursVidange Valeurs, List<string> Outils, bool AvecFiltreAir,
    bool AvecFiltreHabitacle, bool AvecFiltreCarburant, decimal? LitresVerses, string? HuileUtilisee, string? FiltresPoses, string? Par, DateTimeOffset? Le);

public sealed class SaisieVidange
{
    public decimal? Litres { get; set; }
    public string? Huile { get; set; }
    public string? Filtres { get; set; }
    public int? Kilometrage { get; set; }
    public int? ProchainKilometrage { get; set; }
    public DateOnly? ProchaineDate { get; set; }
    public string? AFairePlusTard { get; set; }
    public bool ConfirmerLitres { get; set; }
    public bool ConfirmerKilometrage { get; set; }
}

public sealed record VehiculeTrouve(Guid Id, string Immatriculation, string? Modele, string? Client, int Passages, DateTimeOffset? DernierPassage);

public sealed class EtapeMethode
{
    public int Id { get; set; }
    public int? ServiceId { get; set; }
    public string Poste { get; set; } = "Lavage";
    public string Section { get; set; } = "";
    public string Libelle { get; set; } = "";
    public string? Consigne { get; set; }
    public bool Securite { get; set; }
    public int Ordre { get; set; }
    public bool Actif { get; set; } = true;
}

public sealed record Methode(int? ServiceId, string Poste, string Nom, List<EtapeMethode> Etapes);

// Garage sans l'admin : routines, remplaçant, suivi
public sealed record TacheJour(int Id, string Moment, string Libelle, int Ordre, bool Actif, string? Par, DateTimeOffset? Le);

public sealed record RoutinesJour(DateOnly Jour, bool Ferme, List<TacheJour> Taches);

public sealed record AbsencePrevue(Guid Id, DateOnly Du, DateOnly Au, string Remplacant, bool AccepterRendezVous, bool EnCours);

public sealed record ReglesAutonomie(bool EtapesObligatoires, bool ControleObligatoire, bool ValiderParBloc, bool VidangeParUnAutre = false);

public sealed record PointSuivi(string Titre, string Texte, string Lien, bool Urgent);

public sealed record PointPreparation(bool Ok, string Titre, string Texte, string Lien);

public sealed record CompteRemplacant(Guid Id, string Nom, string Role);

public sealed record Autonomie(ReglesAutonomie Regles, AbsencePrevue? Absence, List<CompteRemplacant> Comptes, List<PointPreparation> Preparation,
    List<PointSuivi> Maintenant, List<PointSuivi> SeptJours, int OuvertureFaites, int OuvertureTotal, int FermetureFaites, int FermetureTotal,
    int VoituresFinies);
