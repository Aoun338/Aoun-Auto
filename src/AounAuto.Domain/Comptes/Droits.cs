namespace AounAuto.Domain.Comptes;

/// <summary>
/// Accès réglables par profil (page « Accès par profil » de l'admin). L'admin a toujours tous les droits ;
/// pour les autres profils, un droit est accordé s'il existe une ligne <see cref="DroitProfil"/> (rôle, droit).
/// </summary>
public static class Droits
{
    public const string StockVoir = "stock.voir";
    public const string AchatsSaisir = "achats.saisir";
    public const string AchatsVoirTous = "achats.voir-tous";
    public const string AchatsValider = "achats.valider";
    public const string StockGerer = "stock.gerer";
    public const string StockCorriger = "stock.corriger";

    /// <summary>Tous les droits, dans l'ordre d'affichage, avec leur nom et ce qu'ils permettent.</summary>
    public static readonly IReadOnlyList<(string Cle, string Module, string Nom, string Detail)> Tous =
    [
        (StockVoir, "Achats et stock", "Voir le stock", "Produits, quantités, emplacements et alertes de stock bas"),
        (AchatsSaisir, "Achats et stock", "Saisir un achat", "Nouvel achat avec sa facture ; voit ses propres achats"),
        (AchatsVoirTous, "Achats et stock", "Voir tous les achats", "Les achats et montants saisis par tout le monde"),
        (StockGerer, "Achats et stock", "Gérer produits et fournisseurs", "Créer et modifier les fiches produit et fournisseur"),
        (AchatsValider, "Achats et stock", "Valider ou annuler un achat", "Contrôle des achats saisis par l'équipe"),
        (StockCorriger, "Achats et stock", "Corriger le stock", "Corriger une quantité après comptage, avec un motif"),
    ];

    public static bool Existe(string droit) => Tous.Any(d => d.Cle == droit);

    /// <summary>Réglage de départ (décision du 14/12/2026) : admin, gérant et comptoir saisissent, l'admin seul valide.</summary>
    public static readonly IReadOnlyList<(string Role, string Droit)> ParDefaut =
    [
        (Roles.Gerant, StockVoir), (Roles.Gerant, AchatsSaisir), (Roles.Gerant, AchatsVoirTous), (Roles.Gerant, StockGerer),
        (Roles.Employe, StockVoir), (Roles.Employe, AchatsSaisir),
    ];

    /// <summary>Profils dont l'admin règle les accès : tous sauf l'admin (tout permis) et le client (espace client à part).</summary>
    public static IEnumerable<string> ProfilsReglables() => Roles.Tous.Where(r => r is not Roles.Admin and not Roles.Client);
}

/// <summary>Un droit accordé à un profil (rôle).</summary>
public class DroitProfil
{
    public string Role { get; set; } = "";
    public string Droit { get; set; } = "";
}
