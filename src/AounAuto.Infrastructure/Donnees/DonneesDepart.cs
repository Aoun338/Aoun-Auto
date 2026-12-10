using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Offres;

namespace AounAuto.Infrastructure.Donnees;

/// <summary>
/// Catalogue et réglages de départ (docs/PROMPT.md), à confirmer par Oussama.
/// Le gérant les modifie ensuite dans l'appli : ce ne sont que des valeurs initiales.
/// </summary>
internal static class DonneesDepart
{
    public static readonly object[] Services =
    [
        Service(1, Categorie.Lavage, "Lavage simple extérieur", 30, 20.000m, 1, Prestations.LavageExterieur),
        Service(2, Categorie.Lavage, "Lavage complet (intérieur + extérieur)", 60, 35.000m, 2, Prestations.LavageComplet),
        Service(3, Categorie.Lavage, "Lavage premium (complet + cire + pneus brillants)", 90, 60.000m, 3, Prestations.LavageComplet),
        Service(4, Categorie.Detailing, "Nettoyage intérieur approfondi", 120, 120.000m, 1, Prestations.DetailingInterieur),
        Service(5, Categorie.Detailing, "Detailing intérieur complet (shampoing sièges, tapis, plastiques)", 180, 180.000m, 2, Prestations.DetailingInterieur),
        Service(6, Categorie.Detailing, "Polissage 1 étape (brillance)", 240, 300.000m, 3, Prestations.Polissage),
        // « 1 jour » = journée d'ouverture complète, 8 h à 18 h.
        Service(7, Categorie.Detailing, "Polissage complet (correction multi-étapes + protection)", 600, 500.000m, 4, Prestations.Polissage),
        // Durées de mécanique à confirmer par Oussama.
        Service(8, Categorie.Mecanique, "Diagnostic", null, 30.000m, 1, Prestations.MecaniqueRapide),
        Service(9, Categorie.Mecanique, "Vidange + filtres (main d'œuvre, hors pièces)", null, 40.000m, 2, Prestations.MecaniqueRapide),
        Service(10, Categorie.Mecanique, "Plaquettes de frein (main d'œuvre)", null, 60.000m, 3, Prestations.MecaniqueRapide),
        Service(11, Categorie.Mecanique, "Autres travaux", null, null, 4, Prestations.MecaniqueRapide, estForfait: false),
    ];

    public static readonly object[] Options =
    [
        Option(1, "Désodorisation", 10.000m, null),
        Option(2, "Lavage moteur", 25.000m, null),
        Option(3, "Rénovation des phares", 60.000m, null),
        Option(4, "Traitement céramique", null, null),
        Option(5, "Cire de protection", 20.000m, null),
        Option(6, "Nettoyage siège bébé", 15.000m, null),
        Option(7, "Supplément SUV / 4x4", null, 20m),
        Option(8, "Prise et retour du véhicule à domicile", null, null),
    ];

    // Catégories de carrosserie : noms seulement, aucun prix (la grille tarifaire démarre vide).
    public static readonly object[] CategoriesVehicule =
    [
        CategorieVehicule(1, "Petite citadine", "citadine"),
        CategorieVehicule(2, "Compacte", "compacte"),
        CategorieVehicule(3, "Berline", "berline"),
        CategorieVehicule(4, "SUV", "suv"),
        CategorieVehicule(5, "Grand SUV / 4x4", "grand-suv"),
        CategorieVehicule(6, "Utilitaire", "utilitaire"),
    ];

    // Modèles de référence avec photo d'illustration (crédits : /credits-photos).
    public static readonly object[] ModelesVehicule =
    [
        new { Id = 1, Marque = "Volkswagen", Modele = "Golf 8", CategorieVehiculeId = 2, Photo = "img/vehicules/vw-golf-8" },
        new { Id = 2, Marque = "BMW", Modele = "Série 3", CategorieVehiculeId = 3, Photo = "img/vehicules/bmw-serie-3" },
        new { Id = 3, Marque = "Mercedes-Benz", Modele = "Classe C", CategorieVehiculeId = 3, Photo = "img/vehicules/mercedes-classe-c" },
    ];

    public static readonly ReglagesGarage Reglages = new()
    {
        Id = 1,
        Nom = "Aoun Auto",
        Adresse = "À compléter",
        Ouverture = new TimeOnly(8, 0),
        Fermeture = new TimeOnly(18, 0),
        JoursFermeture = [DayOfWeek.Sunday],
        PostesLavage = 1,
        PostesDetailing = 1,
        PostesMecanique = 1,
        TauxTva = 19m,
        TauxMainOeuvreHoraire = 35.000m,
        MargePieces = 30m,
        DelaiRelanceMinutes = 60,
        // Estimation « Rest of Africa » (tableau SleekFlow, octobre 2026), non vérifiée sur la grille de Meta.
        CoutMessageMarketingUsd = 0.0225m,
        LimiteCodesNouveauxParHeure = 30,
    };

    private static readonly DateTimeOffset Depart = new(2026, 12, 9, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Les offres demandées par Oussama le 09/12/2026 : seule la carte fidélité est active au départ.</summary>
    public static readonly object[] Offres =
    [
        new { Id = 1, Nom = "Carte fidélité", Description = (string?)"5 lavages payés, le 6e est offert.", Etat = EtatOffre.Active,
            Declencheur = TypeDeclencheur.CumulPassages, PosteDeclencheur = (TypePoste?)TypePoste.Lavage, NombrePassages = (int?)5,
            Cadeau = TypeCadeau.PassageOffert, PosteCadeau = (TypePoste?)TypePoste.Lavage, Quantite = 1, Pourcentage = (decimal?)null,
            MaxClients = (int?)50, ValiditeJours = (int?)null, CreeLe = Depart },
        new { Id = 2, Nom = "−20 % sur le premier detailing", Description = (string?)null, Etat = EtatOffre.Brouillon,
            Declencheur = TypeDeclencheur.PremierPassage, PosteDeclencheur = (TypePoste?)TypePoste.Detailing, NombrePassages = (int?)null,
            Cadeau = TypeCadeau.Remise, PosteCadeau = (TypePoste?)TypePoste.Detailing, Quantite = 1, Pourcentage = (decimal?)20m,
            MaxClients = (int?)null, ValiditeJours = (int?)null, CreeLe = Depart },
        new { Id = 3, Nom = "Lavage d'anniversaire", Description = (string?)null, Etat = EtatOffre.Brouillon,
            Declencheur = TypeDeclencheur.Anniversaire, PosteDeclencheur = (TypePoste?)null, NombrePassages = (int?)null,
            Cadeau = TypeCadeau.PassageOffert, PosteCadeau = (TypePoste?)TypePoste.Lavage, Quantite = 1, Pourcentage = (decimal?)null,
            MaxClients = (int?)null, ValiditeJours = (int?)null, CreeLe = Depart },
        new { Id = 4, Nom = "3 lavages offerts après un detailing", Description = (string?)null, Etat = EtatOffre.Brouillon,
            Declencheur = TypeDeclencheur.ApresPassage, PosteDeclencheur = (TypePoste?)TypePoste.Detailing, NombrePassages = (int?)null,
            Cadeau = TypeCadeau.PassageOffert, PosteCadeau = (TypePoste?)TypePoste.Lavage, Quantite = 3, Pourcentage = (decimal?)null,
            MaxClients = (int?)null, ValiditeJours = (int?)90, CreeLe = Depart },
        new { Id = 5, Nom = "Promo Aïd", Description = (string?)"−15 % sur tous les services", Etat = EtatOffre.Brouillon,
            Declencheur = TypeDeclencheur.Campagne, PosteDeclencheur = (TypePoste?)null, NombrePassages = (int?)null,
            Cadeau = TypeCadeau.Remise, PosteCadeau = (TypePoste?)null, Quantite = 1, Pourcentage = (decimal?)15m,
            MaxClients = (int?)null, ValiditeJours = (int?)null, CreeLe = Depart },
    ];

    private static object Service(int id, Categorie categorie, string nom, int? duree, decimal? prix, int ordre, string prestation,
        bool estForfait = true, bool actif = true) =>
        new { Id = id, Categorie = categorie, Nom = nom, DureeMinutes = duree, PrixTtc = prix, EstForfait = estForfait, Actif = actif, Ordre = ordre,
            PrestationCle = (string?)prestation };

    private static object CategorieVehicule(int id, string nom, string silhouette) =>
        new { Id = id, Nom = nom, Silhouette = silhouette, Ordre = id, Actif = true };

    // Ordre d'affichage = Id pour les options de départ.
    private static object Option(int id, string nom, decimal? prix, decimal? pourcentage) =>
        new { Id = id, Nom = nom, PrixFixe = prix, PourcentageSupplement = pourcentage, Actif = true, Ordre = id };
}
