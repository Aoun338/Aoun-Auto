namespace AounAuto.Domain.Comptes;

/// <summary>
/// Un accès que l'admin règle profil par profil : un module entier (« caisse ») ou un droit plus fin (« achats.valider »).
/// <see cref="Groupe"/> regroupe les lignes sur la page « Accès des profils ».
/// </summary>
public sealed record ModuleAppli(string Cle, string Nom, string Description, string Groupe = Modules.GroupeJournee);

/// <summary>
/// Les accès que l'admin ouvre ou ferme à chaque profil (page « Accès des profils »). Un nouveau module ajoute ici
/// sa clé (avec son groupe), ses accès de départ dans <see cref="ParDefaut"/>, et protège ses routes avec
/// <c>AccesModuleHandler.Politique(cle)</c> ; une migration insère les lignes de départ dans DroitsProfils.
/// L'admin a toujours tout. Ce qui n'est pas dans cette liste (tarifs, catalogue, offres, comptes, réglages, corrections de caisse)
/// reste à l'admin seul. Un accès qui engage de l'argent peut y figurer s'il démarre fermé à tous les profils.
/// </summary>
public static class Modules
{
    public const string GroupeJournee = "Journée du garage";
    public const string GroupeAchats = "Achats et stock";

    public const string Matin = "matin";
    public const string RendezVous = "rendez-vous";
    public const string Messages = "messages";
    public const string Atelier = "atelier";
    public const string Caisse = "caisse";
    public const string Personnel = "personnel";
    public const string Postes = "postes";
    public const string Qualite = "qualite";
    public const string AccesMecanique = "acces-mecanique";

    // Devis
    public const string Devis = "devis";
    public const string DevisDemander = "devis-demander";
    public const string DevisValider = "devis-valider";

    // Achats et stock
    public const string Stock = "stock";
    public const string Achats = "achats";
    public const string AchatsTous = "achats-tous";
    public const string ProduitsFournisseurs = "produits-fournisseurs";
    public const string AchatsValider = "achats-valider";
    public const string StockCorriger = "stock-corriger";
    public const string RemboursementsApprouver = "remboursements-approuver";
    public const string FournisseursPayer = "fournisseurs-payer";
    public const string StockSortir = "stock-sortir";

    public static readonly IReadOnlyList<ModuleAppli> Tous =
    [
        new(Matin, "Page du matin", "Voitures du jour, qui est là, les décisions du jour"),
        new(RendezVous, "Rendez-vous", "Demandes de rendez-vous à valider ou refuser"),
        new(Messages, "Messages WhatsApp", "Conversations avec les clients, reprise de la main sur l'agent"),
        new(Atelier, "Atelier", "Toutes les voitures avec client, téléphone et montant ; réception, inspection, « prête », « payée », avantages"),
        new(Caisse, "Caisse du jour", "Recettes, dépenses, fermeture, demandes de correction"),
        new(Personnel, "Personnel", "Équipe (sans les salaires), planning, présences"),
        new(Postes, "Mon poste", "Voitures du poste, sans nom ni montant du client ; envoi au contrôle qualité"),
        new(Qualite, "Contrôle qualité", "Liste de contrôle avant la remise, validation ou retouche"),
        new(AccesMecanique, "Accès mécanique", "Répondre aux lavagistes qui demandent la mécanique pour la journée"),
        new(Devis, "Préparer les devis", "Chiffrer un devis, l'envoyer à la validation, noter la réponse du client"),
        new(DevisDemander, "Demander un devis depuis son poste", "Écrire le diagnostic et les pièces à prévoir, sans voir les prix ni le client"),
        new(DevisValider, "Valider et envoyer les devis", "Valider les prix : le devis part au client. Demande aussi « Préparer les devis »"),
        new(Stock, "Voir le stock", "Quantités en stock et produits sous le seuil", GroupeAchats),
        new(Achats, "Saisir un achat", "Nouvelle facture ou ticket avec sa photo ; ne voit que ses propres achats", GroupeAchats),
        new(AchatsTous, "Voir tous les achats et les coûts", "Achats de toute l'équipe, coûts et valeur du stock, montants dus aux fournisseurs", GroupeAchats),
        new(ProduitsFournisseurs, "Gérer produits et fournisseurs", "Créer et modifier les fiches produits et fournisseurs", GroupeAchats),
        new(AchatsValider, "Valider ou annuler un achat", "Contrôle des achats saisis par l'équipe ; l'annulation reprend le stock", GroupeAchats),
        new(StockCorriger, "Corriger le stock", "Corriger une quantité après comptage, avec un motif", GroupeAchats),
        new(RemboursementsApprouver, "Approuver et verser les remboursements",
            "Décider des demandes de remboursement d'achats payés de sa poche, noter les versements", GroupeAchats),
        new(FournisseursPayer, "Payer les factures fournisseurs", "Noter le paiement des factures « à payer »", GroupeAchats),
        new(StockSortir, "Sortir du stock vers une voiture", "Noter les produits utilisés pour une voiture de l'atelier, annuler une sortie", GroupeAchats),
    ];

    public static bool Existe(string? cle) => Tous.Any(m => m.Cle == cle);

    /// <summary>Accès de départ de chaque profil (ce que faisait l'appli avant la page des accès).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> ParDefaut = new Dictionary<string, string[]>
    {
        [Roles.Gerant] = [Matin, RendezVous, Messages, Atelier, Caisse, Personnel, Postes, Qualite, AccesMecanique, Devis, DevisDemander,
            Stock, Achats, AchatsTous, ProduitsFournisseurs, StockSortir],
        [Roles.Employe] = [Atelier, Caisse, Postes, Devis, Stock, Achats, StockSortir],
        [Roles.Lavagiste] = [Postes],
        [Roles.Mecanicien] = [Postes, DevisDemander],
        [Roles.Apprenti] = [Postes],
        [Roles.Qualite] = [Qualite],
    };
}

/// <summary>Le profil <see cref="Role"/> a accès au module <see cref="Module"/> (pas de ligne = pas d'accès).</summary>
public class DroitProfil
{
    public string Role { get; set; } = "";
    public string Module { get; set; } = "";
}
