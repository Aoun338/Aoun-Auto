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
    string Etape, decimal? MontantTtc, DateTimeOffset RecueLe, string Poste, string FinPrevue, bool EnRetard);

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
}

public sealed record ResultatEtape(string? EnvoiWhatsApp);

public sealed record RdvGerant(
    Guid Id, string? Client, string Telephone, string Service, DateTimeOffset Debut, DateTimeOffset Fin, string Quand,
    string Statut, bool Passe, bool ClientAPrevenir);
