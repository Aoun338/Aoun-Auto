namespace AounAuto.UI.Services;

/// <summary>Textes français des devis (valeurs de l'API → libellés de l'écran).</summary>
public static class NomsDevis
{
    public static string Statut(string statut, bool expire = false) => statut switch
    {
        "APreparer" => "À chiffrer",
        "AValider" => "À valider",
        "Envoye" => expire ? "Expiré" : "Chez le client",
        "Accepte" => "Accepté",
        "Refuse" => "Refusé",
        "Annule" => "Annulé",
        _ => statut,
    };

    public static string Puce(string statut, bool expire = false) => "aa-puce aa-puce--" + statut switch
    {
        "Accepte" => "succes",
        "Refuse" => "alerte",
        "Envoye" => expire ? "alerte" : "info",
        "AValider" or "APreparer" => "alerte",
        _ => "neutre",
    };

    /// <summary>Ce que le mécanicien doit savoir : peut-il commencer la réparation ?</summary>
    public static string PourLePoste(string statut) => statut switch
    {
        "Accepte" => "Le client est d'accord : vous pouvez réparer",
        "Refuse" => "Le client a refusé le devis",
        "Envoye" => "Devis chez le client : attendez son accord",
        _ => "Devis en préparation : attendez l'accord du client",
    };

    public static string Numero(int numero) => $"Devis n° {numero}";

    public static readonly (string Valeur, string Nom)[] Types = [("Piece", "Pièce"), ("MainOeuvre", "Main-d'œuvre"), ("Autre", "Autre")];
}
