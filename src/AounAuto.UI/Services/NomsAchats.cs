namespace AounAuto.UI.Services;

/// <summary>Textes français des achats et du stock (valeurs de l'API → libellés de l'écran).</summary>
public static class NomsAchats
{
    public static string Dt(decimal montant) => $"{montant:0.000} DT";

    public static string Date(DateOnly jour) => $"{jour.Day:00}/{jour.Month:00}/{jour.Year}";

    public static string Quantite(decimal quantite, string? unite) => $"{quantite:0.###} {Unite(unite, quantite)}".TrimEnd();

    public static string Unite(string? unite, decimal quantite = 2) => unite switch
    {
        "Piece" => quantite > 1 ? "pièces" : "pièce",
        "Litre" => "L",
        "Kilogramme" => "kg",
        "Metre" => "m",
        _ => "",
    };

    public static readonly (string Valeur, string Nom)[] Unites = [("Piece", "Pièce"), ("Litre", "Litre"), ("Kilogramme", "Kilo"), ("Metre", "Mètre")];

    public static readonly (string Valeur, string Nom)[] PayeursAchat =
        [("Garage", "Le garage"), ("Proprietaire", "Moi, de ma poche (propriétaire)"), ("Employe", "Un employé, de sa poche")];

    public static string Payeur(string payePar, string? employe = null) => payePar switch
    {
        "Garage" => "Le garage",
        "Proprietaire" => "Le propriétaire (de sa poche)",
        "Employe" => $"{employe ?? "Un employé"} (de sa poche)",
        _ => payePar,
    };

    public static readonly (string Valeur, string Nom)[] Modes =
    [
        ("EspecesCaisse", "Espèces de la caisse"), ("EspecesHorsCaisse", "Espèces hors caisse"), ("Carte", "Carte bancaire"),
        ("Virement", "Virement"), ("Cheque", "Chèque"),
    ];

    public static string Mode(string mode) => Modes.FirstOrDefault(m => m.Valeur == mode).Nom ?? mode;

    public static string Statut(string statut) => statut switch
    {
        "AValider" => "À valider",
        "Valide" => "Validé",
        "Annule" => "Annulé",
        _ => statut,
    };

    public static string ClasseStatut(string statut) => statut switch
    {
        "AValider" => "aa-etiquette aa-etiquette--attente",
        "Valide" => "aa-etiquette aa-etiquette--ok",
        _ => "aa-etiquette aa-etiquette--neutre",
    };

    public static string StatutRemboursement(string statut) => statut switch
    {
        "Brouillon" => "Brouillon",
        "Soumise" => "À décider",
        "Approuvee" => "Approuvée, à verser",
        "Refusee" => "Refusée",
        "PartiellementRemboursee" => "En partie remboursée",
        "Remboursee" => "Remboursée",
        _ => statut,
    };

    public static string ClasseRemboursement(string statut) => statut switch
    {
        "Soumise" or "Approuvee" or "PartiellementRemboursee" => "aa-etiquette aa-etiquette--attente",
        "Remboursee" => "aa-etiquette aa-etiquette--ok",
        "Refusee" => "aa-etiquette aa-etiquette--alerte",
        _ => "aa-etiquette aa-etiquette--neutre",
    };

    public static string StatutCommande(string statut) => statut switch
    {
        "AValider" => "À valider",
        "Validee" => "Validée, à envoyer",
        "Envoyee" => "Envoyée",
        "RecueEnPartie" => "Reçue en partie",
        "Recue" => "Reçue",
        "Annulee" => "Annulée",
        _ => statut,
    };

    public static string ClasseCommande(string statut) => statut switch
    {
        "AValider" or "Validee" or "RecueEnPartie" => "aa-etiquette aa-etiquette--attente",
        "Recue" => "aa-etiquette aa-etiquette--ok",
        _ => "aa-etiquette aa-etiquette--neutre",
    };

    /// <summary>Jour et heure de Tunis (UTC+1 toute l'année).</summary>
    public static string Heure(DateTimeOffset le) => le.ToOffset(TimeSpan.FromHours(1)).ToString("dd/MM HH:mm");

    public static string Mouvement(string type) => type switch
    {
        "Achat" => "Achat",
        "AnnulationAchat" => "Achat annulé",
        "Correction" => "Correction",
        "SortieVoiture" => "Sortie vers une voiture",
        "ConsommationPrestation" => "Fiche de consommation",
        "AnnulationSortie" => "Sortie annulée",
        _ => type,
    };

    public static string Colonne(string colonne) => colonne switch
    {
        "Lavage" => "Lavage",
        "Detailing" => "Detailing",
        "Mecanique" => "Mécanique",
        "Commun" => "Commun",
        _ => colonne,
    };
}
