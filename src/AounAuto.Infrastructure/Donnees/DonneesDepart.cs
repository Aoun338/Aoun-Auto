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
        // 19/12/2026 : la rénovation des phares devient une prestation. Désactivée au départ : l'admin saisit la durée,
        // vérifie le prix, l'active dans Catalogue, puis désactive l'option du même nom.
        Service(12, Categorie.Detailing, "Rénovation des phares", null, 60.000m, 5, Prestations.RenovationPhares, actif: false),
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

    // Modèles courants et leur gabarit : le client choisit marque et modèle, l'appli en déduit le gabarit.
    // Les 3 premiers ont une photo d'illustration (crédits : /credits-photos), les autres une silhouette.
    public static readonly object[] ModelesVehicule =
    [
        new { Id = 1, Marque = "Volkswagen", Modele = "Golf 8", CategorieVehiculeId = 2, Photo = "img/vehicules/vw-golf-8" },
        new { Id = 2, Marque = "BMW", Modele = "Série 3", CategorieVehiculeId = 3, Photo = "img/vehicules/bmw-serie-3" },
        new { Id = 3, Marque = "Mercedes-Benz", Modele = "Classe C", CategorieVehiculeId = 3, Photo = "img/vehicules/mercedes-classe-c" },
        new { Id = 4, Marque = "Kia", Modele = "Picanto", CategorieVehiculeId = 1, Photo = "img/vehicules/kia-picanto" },
        new { Id = 5, Marque = "Hyundai", Modele = "i10", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 6, Marque = "Hyundai", Modele = "Grand i10", CategorieVehiculeId = 1, Photo = "img/vehicules/hyundai-grand-i10" },
        new { Id = 7, Marque = "Suzuki", Modele = "Celerio", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 8, Marque = "Suzuki", Modele = "Swift", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 9, Marque = "Peugeot", Modele = "108", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 10, Marque = "Peugeot", Modele = "208", CategorieVehiculeId = 1, Photo = "img/vehicules/peugeot-208" },
        new { Id = 11, Marque = "Renault", Modele = "Clio", CategorieVehiculeId = 1, Photo = "img/vehicules/renault-clio" },
        new { Id = 12, Marque = "Fiat", Modele = "500", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 13, Marque = "Fiat", Modele = "Panda", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 14, Marque = "Toyota", Modele = "Yaris", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 15, Marque = "Citroën", Modele = "C3", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 16, Marque = "Volkswagen", Modele = "Polo", CategorieVehiculeId = 1, Photo = "img/vehicules/vw-polo" },
        new { Id = 17, Marque = "Dacia", Modele = "Sandero", CategorieVehiculeId = 1, Photo = "img/vehicules/dacia-sandero" },
        new { Id = 18, Marque = "Seat", Modele = "Ibiza", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 19, Marque = "Opel", Modele = "Corsa", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 20, Marque = "Ford", Modele = "Fiesta", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 21, Marque = "Kia", Modele = "Rio", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 22, Marque = "Hyundai", Modele = "i20", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 23, Marque = "Chery", Modele = "QQ", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 24, Marque = "Mahindra", Modele = "KUV100", CategorieVehiculeId = 1, Photo = (string?)null },
        new { Id = 25, Marque = "Volkswagen", Modele = "Golf 7", CategorieVehiculeId = 2, Photo = "img/vehicules/vw-golf-7" },
        new { Id = 26, Marque = "Peugeot", Modele = "308", CategorieVehiculeId = 2, Photo = "img/vehicules/peugeot-308" },
        new { Id = 27, Marque = "Renault", Modele = "Mégane", CategorieVehiculeId = 2, Photo = (string?)null },
        new { Id = 28, Marque = "Seat", Modele = "Leon", CategorieVehiculeId = 2, Photo = (string?)null },
        new { Id = 29, Marque = "Ford", Modele = "Focus", CategorieVehiculeId = 2, Photo = (string?)null },
        new { Id = 30, Marque = "Opel", Modele = "Astra", CategorieVehiculeId = 2, Photo = (string?)null },
        new { Id = 31, Marque = "Kia", Modele = "Ceed", CategorieVehiculeId = 2, Photo = (string?)null },
        new { Id = 32, Marque = "Hyundai", Modele = "i30", CategorieVehiculeId = 2, Photo = (string?)null },
        new { Id = 33, Marque = "Citroën", Modele = "C4", CategorieVehiculeId = 2, Photo = (string?)null },
        new { Id = 34, Marque = "Audi", Modele = "A3", CategorieVehiculeId = 2, Photo = (string?)null },
        new { Id = 35, Marque = "Mercedes-Benz", Modele = "Classe A", CategorieVehiculeId = 2, Photo = (string?)null },
        new { Id = 36, Marque = "BMW", Modele = "Série 1", CategorieVehiculeId = 2, Photo = (string?)null },
        new { Id = 37, Marque = "Renault", Modele = "Symbol", CategorieVehiculeId = 2, Photo = "img/vehicules/renault-symbol" },
        new { Id = 38, Marque = "Dacia", Modele = "Logan", CategorieVehiculeId = 2, Photo = "img/vehicules/dacia-logan" },
        new { Id = 39, Marque = "Fiat", Modele = "Tipo", CategorieVehiculeId = 2, Photo = "img/vehicules/fiat-tipo" },
        new { Id = 40, Marque = "Peugeot", Modele = "301", CategorieVehiculeId = 2, Photo = "img/vehicules/peugeot-301" },
        new { Id = 41, Marque = "Citroën", Modele = "C-Elysée", CategorieVehiculeId = 2, Photo = "img/vehicules/citroen-c-elysee" },
        new { Id = 42, Marque = "Hyundai", Modele = "Accent", CategorieVehiculeId = 2, Photo = "img/vehicules/hyundai-accent" },
        new { Id = 43, Marque = "Audi", Modele = "A4", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 44, Marque = "Volkswagen", Modele = "Passat", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 45, Marque = "Volkswagen", Modele = "Jetta", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 46, Marque = "Peugeot", Modele = "508", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 47, Marque = "Toyota", Modele = "Corolla", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 48, Marque = "Hyundai", Modele = "Elantra", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 49, Marque = "Hyundai", Modele = "Sonata", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 50, Marque = "Kia", Modele = "Cerato", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 51, Marque = "Skoda", Modele = "Octavia", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 52, Marque = "Mercedes-Benz", Modele = "Classe E", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 53, Marque = "BMW", Modele = "Série 5", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 54, Marque = "Audi", Modele = "A6", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 55, Marque = "Chery", Modele = "Arrizo 5", CategorieVehiculeId = 3, Photo = (string?)null },
        new { Id = 56, Marque = "Peugeot", Modele = "2008", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 57, Marque = "Peugeot", Modele = "3008", CategorieVehiculeId = 4, Photo = "img/vehicules/peugeot-3008" },
        new { Id = 58, Marque = "Renault", Modele = "Captur", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 59, Marque = "Renault", Modele = "Kadjar", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 60, Marque = "Dacia", Modele = "Duster", CategorieVehiculeId = 4, Photo = "img/vehicules/dacia-duster" },
        new { Id = 61, Marque = "Kia", Modele = "Sportage", CategorieVehiculeId = 4, Photo = "img/vehicules/kia-sportage" },
        new { Id = 62, Marque = "Kia", Modele = "Seltos", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 63, Marque = "Hyundai", Modele = "Tucson", CategorieVehiculeId = 4, Photo = "img/vehicules/hyundai-tucson" },
        new { Id = 64, Marque = "Hyundai", Modele = "Creta", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 65, Marque = "Volkswagen", Modele = "T-Roc", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 66, Marque = "Volkswagen", Modele = "Tiguan", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 67, Marque = "Nissan", Modele = "Qashqai", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 68, Marque = "Seat", Modele = "Ateca", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 69, Marque = "Ford", Modele = "Kuga", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 70, Marque = "Toyota", Modele = "RAV4", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 71, Marque = "Haval", Modele = "Jolion", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 72, Marque = "Chery", Modele = "Tiggo 4", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 73, Marque = "Chery", Modele = "Tiggo 7", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 74, Marque = "MG", Modele = "ZS", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 75, Marque = "Suzuki", Modele = "Vitara", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 76, Marque = "Citroën", Modele = "C5 Aircross", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 77, Marque = "BMW", Modele = "X1", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 78, Marque = "Mercedes-Benz", Modele = "GLA", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 79, Marque = "Audi", Modele = "Q3", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 80, Marque = "Geely", Modele = "Coolray", CategorieVehiculeId = 4, Photo = (string?)null },
        new { Id = 81, Marque = "Toyota", Modele = "Land Cruiser", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 82, Marque = "Hyundai", Modele = "Santa Fe", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 83, Marque = "Kia", Modele = "Sorento", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 84, Marque = "Volkswagen", Modele = "Touareg", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 85, Marque = "BMW", Modele = "X5", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 86, Marque = "Mercedes-Benz", Modele = "GLE", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 87, Marque = "Audi", Modele = "Q7", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 88, Marque = "Land Rover", Modele = "Range Rover", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 89, Marque = "Mitsubishi", Modele = "Pajero", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 90, Marque = "Nissan", Modele = "Patrol", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 91, Marque = "Mahindra", Modele = "Scorpio", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 92, Marque = "Toyota", Modele = "Hilux", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 93, Marque = "Isuzu", Modele = "D-Max", CategorieVehiculeId = 5, Photo = "img/vehicules/isuzu-d-max" },
        new { Id = 94, Marque = "Mitsubishi", Modele = "L200", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 95, Marque = "Nissan", Modele = "Navara", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 96, Marque = "Ford", Modele = "Ranger", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 97, Marque = "Volkswagen", Modele = "Amarok", CategorieVehiculeId = 5, Photo = (string?)null },
        new { Id = 98, Marque = "Renault", Modele = "Kangoo", CategorieVehiculeId = 6, Photo = "img/vehicules/renault-kangoo" },
        new { Id = 99, Marque = "Peugeot", Modele = "Partner", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 100, Marque = "Citroën", Modele = "Berlingo", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 101, Marque = "Dacia", Modele = "Dokker", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 102, Marque = "Volkswagen", Modele = "Caddy", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 103, Marque = "Fiat", Modele = "Doblo", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 104, Marque = "Peugeot", Modele = "Expert", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 105, Marque = "Renault", Modele = "Trafic", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 106, Marque = "Mercedes-Benz", Modele = "Vito", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 107, Marque = "Renault", Modele = "Master", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 108, Marque = "Peugeot", Modele = "Boxer", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 109, Marque = "Citroën", Modele = "Jumper", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 110, Marque = "Fiat", Modele = "Ducato", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 111, Marque = "Ford", Modele = "Transit", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 112, Marque = "Mercedes-Benz", Modele = "Sprinter", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 113, Marque = "Toyota", Modele = "Hiace", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 114, Marque = "Iveco", Modele = "Daily", CategorieVehiculeId = 6, Photo = (string?)null },
        new { Id = 115, Marque = "Volkswagen", Modele = "T-Cross", CategorieVehiculeId = 4, Photo = (string?)null },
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

    /// <summary>
    /// Liste de contrôle qualité de départ : remise au client (toutes les voitures), extérieur et intérieur (lavage et detailing),
    /// finition detailing, mécanique. L'admin la modifie ensuite dans l'appli (page Contrôle qualité → Points de contrôle).
    /// </summary>
    public static readonly object[] PointsControle =
    [
        Point(1, "Remise au client", "Kilométrage et carburant identiques à l'état des lieux", []),
        Point(2, "Remise au client", "Aucun nouveau dégât par rapport à l'état des lieux (rayure, bosse, éclat)", []),
        Point(3, "Remise au client", "Objets personnels du client présents et remis à leur place", []),
        Point(4, "Remise au client", "Siège, rétroviseurs et radio réglés comme à l'arrivée", []),
        Point(5, "Remise au client", "Protections retirées (housses, tapis papier, protège-volant)", []),
        Point(6, "Extérieur", "Carrosserie propre, sans trace de shampooing ni coulure", [TypePoste.Lavage, TypePoste.Detailing], [4, 5, 12]),
        Point(7, "Extérieur", "Carrosserie séchée : aucune goutte ni trace d'eau", [TypePoste.Lavage, TypePoste.Detailing], [4, 5, 12]),
        Point(8, "Extérieur", "Vitres, pare-brise et rétroviseurs sans trace ni voile", [TypePoste.Lavage, TypePoste.Detailing], [4, 5, 12]),
        Point(9, "Extérieur", "Optiques avant et arrière propres", [TypePoste.Lavage, TypePoste.Detailing], [4, 5]),
        Point(10, "Extérieur", "Jantes et étriers propres, sans poussière de frein", [TypePoste.Lavage, TypePoste.Detailing], [4, 5, 12]),
        Point(11, "Extérieur", "Pneus propres (brillants si c'est prévu), sans projection sur la carrosserie", [TypePoste.Lavage, TypePoste.Detailing], [4, 5, 12]),
        Point(12, "Extérieur", "Passages de roue et bas de caisse rincés", [TypePoste.Lavage, TypePoste.Detailing], [4, 5, 12]),
        Point(13, "Extérieur", "Encadrements, seuils de porte et trappe à carburant essuyés", [TypePoste.Lavage, TypePoste.Detailing], [4, 5, 12]),
        Point(14, "Intérieur", "Sols, tapis et coffre aspirés", [TypePoste.Lavage, TypePoste.Detailing], [1, 6, 7, 12]),
        Point(15, "Intérieur", "Sièges propres, sans tache ni miette (rails compris)", [TypePoste.Lavage, TypePoste.Detailing], [1, 6, 7, 12]),
        Point(16, "Intérieur", "Tableau de bord, console et contre-portes dépoussiérés", [TypePoste.Lavage, TypePoste.Detailing], [1, 6, 7, 12]),
        Point(17, "Intérieur", "Vitres intérieures sans buée ni trace", [TypePoste.Lavage, TypePoste.Detailing], [1, 6, 7, 12]),
        Point(18, "Intérieur", "Volant, poignées et ceintures propres", [TypePoste.Lavage, TypePoste.Detailing], [1, 6, 7, 12]),
        Point(19, "Intérieur", "Aucune odeur forte de produit, aucune humidité", [TypePoste.Lavage, TypePoste.Detailing], [1, 6, 7, 12]),
        Point(20, "Detailing", "Peinture vérifiée à la lampe : ni hologramme ni micro-rayure", [TypePoste.Detailing], [4, 5, 12]),
        Point(21, "Detailing", "Aucun résidu de polish ou de cire (joints, logos, plastiques)", [TypePoste.Detailing], [4, 5, 12]),
        Point(22, "Detailing", "Plastiques extérieurs rénovés de façon uniforme", [TypePoste.Detailing], [4, 5, 12]),
        Point(23, "Detailing", "Protection (cire ou céramique) appliquée sur toute la surface", [TypePoste.Detailing], [4, 5, 12]),
        Point(24, "Detailing", "Cuirs et tissus nettoyés, sans auréole", [TypePoste.Detailing], [6, 7, 12]),
        Point(25, "Mécanique", "Niveaux contrôlés : huile, refroidissement, frein, lave-glace", [TypePoste.Mecanique]),
        Point(26, "Mécanique", "Bouchons, jauge et capot bien fermés", [TypePoste.Mecanique]),
        Point(27, "Mécanique", "Aucune fuite sous le véhicule", [TypePoste.Mecanique]),
        Point(28, "Mécanique", "Roues serrées au couple (si elles ont été démontées)", [TypePoste.Mecanique]),
        Point(29, "Mécanique", "Aucun voyant allumé au tableau de bord, moteur tournant", [TypePoste.Mecanique]),
        Point(30, "Mécanique", "Essai routier fait : freinage, direction, aucun bruit anormal", [TypePoste.Mecanique]),
        Point(31, "Mécanique", "Pièces remplacées mises de côté pour le client", [TypePoste.Mecanique]),
        Point(32, "Mécanique", "Prochaine vidange notée (étiquette ou carnet)", [TypePoste.Mecanique]),
        Point(33, "Mécanique", "Aucune trace de graisse (volant, levier, sièges, poignées, carrosserie)", [TypePoste.Mecanique]),
        Point(34, "Mécanique", "Outils, chiffons et bouchons retirés du véhicule", [TypePoste.Mecanique]),
        PointVidange(60, "Vidange : avant de démarrer", "Sous la voiture : bouchon de carter en place et serré, trait de peinture visible", 0),
        PointVidange(61, "Vidange : avant de démarrer", "Joint du bouchon neuf : le technicien montre l'ancien joint", 1),
        PointVidange(62, "Vidange : avant de démarrer", "Filtre à huile serré, bonne référence, aucun joint qui dépasse", 2),
        PointVidange(63, "Vidange : avant de démarrer", "Bidon regardé : viscosité et norme identiques à la fiche", 3),
        PointVidange(64, "Vidange : avant de démarrer", "Jauge lue par vous : l'huile est là, entre le mini et le maxi", 4),
        PointVidange(65, "Vidange : avant de démarrer", "Bouchon de remplissage et jauge bien remis", 5),
        PointVidange(66, "Vidange : moteur démarré par vous", "Voyant d'huile éteint en quelques secondes, sinon moteur coupé tout de suite", 6),
        PointVidange(67, "Vidange : moteur démarré par vous", "Moteur tournant : aucune goutte au bouchon ni au filtre", 7),
        PointVidange(68, "Vidange : moteur démarré par vous", "Moteur arrêté 5 minutes : niveau remis entre le mini et le maxi", 8),
        PointVidange(69, "Mécanique", "Compteur d'entretien remis à zéro", 325, vital: false),
    ];

    private static object Point(int id, string section, string libelle, TypePoste[] postes, int[]? sauf = null) =>
        new { Id = id, Section = section, Libelle = libelle, Postes = postes, SaufServices = sauf ?? [], Ordre = id * 10, Actif = true,
            VidangeSeulement = false, Vital = false };

    /// <summary>Points d'une vidange (numéros 60 et plus). Le contrôle passe avant le premier démarrage : un moteur sans huile casse en quelques secondes.</summary>
    private static object PointVidange(int id, string section, string libelle, int ordre, bool vital = true) =>
        new { Id = id, Section = section, Libelle = libelle, Postes = new[] { TypePoste.Mecanique }, SaufServices = Array.Empty<int>(), Ordre = ordre, Actif = true,
            VidangeSeulement = true, Vital = vital };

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
            PrestationCle = (string?)prestation, Vidange = id == 9 };

    private static object CategorieVehicule(int id, string nom, string silhouette) =>
        new { Id = id, Nom = nom, Silhouette = silhouette, Ordre = id, Actif = true };

    // Ordre d'affichage = Id pour les options de départ.
    private static object Option(int id, string nom, decimal? prix, decimal? pourcentage) =>
        new { Id = id, Nom = nom, PrixFixe = prix, PourcentageSupplement = pourcentage, Actif = true, Ordre = id };
}
