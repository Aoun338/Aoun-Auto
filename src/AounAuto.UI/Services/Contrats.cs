namespace AounAuto.UI.Services;

// Contrats JSON de l'API (mêmes noms de champs, en camelCase côté JSON).

public sealed record ReponseCode(string Message, string? CodeSimulation);

public sealed record ReponseConnexion(string Jeton, string Nom, string[] Roles);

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
    string? CategorieVehicule = null, string? Silhouette = null, string? Photo = null, Guid VehiculeId = default, bool Inspectee = false);

// Inspection à la réception (mêmes noms que l'API ; énumérations en texte).
public sealed record DegatInspection(string Zone, string Type, string? Note);
public sealed record PhotoInspection(Guid Id, DateTimeOffset AjouteeLe);
public sealed record InspectionVehicule(Guid PassageId, int? Kilometrage, string? Carburant, List<DegatInspection> Degats, List<PhotoInspection> Photos,
    string? ObjetsLaisses, string? Remarque, DateTimeOffset FaiteLe, string? FaitePar, bool Modifiable);
public sealed record PassageHistorique(Guid Id, DateTimeOffset RecueLe, string Travaux, string Etape, decimal? MontantTtc, InspectionVehicule? Inspection);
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
}

public sealed record ResultatEtape(string? EnvoiWhatsApp);

// Caisse

public sealed record ColonneCaisse(string Nom, decimal Recettes, decimal Depenses, decimal Benefice);

public sealed record ResumeCaisse(ColonneCaisse LavageDetailing, ColonneCaisse Mecanique, ColonneCaisse Commun,
    decimal TotalRecettes, decimal TotalDepenses, decimal Benefice, decimal TvaIncluse, int NombreVoitures);

public sealed record RecetteCaisse(Guid PassageId, string Immatriculation, string? Client, string Poste, decimal Montant, DateTimeOffset PayeeLe);

public sealed record DepenseCaisse(Guid Id, string Libelle, decimal Montant, string Colonne);

public sealed record AEncaisser(Guid PassageId, string Immatriculation, string? Client, string Telephone, decimal Montant, DateTimeOffset? PreteLe);

public sealed record CaisseJour(DateOnly Jour, bool Fermee, DateTimeOffset? FermeeLe, string? FermeePar, ResumeCaisse Resume,
    ResumeCaisse? ALaFermeture, decimal? EcartDepuisFermeture, bool ModifieApresFermeture, List<RecetteCaisse> Recettes,
    List<DepenseCaisse> Depenses, List<AEncaisser> AEncaisser, bool ModifiableParComptoir, List<DemandeCorrection> Demandes);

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
    string Statut, bool Passe, bool ClientAPrevenir);

// Tarifs par catégorie de véhicule : le statut et le prix viennent toujours de l'API.
public sealed record CategorieVehicule(int Id, string Nom, string Silhouette, int Ordre, bool Actif);

public sealed record ModeleVehicule(int Id, string Marque, string Modele, int CategorieVehiculeId, string? Photo);

public sealed record CelluleTarif(int CategorieVehiculeId, string Statut, decimal? PrixTtc);

public sealed record LigneGrille(int ServiceId, string Famille, string Nom, int? DureeMinutes, List<CelluleTarif> Cellules);

public sealed record GrilleTarifs(List<CategorieVehicule> Categories, List<LigneGrille> Services);
