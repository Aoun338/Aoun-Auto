using System.Globalization;
using System.Text;

namespace AounAuto.Infrastructure.Donnees;

/// <summary>
/// Fiches moteur et méthode de vidange de départ, insérées une seule fois par la migration VidangeGuidee.
/// Les valeurs viennent de catalogues et de guides publics (sources : docs/vidange-guidee.md) : toutes les fiches démarrent « à vérifier ».
/// Quand les sources ne disent pas la même chose, le champ reste vide et la note le dit : aucune valeur n'est devinée.
/// </summary>
internal static class DonneesVidange
{
    /// <summary>Moteur : les valeurs communes à toutes les voitures qui l'ont.</summary>
    internal sealed record M(string Code, bool Diesel, string? Viscosite, string? Norme, decimal? Litres, string? NoteLitres, string? FiltreHuile, string TypeFiltre,
        string? OutilFiltre, decimal? CoupleFiltre, string? OutilBouchon, decimal? CoupleBouchon, string? Joint, string? AutresOutils, string? Attention, string Sources);

    internal sealed record V(string Marque, string Modele, string Moteur, int? Debut, int? Fin, M M, string? Air = null, string? Habitacle = null, string? Carburant = null);

    private const string Cloche = "cloche ou sangle pour filtre Ø 78 mm", Visse = "Visse", Cartouche = "Cartouche";
    private const string CarreRenault = "carré mâle de 8 mm";
    private const string Humide = "Courroie de distribution dans l'huile : une huile sans la bonne norme l'abîme. Jamais d'huile « équivalente ».";

    private static readonly M K9kDci = new("K9K", true, "5W-30", "RN0720", 4.5m, "Les sources donnent de 4,3 à 4,8 L. Versez 4 L, puis complétez à la jauge.",
        "Z642", Visse, Cloche, null, CarreRenault, 20, "neuf à chaque vidange", null,
        "RN0720 est l'huile des versions avec filtre à particules. Sans filtre à particules, lisez la norme dans le carnet.",
        "Oscaro (filtres), rclio.com (bouchon 20 N·m), engineoiljournal, auto-doc (litres)");

    private static readonly M K9kBlue = new("K9K Blue dCi", true, "5W-30", "RN17", null, "Les sources vont de 4,5 à 5,9 L. Lisez le carnet, versez 4 L et complétez à la jauge.",
        "L213", Cartouche, null, null, CarreRenault, 20, "neuf à chaque vidange", null, "Filtre en papier haut de 112 mm : ce n'est pas le filtre vissé de l'ancien 1.5 dCi.",
        "Oscaro (filtre), auto-doc (litres), rclio.com (bouchon, ancien 1.5 dCi)");

    private static readonly M K9k107 = K9kDci with { FiltreHuile = "Z692" };

    private static readonly M D4f = new("D4F", false, "5W-40", "RN0710", null, "Les sources donnent 3,4 ou 4 L. Versez 3 L et complétez à la jauge.", "Z424A", Visse, "cloche ou sangle", null,
        CarreRenault, 20, "neuf à chaque vidange", null, null, "Oscaro (filtre), rclio.com (bouchon), engineoiljournal, mavidange (litres)");

    private static readonly M H4b = new("H4B", false, "5W-40", "RN0710", null, "Les sources donnent 3,2 ou 4,1 L. Versez 3 L et complétez à la jauge.", "L145", Cartouche, "douille de 27 mm", 25,
        CarreRenault, null, "cuivre de 16 mm, neuf", null, "Couvercle en plastique : douille exacte, jamais de pince. Couple écrit dessus.",
        "Oscaro (filtre), aidetechniqueauto.fr (couvercle, bouchon : moteur H4D proche)");

    private static readonly M H4d = H4b with
    {
        Code = "H4D", Viscosite = "5W-30", Norme = "RN17",
        NoteLitres = "Les sources donnent 3,1 ou 4,1 L, et un lecteur signale un trop-plein à 4 L. Versez 3 L et complétez à la jauge.",
        Sources = "aidetechniqueauto.fr (vidange Clio V 1.0 TCe), Oscaro (filtre)",
    };

    private static readonly M B4d = new("B4D", false, "5W-30", "RN17", null, "Les sources donnent 3 ou 3,8 L. Versez 2,5 L et complétez à la jauge.", "Z692", Visse, Cloche, null,
        CarreRenault, null, "neuf à chaque vidange", null, null, "Oscaro (filtre), engineoiljournal, mavidange (litres)");

    private static readonly M Dv6 = new("DV6", true, "5W-30", "B71 2290", 3.75m, null, "L104", Cartouche, "douille de 27 mm", 25, "clé de 21 mm", null, "neuf à chaque vidange",
        null, "Couvercle en plastique : douille exacte, jamais de pince. Serrage du bouchon : 25 ou 34 N·m selon les sources, lisez la documentation de la voiture.",
        "Oscaro (filtres), mister-auto, tighttorque, autodoc club");

    private static readonly M Dv6f = new("DV6F (BlueHDi)", true, "0W-30", "B71 2312", 3.75m, "Jusqu'à 4,25 L selon une source. Complétez à la jauge.", "L157", Cartouche, null, null,
        "clé de 21 mm", null, "neuf à chaque vidange", null, "Couvercle en plastique : douille exacte, jamais de pince. Filtre différent de l'ancien 1.6 HDi.",
        "Oscaro (filtre), plan d'entretien Peugeot BlueHDi 100 (norme)");

    private static readonly M Dv5 = new("DV5 (BlueHDi)", true, "5W-30", "FPW9.55535/03", null,
        "Deux carters existent : 3,95 L ou 5,3 L. Mesurez l'huile vidangée, versez 3,5 L et complétez à la jauge.", "L199", Cartouche, null, null, null, null,
        "neuf à chaque vidange", null, "La norme d'origine était B71 2312 en 0W-30 ; Stellantis l'a remplacée d'après une source à confirmer. Vérifiez au carnet.",
        "Oscaro (filtres), planete-citroen, manuel Opel Combo (litres), article dev.to (nouvelle norme)");

    private static readonly M Dw8 = new("DW8", true, null, null, 4.75m, null, "Z439", Visse, "cloche ou sangle", null, null, null, "neuf à chaque vidange", null,
        "Filtre valable à partir de novembre 2002. Huile : à lire dans le carnet.", "Oscaro (filtre), bymycar (litres)");

    private static readonly M Eb2 = new("EB2 1.2", false, "0W-30", "B71 2312", 3.5m, null, "Z439", Visse, "cloche ou sangle", null, null, null, "neuf à chaque vidange", null, Humide,
        "Oscaro (filtre), forums Peugeot (litres)");

    private static readonly M Eb2Turbo = Eb2 with { Viscosite = "5W-30", Norme = "FPW9.55535/03", Litres = 3.75m,
        Attention = Humide + " Norme d'origine : B71 2312 en 0W-30, remplacée d'après une source à confirmer.", Sources = "Oscaro (filtre), forums Peugeot (litres), article dev.to (nouvelle norme)" };

    private static readonly M Ea288 = new("EA288", true, "5W-30", "VW 507 00", 4.7m, "4,6 à 4,7 L pour la plupart ; 5,5 L sur certains codes moteur.", "L137", Cartouche,
        "douille de 32 mm", 25, "clé de 19 mm", 30, "neuf à chaque vidange", "Clé de 13 mm pour la vis de purge du boîtier",
        "Videz le boîtier du filtre par sa vis avant d'ouvrir le couvercle, sinon l'huile coule sur le moteur. Changez les deux joints toriques. Une source donne une douille de 30 mm.",
        "Oscaro (filtre), MAHLE OX 787D (boîtier), mqb.pl (litres), autodoc club (couples)");

    private static readonly M Ea189 = new("EA189 1.6 TDI", true, "5W-30", "VW 507 00", 4.3m, null, "L120", Cartouche, null, null, null, null, "neuf à chaque vidange", null,
        "Couvercle en plastique : douille exacte, jamais de pince.", "Oscaro (filtre), auto-doc (litres)");

    private static readonly M Ea288Evo = new("EA288 evo", true, null, null, null, "4,5 L selon un seul catalogue en ligne. Lisez le carnet.", null, "Inconnu", null, null, null, null, null, null,
        "Aucune source sûre trouvée pour ce moteur récent : complétez la fiche avec le carnet.", "auto-doc");

    private static readonly M Ea211 = new("EA211 1.0 TSI", false, "5W-30", "VW 504 00", 4m, null, "Z646", Visse, Cloche, null, null, null, "à écraser, neuf", null,
        "Certaines voitures demandent VW 508 00 en 0W-20 : lisez l'étiquette sous le capot.", "Oscaro (filtre), mqb.pl (litres et normes)");

    private static readonly M Kappa = new("Kappa 1.0 MPI", false, "5W-30", "ACEA A5/B5", 3m, null, "Z452", Visse, "cloche ou sangle pour filtre Ø 69 mm", 14, "clé de 17 mm", 39,
        "neuf à chaque vidange", null, "Bouchon : 34 à 44 N·m. Filtre : 12 à 16 N·m.", "Manuel Hyundai i10, kpicanto.com (couples), Oscaro (filtre)");

    internal static readonly V[] Voitures =
    [
        new("Dacia", "Dokker", "1.5 dCi 75/90", 2012, 2018, K9kDci, "P528", "HB284"),
        new("Dacia", "Dokker", "1.5 Blue dCi 95", 2018, 2021, K9kBlue, null, "HB284", "F140"),
        new("Dacia", "Lodgy", "1.5 dCi 107", 2012, 2018, K9k107),
        new("Dacia", "Sandero II", "1.0 SCe 73", 2016, 2020, B4d with { FiltreHuile = null, Sources = "engineoiljournal, mavidange (litres)" }),
        new("Renault", "Clio IV", "1.5 dCi 75/90", 2012, 2019, K9kDci, null, "HB254"),
        new("Renault", "Clio IV", "1.2 16V 75", 2012, 2018, D4f, null, "HB254"),
        new("Renault", "Clio IV", "0.9 TCe 75/90", 2012, 2019, H4b, null, "HB254"),
        new("Renault", "Clio V", "1.0 SCe 65", 2019, null, B4d),
        new("Renault", "Clio V", "1.0 TCe 90/100", 2019, null, H4d),
        new("Renault", "Kangoo III", "1.5 Blue dCi 95", 2021, null, K9kBlue),
        new("Peugeot", "Partner B9", "1.6 HDi 75/90", 2008, 2015, Dv6, "P210A", "HB215"),
        new("Peugeot", "Partner B9", "1.6 BlueHDi 75/100", 2015, 2018, Dv6f, null, "HB215"),
        new("Peugeot", "Partner / Rifter K9", "1.5 BlueHDi", 2018, null, Dv5, "P735A", "HB215", "F180"),
        new("Peugeot", "208 I", "1.2 VTi / PureTech 82", 2012, 2019, Eb2),
        new("Peugeot", "208 II", "1.2 PureTech 100", 2019, null, Eb2Turbo),
        new("Peugeot", "301", "1.6 HDi 92", 2012, 2017, Dv6),
        new("Citroën", "Berlingo (ancien, M59)", "1.9 D", 2002, 2009, Dw8),
        new("Citroën", "Berlingo B9", "1.6 HDi 75/90", 2008, 2015, Dv6, "P210A", "HB215"),
        new("Citroën", "Berlingo B9", "1.6 BlueHDi 75/100", 2015, 2018, Dv6f, null, "HB215"),
        new("Citroën", "Berlingo K9", "1.5 BlueHDi", 2018, null, Dv5, "P735A", "HB215", "F180"),
        new("Citroën", "C-Elysée", "1.6 BlueHDi 100", 2015, 2017, Dv6f),
        new("Volkswagen", "Caddy III", "1.6 TDI 102", 2010, 2015, Ea189),
        new("Volkswagen", "Caddy IV", "2.0 TDI", 2015, 2020, Ea288, null, "HB166"),
        new("Volkswagen", "Caddy V", "2.0 TDI", 2020, null, Ea288Evo),
        new("Volkswagen", "Golf 7", "1.6 / 2.0 TDI", 2012, 2020, Ea288 with { FiltreHuile = null }),
        new("Volkswagen", "Polo VI", "1.0 TSI 95", 2017, null, Ea211),
        new("Hyundai", "i10 II", "1.0", 2013, 2019, Kappa),
        new("Hyundai", "Grand i10 / i10 III", "1.0", 2019, null, Kappa),
        new("Kia", "Picanto II (TA)", "1.0", 2011, 2017, Kappa),
        new("Kia", "Picanto III (JA)", "1.0 MPI", 2017, null, Kappa with { Litres = 2.9m, NoteLitres = "2,9 L (manuel 2025), 3 L (manuel 2022).", FiltreHuile = null,
            Attention = "Bouchon : 34 à 44 N·m. Filtre : 12 à 16 N·m. La génération d'avant prend MISFAT Z452 : comparez avant de poser.", Sources = "Manuel Kia Picanto 2025 (huile, litres), kpicanto.com (couples)" }),
    ];

    private sealed record E(string Section, string Libelle, string? Consigne = null, bool Securite = false);

    private static readonly E[] Etapes =
    [
        new("Préparation", "Travaux demandés relus, dégâts et voyants comparés à l'état des lieux", "Un voyant ou un dégât n'est pas noté ? Signalez-le avant de commencer.", true),
        new("Préparation", "Protections posées : siège, volant, tapis, ailes"),
        new("Préparation", "Moteur vérifié sous le capot : c'est bien celui de la fiche", "Ce n'est pas le bon ? Touchez « Changer le moteur » avant de continuer.", true),
        new("Préparation", "Bidon contrôlé : {huile}", "La viscosité et la norme doivent être écrites sur le bidon. Une autre norme peut abîmer le moteur.", true),
        new("Préparation", "Filtre à huile neuf comparé à la fiche : {filtre-huile}", "Même hauteur, même diamètre et mêmes joints que l'ancien."),
        new("Préparation", "Outils posés à côté de la voiture", "{outils}"),
        new("Préparation", "Moteur tiède et arrêté, niveau de l'ancienne huile noté", "Tiède, l'huile coule bien. Bouillante, elle brûle."),
        new("Préparation", "Voiture levée aux points prévus par le constructeur, stable et calée", "Jamais sous une voiture tenue seulement par un cric.", true),
        new("Vidange", "Bouchon de carter dévissé : {bouchon}", "Ouvrez d'abord le bouchon de remplissage. Bac dessous, gants mis."),
        new("Vidange", "Huile vidangée jusqu'au goutte à goutte", "Des paillettes de métal dans le bac ? Touchez « Un problème »."),
        new("Vidange", "Ancien joint du bouchon retiré et gardé pour le contrôleur", "Il reste souvent collé sous le carter. Posez-le sur un chiffon : le contrôleur doit le voir.", true),
        new("Vidange", "Joint neuf posé et bouchon serré : {couple-bouchon}", "Joint : {joint}. Vissez à la main, puis finissez à la clé dynamométrique. Faites un trait de peinture entre le bouchon et le carter.", true),
        new("Filtres", "Couvercle du filtre à huile ouvert : {couvercle}", "Couvercle en plastique : la douille exacte, sans pince ni chaîne. Laissez l'huile du boîtier redescendre."),
        new("Filtres", "Joints du couvercle changés, filtre neuf en place, couvercle serré : {couple-filtre}", "Joints livrés avec le filtre, huilés, chacun dans sa gorge. Outil : {couvercle}.", true),
        new("Filtres", "Ancien filtre à huile dévissé : {filtre-visse}", "Vérifiez que son joint est parti avec lui. Deux joints l'un sur l'autre = fuite.", true),
        new("Filtres", "Filtre à huile neuf vissé, joint huilé, serrage : {couple-filtre}", "L'outil ({filtre-visse}) sert à démonter, pas à serrer trop fort.", true),
        new("Filtres", "Filtre à air changé : {filtre-air}", "Boîtier nettoyé, joint du filtre bien à plat."),
        new("Filtres", "Filtre d'habitacle changé : {filtre-habitacle}", "Respectez le sens de la flèche."),
        new("Filtres", "Filtre à carburant changé et circuit réamorcé : {filtre-carburant}", "Contact coupé. Essuyez tout carburant qui a coulé."),
        new("Remplissage", "Huile neuve versée : {litres}", "Versez un demi-litre de moins, attendez deux minutes, puis complétez à la jauge.", true),
        new("Remplissage", "Jauge lue : l'huile est entre le mini et le maxi", "Si la jauge est sèche, il n'y a pas d'huile dans le moteur.", true),
        new("Remplissage", "Bouchon de remplissage et jauge remis", null, true),
        new("Avant le contrôle", "Autres niveaux regardés : refroidissement, frein, lave-glace"),
        new("Avant le contrôle", "Étiquette de prochaine vidange préparée"),
        new("Avant le contrôle", "Outils et chiffons comptés, huile usée et filtre dans leurs bacs", null, true),
        new("Avant le contrôle", "Moteur laissé arrêté, clé rangée jusqu'au contrôle", "Ne démarrez pas : votre collègue regarde d'abord sous la voiture et à la jauge, puis il démarre.", true),
    ];

    public static string InsertionFiches()
    {
        var sql = new StringBuilder();
        foreach (var v in Voitures)
            sql.AppendLine(InsertionFiche(v));
        return sql.ToString();
    }

    internal static string InsertionFiche(V v)
    {
        var m = v.M;
        string[] valeurs =
        [
            T(v.Marque), T(v.Modele), T(v.Moteur), T(m.Code), T(m.Diesel ? "Diesel" : "Essence"), N(v.Debut), N(v.Fin), T(m.Sources), "true",
            T(m.Viscosite), T(m.Norme), N(m.Litres), T(m.NoteLitres), T(m.FiltreHuile), T(v.Air), T(v.Habitacle), T(v.Carburant), T(m.TypeFiltre), T(m.OutilFiltre),
            N(m.CoupleFiltre), T(m.OutilBouchon), N(m.CoupleBouchon), T(m.Joint), T(m.AutresOutils), T(m.Attention),
        ];
        return $"""
            INSERT INTO "FichesMoteur" ("Marque", "Modele", "Moteur", "CodeMoteur", "Carburant", "AnneeDebut", "AnneeFin", "Sources", "Actif",
                "Valeurs_Viscosite", "Valeurs_Norme", "Valeurs_Litres", "Valeurs_NoteLitres", "Valeurs_FiltreHuile", "Valeurs_FiltreAir", "Valeurs_FiltreHabitacle",
                "Valeurs_FiltreCarburant", "Valeurs_TypeFiltre", "Valeurs_OutilFiltre", "Valeurs_CoupleFiltre", "Valeurs_OutilBouchon", "Valeurs_CoupleBouchon",
                "Valeurs_JointBouchon", "Valeurs_AutresOutils", "Valeurs_Attention") VALUES ({string.Join(", ", valeurs)});
            """;
    }

    /// <summary>Remplace les étapes de départ de la vidange ; celles que l'admin a ajoutées ou réécrites restent.</summary>
    public static string RemplacementEtapes()
    {
        var sql = new StringBuilder($"""
            DELETE FROM "EtapesTravail" WHERE "ServiceId" = 9 AND "Libelle" IN ({string.Join(", ", DonneesTravail.LibellesVidange.Select(T))});

            """);
        for (var i = 0; i < Etapes.Length; i++)
        {
            var e = Etapes[i];
            sql.AppendLine($"""
                INSERT INTO "EtapesTravail" ("ServiceId", "Poste", "Section", "Libelle", "Consigne", "Securite", "Ordre", "Actif")
                SELECT s."Id", 'Mecanique', {T(e.Section)}, {T(e.Libelle)}, {T(e.Consigne)}, {(e.Securite ? "true" : "false")}, {(i + 1) * 10}, true FROM "Services" s WHERE s."Id" = 9;
                """);
        }
        return sql.ToString();
    }

    internal static string T(string? valeur) => valeur is null ? "NULL" : $"'{valeur.Replace("'", "''")}'";
    internal static string N(decimal? valeur) => valeur?.ToString(CultureInfo.InvariantCulture) ?? "NULL";
}
