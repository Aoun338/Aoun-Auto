namespace AounAuto.Domain.Catalogue;

/// <summary>Une étape du travail, expliquée au client avec des mots simples.</summary>
public sealed record EtapeClient(string Titre, string Detail);

/// <summary>
/// Le déroulé montré au client pour chaque prestation : 5 à 7 étapes, sans jargon. C'est un résumé de la fiche de travail de
/// l'atelier (EtapesTravail), qui reste la seule liste que l'équipe coche. Ne rien promettre ici qui n'y soit pas.
/// </summary>
public static class EtapesClient
{
    private static readonly EtapeClient Constat = new("État des lieux", "On fait le tour de la voiture avec vous et on note ce qui est déjà abîmé.");
    private static readonly EtapeClient Jantes = new("Jantes et pneus", "Lavés en premier, avec des brosses qui ne touchent jamais la peinture.");
    private static readonly EtapeClient Prelavage = new("Prélavage à la mousse", "La mousse décolle la saleté avant qu'on touche la carrosserie, pour éviter les rayures.");
    private static readonly EtapeClient LavageMain = new("Lavage à la main", "Gant doux et deux seaux, du toit vers le bas, puis rinçage complet.");
    private static readonly EtapeClient Sechage = new("Séchage et vitres", "Séchage à la microfibre, entrées de portes essuyées, vitres sans trace.");
    private static readonly EtapeClient Controle = new("Contrôle final", "Une dernière vérification, point par point, avant de vous rendre la voiture.");
    private static readonly EtapeClient Aspiration = new("Aspiration complète", "Sièges, tapis, moquettes, coffre et recoins.");
    private static readonly EtapeClient Habitacle = new("Plastiques et vitres", "Tableau de bord, console, portes et volant nettoyés, puis vitres intérieures.");
    private static readonly EtapeClient Matieres = new("Repérage des matières", "Tissu, cuir ou alcantara : chaque matière a son produit, essayé d'abord sur une zone cachée.");
    private static readonly EtapeClient Decontamination = new("Décontamination", "On retire les particules de fer, le goudron et tout ce qui reste collé à la peinture.");
    private static readonly EtapeClient LavageComplet = new("Lavage complet", "Jantes, prélavage à la mousse, lavage à la main et séchage.");
    private static readonly EtapeClient Mesure = new("Mesure et essai", "On mesure l'épaisseur de la peinture et on fait un essai sur une petite zone avant de polir.");
    private static readonly EtapeClient Cire = new("Protection", "Une couche fine de cire ou de protection, essuyée à la microfibre.");
    private static readonly EtapeClient SaleteProfonde = new("Nettoyage en profondeur", "Plafond, tableau de bord, portes et taches, traités un par un.");
    private static readonly EtapeClient FinInterieur = new("Finitions et séchage", "Plastiques protégés sans effet gras, vitres sans trace, habitacle sec.");

    private static readonly EtapeClient[] LavageInterieurExterieur = [Constat, Jantes, Prelavage, LavageMain, Sechage, Aspiration, Habitacle];

    private static readonly EtapeClient[] MecaniqueGenerale =
    [
        new("Vous expliquez", "Quand, comment, quel bruit, quel voyant : on note tout."),
        new("On vérifie", "Contrôle de la voiture et recherche de la cause."),
        new("Vous décidez", "On vous explique ce qu'il faut faire. Aucune pièce n'est posée sans votre accord."),
        new("On répare", "Travail fait selon la méthode du constructeur."),
        new("On contrôle", "Fuites, voyants et essai avant de vous rendre la voiture."),
    ];

    private static readonly Dictionary<string, EtapeClient[]> ParPrestation = new()
    {
        [Prestations.LavageExterieur] = [Constat, Jantes, Prelavage, LavageMain, Sechage, Controle],
        [Prestations.LavageInterieur] =
        [
            Matieres, new("Vos affaires à l'abri", "Vos objets sont rangés dans un sac à part, rien n'est jeté."), Aspiration, Habitacle, Controle,
        ],
        [Prestations.LavageComplet] = LavageInterieurExterieur,
        [Prestations.NettoyageVapeur] =
        [
            Matieres, Aspiration,
            new("Vapeur dans les recoins", "Aérations, boutons et rails, à la buse fine."),
            new("Vapeur sur les surfaces", "Tableau de bord, sièges en tissu et moquettes. Les sièges chauffants ou avec airbag se font sans vapeur."),
            FinInterieur, Controle,
        ],
        [Prestations.DetailingInterieur] = [Matieres, Aspiration, SaleteProfonde, FinInterieur, Controle],
        [Prestations.DetailingComplet] =
        [
            Constat, LavageComplet, Decontamination, SaleteProfonde,
            new("Shampoing", "Sièges en tissu, tapis et moquettes, avec extraction de la saleté."), Cire, Controle,
        ],
        [Prestations.Polissage] =
        [
            Constat, LavageComplet, Decontamination, Mesure,
            new("Polissage", "Panneau par panneau, avec vérification à la lampe."), Cire, Controle,
        ],
        [Prestations.ProtectionCarrosserie] =
        [
            LavageComplet, Decontamination,
            new("Inspection à la lampe", "La céramique garde ce qu'il y a dessous : on vous signale les rayures à traiter avant."),
            new("Dégraissage", "Une peinture parfaitement propre, pour que la protection tienne."),
            new("Pose de la céramique", "À la main, par petites zones, chaque panneau vérifié à la lampe."),
            new("Séchage à l'abri", "La voiture reste au sec le temps indiqué par le fabricant."),
            new("Conseils d'entretien", "On vous explique quand et comment la laver ensuite."),
        ],
        [Prestations.RenovationPhares] =
        [
            new("Vérification des phares", "Un phare fissuré ou avec de l'eau à l'intérieur ne se rénove pas : on vous le dit avant."),
            new("Protection du contour", "La peinture autour est couverte."),
            new("Ponçage progressif", "Le jaune part peu à peu, du grain le plus gros au plus fin."),
            new("Polissage", "Les deux phares redeviennent transparents, avec le même aspect."),
            new("Protection anti-UV", "Elle évite que les phares jaunissent de nouveau trop vite."),
        ],
        [Prestations.VitresTeintees] =
        [
            new("Choix de la teinte", "On choisit avec vous les vitres et la teinte, dans le respect de la règle en vigueur."),
            new("Protection de l'habitacle", "Garnitures, boutons et plage arrière sont couverts."),
            new("Nettoyage des vitres", "Deux passages, joints compris : une poussière sous le film se verrait toujours."),
            new("Découpe et mise en forme", "Le film est coupé pour chaque vitre, puis mis en forme à l'air chaud."),
            new("Pose à l'intérieur", "Le film est posé mouillé, puis l'eau est chassée du centre vers les bords."),
            new("Contrôle à la lampe", "Ni bulle, ni pli, ni poussière."),
            new("Séchage", "Vous gardez les vitres fermées quelques jours. Un léger voile est normal au début, il part en séchant."),
        ],
        [Prestations.MecaniqueRapide] = MecaniqueGenerale,
    };

    /// <summary>Formules dont le contenu diffère du déroulé de leur prestation (numéros fixes du catalogue de départ).</summary>
    private static readonly Dictionary<int, EtapeClient[]> ParService = new()
    {
        // Lavage premium : le lavage complet, plus la cire et les pneus.
        [3] = [Constat, Jantes, Prelavage, LavageMain, new("Intérieur complet", "Aspiration, plastiques, volant et vitres intérieures."),
            new("Séchage, cire et pneus brillants", "Séchage à la microfibre, puis une couche fine de cire et des pneus nets."), Controle],
        // Detailing intérieur complet : le nettoyage approfondi, plus le shampoing.
        [5] = [Matieres, Aspiration, SaleteProfonde, new("Shampoing et extraction", "Sièges en tissu, tapis et moquettes, jusqu'à ce que l'eau ressorte claire."), FinInterieur, Controle],
        // Polissage complet : correction puis finition.
        [7] = [Constat, LavageComplet, Decontamination, Mesure,
            new("Correction", "Un premier polissage retire les rayures qui peuvent l'être, panneau par panneau."),
            new("Finition", "Un second polissage, plus doux, rend la brillance."), Cire],
        [8] =
        [
            MecaniqueGenerale[0], new("Contrôles de base", "Niveaux, batterie, fuites, pneus, freins et éclairage."),
            new("Lecture électronique", "Les codes défaut de la voiture sont lus et notés."),
            new("Recherche de la cause", "Confirmée par une mesure ou un essai, pas seulement par un code."),
            new("Explication", "Ce qu'il faut réparer, du plus urgent au moins urgent. Aucune pièce n'est posée sans votre accord."),
        ],
        [9] =
        [
            new("Choix de l'huile", "La viscosité et la norme demandées par le constructeur."),
            new("Vidange", "L'ancienne huile est vidée et récupérée."), new("Filtre et joint neufs", "Serrage au couple prévu."),
            new("Huile neuve et niveaux", "Niveau vérifié après démarrage, autres liquides contrôlés."),
            new("Prochaine vidange notée", "Compteur d'entretien remis à zéro et étiquette posée."),
        ],
        [10] =
        [
            new("Contrôle des freins", "Disques, étriers et flexibles vérifiés. On vous prévient si un disque est à changer."),
            new("Plaquettes neuves", "Posées des deux côtés de l'essieu."), new("Remontage", "Serrage au couple prévu par le constructeur."),
            new("Essai de freinage", "À faible vitesse, puis sur route."),
            new("Conseils de rodage", "On vous explique comment freiner les premiers kilomètres."),
        ],
    };

    /// <summary>Le déroulé d'une formule, ou celui de sa prestation quand la formule n'en a pas de particulier.</summary>
    public static IReadOnlyList<EtapeClient> Pour(string? prestation, int? serviceId = null)
    {
        if (serviceId is { } id && ParService.TryGetValue(id, out var formule) && Prestations.Trouver(prestation) is not null)
            return formule;
        return prestation is not null && ParPrestation.TryGetValue(prestation, out var etapes) ? etapes : [];
    }
}
