using AounAuto.Domain.Garage;
using AounAuto.Domain.Travail;

namespace AounAuto.Infrastructure.Donnees;

/// <summary>
/// Méthodes de départ, écrites d'après des guides professionnels (sources : docs/autonomie-atelier.md). Aucun dosage, couple ou
/// temps d'action n'est chiffré : ils dépendent du produit et de la voiture. L'admin adapte ensuite les listes dans l'appli.
/// </summary>
internal static class DonneesTravail
{
    private sealed record E(string Section, string Libelle, string? Consigne = null, bool Securite = false);

    private static readonly E[] Accueil =
    [
        new("Préparation", "Tour de la voiture fait, dégâts comparés à l'état des lieux", "Un dégât n'est pas noté ? Arrêtez et signalez-le avant de commencer.", true),
        new("Préparation", "Voiture à l'ombre, carrosserie et jantes froides", "Sur une tôle chaude, le produit sèche et laisse des traces."),
        new("Préparation", "Vitres, portes et coffre bien fermés"),
    ];

    private static readonly E[] Exterieur =
    [
        new("Extérieur", "Jantes et pneus lavés avec leur brosse et leur seau", "On commence par le plus sale. Ce matériel ne touche jamais la peinture."),
        new("Extérieur", "Passages de roue et bas de caisse rincés"),
        new("Extérieur", "Voiture rincée au jet, du toit vers le bas", "Gardez la lance à distance de la peinture, des joints et des pneus."),
        new("Extérieur", "Mousse posée, laissée agir puis rincée", "Suivez le temps écrit sur le bidon. La mousse ne doit pas sécher."),
        new("Extérieur", "Carrosserie lavée au gant avec deux seaux, du toit vers le bas", "Un seau de shampoing, un seau d'eau claire : rincez le gant avant chaque reprise. Un gant tombé par terre se change."),
        new("Extérieur", "Rinçage complet, sans reste de mousse", "Regardez les joints, les rétroviseurs, les logos et la plaque."),
        new("Extérieur", "Voiture séchée tout de suite à la microfibre propre", "Du toit vers le bas. Une goutte qui sèche laisse une trace."),
        new("Extérieur", "Entrées de portes, coffre et trappe à carburant essuyés"),
        new("Extérieur", "Vitres, rétroviseurs et phares extérieurs sans trace"),
    ];

    private static readonly E[] Interieur =
    [
        new("Intérieur", "Objets du client rangés dans un sac à part", "Rien ne se jette sans demander. Un objet de valeur se signale."),
        new("Intérieur", "Tapis sortis, battus et aspirés des deux côtés"),
        new("Intérieur", "Sièges, sols, dessous des sièges et coffre aspirés"),
        new("Intérieur", "Tableau de bord, console, portes et aérations dépoussiérés", "Produit sur le chiffon, jamais directement sur les écrans ou les boutons."),
        new("Intérieur", "Volant, levier, poignées et ceintures nettoyés", "Pas de produit gras sur le volant ni sur les pédales : ça glisse."),
        new("Intérieur", "Vitres intérieures sans trace", "En dernier, pour ne pas les resalir."),
        new("Intérieur", "Tapis secs remis, objets du client remis à leur place"),
    ];

    private static readonly E[] PreparationInterieur =
    [
        new("Préparation", "Tour de l'intérieur fait : taches, déchirures et brûlures comparées à l'état des lieux", "Un défaut n'est pas noté ? Signalez-le avant de commencer.", true),
        new("Préparation", "Matières repérées : tissu, cuir, alcantara", "Chaque matière a son produit."),
        new("Préparation", "Produit essayé sur une petite zone cachée", "On vérifie que la couleur ne part pas.", true),
    ];

    private static readonly E[] Decontamination =
    [
        new("Décontamination", "Produit anti-ferreux posé, laissé agir puis rincé", "Suivez le temps écrit sur le bidon. Ne pas laisser sécher."),
        new("Décontamination", "Goudron et colle retirés"),
        new("Décontamination", "Gomme (clay) passée avec lubrifiant, puis rinçage et séchage", "Une gomme tombée par terre se jette."),
    ];

    private static readonly E[] Polissage =
    [
        new("Avant de polir", "Peinture inspectée à la lampe, défauts notés"),
        new("Avant de polir", "Épaisseur de peinture mesurée sur chaque panneau", "Valeur trop basse ou très différente d'un panneau à l'autre : ne polissez pas, signalez-le.", true),
        new("Avant de polir", "Joints, plastiques, logos et arêtes protégés au ruban"),
        new("Avant de polir", "Essai fait sur une petite zone, résultat vérifié à la lampe", "Commencez par le couple pad et produit le moins agressif.", true),
    ];

    private static readonly E[] FinPolissage =
    [
        new("Protection", "Peinture dégraissée (alcool isopropylique ou produit de préparation)", "Sans dégraissage, la protection tient mal et les défauts restent cachés."),
        new("Protection", "Protection posée sur toute la surface, sans oubli", "Respectez le temps de pose et d'essuyage du produit."),
        new("Finitions", "Rubans retirés, poussière de polish enlevée des joints et des logos"),
        new("Finitions", "Contrôle final à la lampe : ni hologramme ni trace"),
    ];

    private static readonly E[] DebutMecanique =
    [
        new("Avant de commencer", "Travaux demandés relus, historique de la voiture consulté", "Regardez ce qui a été fait et conseillé la dernière fois."),
        new("Avant de commencer", "Tour de la voiture fait, dégâts et voyants comparés à l'état des lieux", "Un voyant ou un dégât n'est pas noté ? Signalez-le avant de commencer.", true),
        new("Avant de commencer", "Kilométrage relevé au compteur"),
        new("Avant de commencer", "Protections posées : siège, volant, tapis, ailes"),
    ];

    private static readonly E[] Levage =
    [
        new("Sécurité", "Voiture levée aux points prévus par le constructeur, stable et calée", "Jamais sous une voiture tenue seulement par un cric.", true),
    ];

    private static readonly E[] FinMecanique =
    [
        new("Fin", "Outils et chiffons comptés et rangés, rien d'oublié dans la voiture", null, true),
        new("Fin", "Protections retirées, volant et poignées propres"),
        new("Fin", "Compte rendu rempli : kilométrage, travaux, pièces, prochain entretien"),
    ];

    private static readonly E[] Diagnostic =
    [
        .. DebutMecanique,
        new("Diagnostic", "Panne décrite par le client reproduite ou constatée"),
        new("Diagnostic", "Codes défaut lus et notés avant tout effacement"),
        new("Diagnostic", "Niveaux et fuites contrôlés"),
        new("Diagnostic", "Batterie et charge contrôlées"),
        new("Diagnostic", "Pneus, freins et éclairage regardés"),
        new("Diagnostic", "Cause confirmée par une mesure ou un essai", "Un code défaut donne une piste, pas la pièce à changer."),
        new("Diagnostic", "Travaux conseillés notés dans le compte rendu", "Aucune pièce n'est posée avant l'accord du client."),
        .. FinMecanique,
    ];

    private static readonly E[] Vidange =
    [
        .. DebutMecanique,
        new("Préparation", "Huile vérifiée : viscosité et norme demandées pour ce moteur", "Regardez le carnet ou la base technique, jamais au hasard.", true),
        new("Préparation", "Filtre neuf comparé à l'ancien ou à la référence"),
        new("Préparation", "Niveau et état de l'ancienne huile notés, fuites cherchées"),
        .. Levage,
        new("Vidange", "Huile vidangée et récupérée dans le bac"),
        new("Vidange", "Ancien joint du filtre bien parti, portée nettoyée", "Deux joints l'un sur l'autre = fuite assurée.", true),
        new("Vidange", "Filtre neuf posé, joint huilé, serré comme demandé"),
        new("Vidange", "Joint du bouchon neuf, bouchon serré au couple constructeur", "À la clé dynamométrique.", true),
        new("Vidange", "Huile neuve versée, bouchon de remplissage refermé", "Mettez un peu moins que la quantité prévue, puis complétez à la jauge.", true),
        new("Vidange", "Filtres à air et habitacle changés s'ils sont prévus"),
        new("Vérification", "Moteur démarré : voyant d'huile éteint, aucune fuite dessous", null, true),
        new("Vérification", "Moteur arrêté, attente, puis niveau d'huile entre mini et maxi", null, true),
        new("Vérification", "Autres niveaux contrôlés : refroidissement, frein, lave-glace"),
        new("Vérification", "Compteur d'entretien remis à zéro, étiquette de prochaine vidange posée"),
        new("Vérification", "Huile usée et filtre mis dans leurs bacs de récupération"),
        .. FinMecanique,
    ];

    private static readonly E[] Plaquettes =
    [
        .. DebutMecanique,
        new("Préparation", "Plaquettes neuves comparées aux anciennes : forme, témoin d'usure, sens"),
        new("Préparation", "Niveau du liquide de frein regardé avant de repousser les pistons", "Le niveau monte quand on repousse les pistons : évitez le débordement."),
        .. Levage,
        new("Démontage", "Un seul côté démonté à la fois", "L'autre côté sert de modèle."),
        new("Démontage", "Étrier suspendu, jamais pendu à son flexible", null, true),
        new("Démontage", "Disques contrôlés : épaisseur, fissures, rayures", "Sous la cote minimale gravée sur le disque, ou fissuré : signalez-le, on ne remonte pas.", true),
        new("Démontage", "Pistons, soufflets et flexibles contrôlés, aucune fuite", null, true),
        new("Remontage", "Support et guides nettoyés, guides graissés avec la bonne graisse"),
        new("Remontage", "Plaquettes posées des deux côtés de l'essieu, garniture côté disque, sans graisse dessus", null, true),
        new("Remontage", "Vis d'étrier serrées au couple constructeur", "À la clé dynamométrique.", true),
        new("Remontage", "Roues serrées en étoile au couple constructeur, voiture au sol", null, true),
        new("Vérification", "Pédale pompée jusqu'à ce qu'elle soit dure, avant de déplacer la voiture", "Au premier appui, la pédale peut aller au plancher.", true),
        new("Vérification", "Niveau du liquide de frein correct, feux stop allumés", null, true),
        new("Vérification", "Essai à faible vitesse, puis sur route : freinage droit, sans bruit", null, true),
        new("Vérification", "Rodage expliqué au comptoir pour le client", "Freinages doux pendant environ 200 km, sauf consigne du fabricant."),
        .. FinMecanique,
    ];

    private static readonly E[] MecaniqueGenerale =
    [
        .. DebutMecanique,
        new("Travail", "Pièces neuves comparées aux anciennes"),
        new("Sécurité", "Voiture levée aux points prévus et calée (si elle a été levée)", "Jamais sous une voiture tenue seulement par un cric."),
        new("Travail", "Travaux faits selon la méthode du constructeur"),
        new("Travail", "Serrages importants faits à la clé dynamométrique"),
        new("Vérification", "Roues serrées au couple (si elles ont été démontées)"),
        new("Vérification", "Aucune fuite, aucun voyant, moteur tournant", null, true),
        new("Vérification", "Essai fait, panne du client disparue"),
        .. FinMecanique,
    ];

    private static readonly E[] Phares =
    [
        new("Préparation", "État des deux phares vérifié : fissure, buée à l'intérieur", "Un phare fissuré ou avec de l'eau à l'intérieur ne se rénove pas : signalez-le.", true),
        new("Préparation", "Phares lavés et séchés"),
        new("Préparation", "Peinture et joints autour protégés au ruban", null, true),
        new("Rénovation", "Ponçage à l'eau, du grain le plus gros au plus fin", "Gardez la surface mouillée et rincez entre deux grains."),
        new("Rénovation", "Polissage jusqu'à transparence, même aspect des deux côtés"),
        new("Rénovation", "Phares dégraissés, puis protection anti-UV posée", "Sans protection, le phare jaunit vite de nouveau.", true),
        new("Finitions", "Rubans retirés, feux allumés et vérifiés"),
    ];

    private static readonly E[] FinPremium =
    [
        new("Finitions", "Cire posée en couche fine puis essuyée", "À l'ombre. Temps de pose écrit sur le produit."),
        new("Finitions", "Pneus brillants, sans projection sur la carrosserie ni sur le disque", "Jamais sur la bande de roulement ni sur les disques de frein."),
        new("Finitions", "Plastiques extérieurs traités"),
    ];

    private static readonly E[] NettoyageProfond =
    [
        new("Nettoyage en profondeur", "Taches traitées une par une", "Tamponnez, ne frottez pas fort. Tissu humide, jamais trempé."),
        new("Nettoyage en profondeur", "Plastiques, rails de sièges et recoins brossés"),
        new("Nettoyage en profondeur", "Cuir nettoyé puis nourri (s'il y en a)", "Produit sur le chiffon. Test sur une zone cachée d'abord."),
    ];

    private static readonly E[] Shampoing =
    [
        new("Shampoing", "Sièges et moquettes shampouinés puis extraits", "Pas de mouillage direct sur les airbags et les prises des sièges."),
        new("Shampoing", "Ciel de toit nettoyé à peine humide", "Trop d'eau décolle le tissu."),
        new("Shampoing", "Habitacle sec au toucher avant de rendre la voiture", "Portes ouvertes ou ventilation. L'humidité enfermée sent mauvais.", true),
    ];

    /// <summary>Services 1 à 10 et 12 du catalogue de départ ; « Autres travaux » (11) suit la méthode générale de la mécanique.</summary>
    private static readonly (int? Service, TypePoste Poste, E[] Etapes)[] Methodes =
    [
        (1, TypePoste.Lavage, [.. Accueil, .. Exterieur]),
        (2, TypePoste.Lavage, [.. Accueil, .. Exterieur, .. Interieur]),
        (3, TypePoste.Lavage, [.. Accueil, .. Exterieur, .. Interieur, .. FinPremium]),
        (4, TypePoste.Detailing, [.. PreparationInterieur, .. Interieur[..^2], .. NettoyageProfond, .. Interieur[^2..]]),
        (5, TypePoste.Detailing, [.. PreparationInterieur, .. Interieur[..^2], .. NettoyageProfond, .. Shampoing, .. Interieur[^2..]]),
        (6, TypePoste.Detailing, [.. Accueil, .. Exterieur, .. Decontamination, .. Polissage,
            new("Polissage", "Polissage de finition panneau par panneau, résidus essuyés", "Passages croisés, machine toujours en mouvement. Attention aux arêtes."), .. FinPolissage]),
        (7, TypePoste.Detailing, [.. Accueil, .. Exterieur, .. Decontamination, .. Polissage,
            new("Polissage", "Correction panneau par panneau (pad et produit de coupe)", "Passages croisés, machine toujours en mouvement. Attention aux arêtes."),
            new("Polissage", "Chaque panneau dégraissé et vérifié à la lampe avant la suite"),
            new("Polissage", "Finition panneau par panneau (pad doux et produit de finition)"), .. FinPolissage]),
        (8, TypePoste.Mecanique, Diagnostic),
        (9, TypePoste.Mecanique, Vidange),
        (10, TypePoste.Mecanique, Plaquettes),
        (12, TypePoste.Detailing, Phares),
        (null, TypePoste.Lavage, [.. Accueil, .. Exterieur]),
        (null, TypePoste.Detailing,
        [
            Accueil[0], PreparationInterieur[1], PreparationInterieur[2],
            new("Travail", "Zone nettoyée avant tout traitement"),
            new("Travail", "Prestation faite selon la fiche du produit", "Dosage, temps de pose et protections : ceux du fabricant."),
            new("Finitions", "Résidus et rubans retirés"),
            new("Finitions", "Résultat vérifié à la lampe, comparé à la demande du client"),
        ]),
        (null, TypePoste.Mecanique, MecaniqueGenerale),
    ];

    // Numéros stables : service × 100 + rang ; méthodes générales : 9000 + poste × 100 + rang. L'admin commence à 10000.
    public static readonly object[] Etapes = Methodes.SelectMany(m => m.Etapes.Select((e, i) => (object)new
    {
        Id = (m.Service is { } s ? s * 100 : 9000 + (int)m.Poste * 100) + i + 1,
        ServiceId = m.Service, m.Poste, e.Section, e.Libelle, e.Consigne, e.Securite, Ordre = (i + 1) * 10, Actif = true,
    })).ToArray();

    public static readonly object[] Routines =
    [
        Tache(1, MomentRoutine.Ouverture, "Garage ouvert, alarme coupée, éclairage allumé"),
        Tache(2, MomentRoutine.Ouverture, "Équipe présente ; un absent est noté et son poste réorganisé"),
        Tache(3, MomentRoutine.Ouverture, "Rendez-vous et voitures du jour lus avec l'équipe"),
        Tache(4, MomentRoutine.Ouverture, "Eau, compresseur, nettoyeur haute pression et aspirateur essayés"),
        Tache(5, MomentRoutine.Ouverture, "Pont ou cric contrôlé, sol sec et dégagé"),
        Tache(6, MomentRoutine.Ouverture, "Produits et microfibres propres prêts, manques notés"),
        Tache(7, MomentRoutine.Ouverture, "Fond de caisse compté"),
        Tache(8, MomentRoutine.Fermeture, "Aucune voiture oubliée : prête, payée, ou client prévenu qu'elle reste"),
        Tache(9, MomentRoutine.Fermeture, "Clés des voitures qui restent rangées sous clé"),
        Tache(10, MomentRoutine.Fermeture, "Messages et demandes de rendez-vous traités"),
        Tache(11, MomentRoutine.Fermeture, "Caisse comptée et fermée dans l'appli"),
        Tache(12, MomentRoutine.Fermeture, "Microfibres au lavage, postes rangés, sol nettoyé"),
        Tache(13, MomentRoutine.Fermeture, "Huiles usées et déchets dans leurs bacs"),
        Tache(14, MomentRoutine.Fermeture, "Eau, compresseur et machines coupés"),
        Tache(15, MomentRoutine.Fermeture, "Portes fermées, alarme mise"),
    ];

    private static object Tache(int id, MomentRoutine moment, string libelle) => new { Id = id, Moment = moment, Libelle = libelle, Ordre = id * 10, Actif = true };
}
