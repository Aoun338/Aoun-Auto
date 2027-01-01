using System.Text;
using AounAuto.Domain.Vidanges;
using static AounAuto.Infrastructure.Donnees.DonneesVidange;

namespace AounAuto.Infrastructure.Donnees;

/// <summary>
/// Deuxième relevé, appliqué une seule fois par la migration FichesConfirmees : fiches techniques BMW, autres bases de données, couples de serrage.
/// Une case vide se remplit seulement si au moins deux sources sont d'accord. Ce n'est « constructeur » que si BMW, Renault, etc. l'a écrit.
/// </summary>
internal static partial class DonneesFichesSourcees
{
    private const string Presse = "https://www.press.bmwgroup.com/", Treff = "https://www.treffseiten.de/bmw/info/daten/", Ad = "https://www.auto-data.net/en/",
        Of = "https://oils-finder.com/index.php?model_code=", CopieTreff = ", copie sur treffseiten.de";

    private static readonly Doc
        Bmw2015 = new("Fiche technique BMW Série 3 (mai 2015)", Presse + "austria/article/attachment/T0216504DE/312592"),
        Bmw2021 = new("Fiche technique BMW Série 3 (mars 2021)", Presse + "deutschland/article/attachment/T0325531DE/471536"),
        Bmw2012T = new("Fiche technique BMW Série 3 Touring (mai 2012), copie sur 7-forum.com", "https://www.7-forum.com/news/2012/3er_touring_f31/technische_daten.pdf"),
        BmwE90Ess = new("Fiche technique BMW 318i et 320i (mars 2010)" + CopieTreff, Treff + "daten_318i_320i_limousine_10_03.pdf"),
        BmwE90D = new("Fiche technique BMW 316d, 318d et 320d (septembre 2009)" + CopieTreff, Treff + "daten_316d_318d_320d_limousine_09_09.pdf"),
        BmwE90D07 = new("Fiche technique BMW 318d et 320d (septembre 2007)" + CopieTreff, Treff + "daten_318d_320d_limousine_07_09.pdf"),
        BmwE90D6 = new("Fiche technique BMW 325d et 330d (septembre 2009)" + CopieTreff, Treff + "daten_325d_330d_335d_limousine_09_09.pdf"),
        Of205 = new("oils-finder.com, Classe C W205", Of + "cclass15"), OfF30 = new("oils-finder.com, Série 3 F30", Of + "bmw312"),
        OfPartner = new("oils-finder.com, Partner", Of + "partner18"), OfClio = new("oils-finder.com, Clio", Of + "clio13"),
        OfMegane = new("oils-finder.com, Mégane", Of + "megane16"), OfDmax = new("oils-finder.com, D-Max", Of + "dmax11"),
        Gspec = new("gspec.vn, D-Max 2.5", "https://gspec.vn/en/specs/isuzu-aa849d/d-max-rt50-768d84/2015-61fe7d/2-5l-i4-turbo-vgs-4jk1-tcx-1d4669/5at-aisin-tb-50ls-b629f1/"),
        Youc651 = new("youcanic.com, moteur OM651", "https://www.youcanic.com/change-engine-oil-mercedes-benz-engine-om651/"),
        Youc274 = new("youcanic.com, moteur M274", "https://www.youcanic.com/mercedes-benz-m274-20t-4-cylinder-engine-oil-change/"),
        AideCaptur = new("aidetechniqueauto.fr, Captur 0.9 TCe", "https://www.aidetechniqueauto.fr/tutoriels/vidange-filtre-renault-captur-0-9-tce-h4b-t795-a2.html"),
        AutoDocCaptur = new("auto-doc.fr, Captur 0.9 TCe", "https://www.auto-doc.fr/pieces-detachees/huile-moteur-12094/renault/captur/captur/59001-0-9-tce-90");

    private static Doc AutoData(string voiture, string page) => new("auto-data.net, " + voiture, Ad + page);

    private const string DeuxSites = "Deux sites donnent la même valeur, pas de notice officielle." + Jauge;

    /// <summary>Quantité à écrire (ou à garder) et nouvelles sources lues. Les sources déjà en base restent.</summary>
    internal static readonly Correction[] Confirmations =
    [
        // BMW : BMW écrit la quantité d'une vidange dans ses fiches techniques (« Öl-Wechselmenge »).
        new("BMW", "Série 3 (E90)", "316i / 318i / 320i", 4.25m, null, [C(BmwE90Ess, "4,25 L (318i, 320i)")]),
        new("BMW", "Série 3 (E90)", "316d / 318d / 320d", 5.2m, "BMW donne 5,5 L pour les voitures de 2007." + Jauge, [C(BmwE90D, "5,2 L"), C(BmwE90D07, "5,5 L (318d, 320d)")]),
        new("BMW", "Série 3 (E90)", "325d / 330d", 7.2m, "BMW donne 7,2 L pour la 330d et 7,5 L pour la 325d." + Jauge, [C(BmwE90D6, "7,2 L (330d), 7,5 L (325d)")]),
        new("BMW", "Série 3 (F30)", "316i / 318i", 4.25m, "4,25 L pour la 318i selon BMW, 4,2 L pour la 316i selon deux sites." + Jauge,
            [C(Bmw2015, "4,25 L (318i)"), W(AutoData("316i de 2012", "bmw-3-series-sedan-f30-316i-136hp-17731"), "4,2 L (316i)"), W(OfF30, "4,2 L (316i), 4,3 L (318i)")]),
        new("BMW", "Série 3 (F30)", "320i / 328i", 5.75m, "Deux sites donnent 5 L. Commencez par 5 L et complétez au niveau.", [C(Bmw2012T, "5,75 L (328i)"), W(OfF30, "5 L")]),
        new("BMW", "Série 3 (F30)", "330i", 5.25m, null, [C(Bmw2015, "5,25 L")]),
        new("BMW", "Série 3 (F30)", "316d / 318d / 320d", 5.2m, null, [C(Bmw2012T, "5,2 L (320d)"), W(OfF30, "5,2 L")]),
        new("BMW", "Série 3 (F30, après 2015)", "318d / 320d", 5m, null, [C(Bmw2015, "5 L")]),
        new("BMW", "Série 3 (F30)", "330d", 6.5m, "BMW donne 7,2 L en 2012 et 6,5 L en 2015. Commencez par 6 L et complétez au niveau.", [C(Bmw2015, "6,5 L"), C(Bmw2012T, "7,2 L (2012)")]),
        new("BMW", "Série 3 (G20)", "320i / 330i", 5.25m, null, [C(Bmw2021, "5,25 L")]),
        new("BMW", "Série 3 (G20)", "318d / 320d", 5.5m, null, [C(Bmw2021, "5,5 L")]),
        new("BMW", "Série 3 (G20)", "330d", 7m, "Un site donne 6,5 L." + Jauge, [C(Bmw2021, "7 L")]),

        // Mercedes : pas de quantité officielle en accès libre.
        new("Mercedes", "Classe C (W203)", "C180 / C200 Kompressor", 5.5m, DeuxSites, [W(AutoData("C180 Kompressor", "mercedes-benz-c-class-w203-c-180-kompressor-143hp-12566"), "5,5 L")]),
        new("Mercedes", "Classe C (W203)", "C200 CDI / C220 CDI", 6.5m, DeuxSites, [W(AutoData("C220 CDI", "mercedes-benz-c-class-w203-c-220-cdi-143hp-12571"), "6,5 L")]),
        new("Mercedes", "Classe C (W204)", "C180 / C200 / C250 CGI", 5.5m, DeuxSites, [W(AutoData("C180 CGI", "mercedes-benz-c-class-w204-c-180-cgi-blueefficiency-156hp-44254"), "5,5 L")]),
        new("Mercedes", "Classe C (W204)", "C180 / C200 / C220 / C250 CDI", 6.5m, "Trois sites donnent la même valeur, pas de notice officielle." + Jauge,
            [W(AutoData("C220 CDI", "mercedes-benz-c-class-w204-c-220-cdi-170hp-44274"), "6,5 L (OM646)"), W(Youc651, "6,5 L (OM651)")]),
        new("Mercedes", "Classe C (W205)", "C180 1.6", 7m, "Un site donne de 6,6 à 7 L. Commencez par 6,5 L et complétez au niveau.", [W(Of205, "6,6 à 7 L")]),
        new("Mercedes", "Classe C (W205)", "C200 / C250 / C300", 7m, "Trois sites donnent 7 L, pas de notice officielle." + Jauge,
            [W(AutoData("C200", "mercedes-benz-c-class-w205-c-200-184hp-9g-tronic-37063"), "7 L"), W(Youc274, "environ 7 L"), W(Of205, "6,6 à 7 L")]),
        new("Mercedes", "Classe C (W205)", "C180d / C200d 1.6", 6.5m, "Trois sites donnent la même valeur, pas de notice officielle." + Jauge,
            [W(AutoData("C180d", "mercedes-benz-c-class-w205-c-180d-116hp-20813"), "6,5 L"), W(Of205, "6,5 L")]),
        new("Mercedes", "Classe C (W205)", "C200d / C220d 2.1", 6m, "Deux sites donnent 6 L, deux autres 6,5 et 6,8 L. Commencez par 5,5 L et complétez au niveau.",
            [W(AutoData("C220d", "mercedes-benz-c-class-w205-c-220d-170hp-18672"), "6 L"), W(Of205, "6,8 L"), W(Youc651, "6,5 L (GLK, même moteur)")]),
        new("Mercedes", "Classe C (W205, après 2018)", "C180 / C200 / C300", null, "Un site donne 6 L, un autre 6,6 L. Lisez le carnet, versez 5,5 L et complétez au niveau.",
            [W(Of205, "6 L"), W(AutoData("C180 1.5", "mercedes-benz-c-class-w205-facelift-2018-c-180-1.5-156hp-9g-tronic-52488"), "6,6 L")]),
        new("Mercedes", "Classe C (W205, après 2018)", "C200d / C220d 2.0", 6m, DeuxSites, [W(Of205, "6 L"), W(AutoData("C220d de 2018", "mercedes-benz-c-class-w205-facelift-2018-c-220d-194hp-4matic-9g-tronic-33288"), "6 L")]),
        new("Mercedes", "Classe C (W206)", "C180 / C200", null, "Un seul site trouvé : 6 L. Lisez le carnet, versez 5,5 L et complétez au niveau.",
            [W(AutoData("C200 W206", "mercedes-benz-c-class-w206-c-200-204hp-eq-boost-4matic-9g-tronic-42345"), "6 L")]),
        new("Mercedes", "Classe C (W206)", "C200d / C220d", 6m, DeuxSites,
            [W(AutoData("C220d W206", "mercedes-benz-c-class-w206-c-220d-200hp-eq-boost-9g-tronic-42348"), "6 L"), W(Of205, "6 L (même moteur, W205)")]),

        // Renault et Dacia
        new("Renault", "Clio IV", "0.9 TCe 75/90", 4.1m, "Quatre sites donnent 4,1 ou 4,2 L, un ancien relevé 3,2 L. Commencez par 3,2 L et complétez à la jauge.",
            [W(AutoData("Clio 0.9 TCe", "renault-clio-iv-phase-ii-2016-0.9-energy-tce-90hp-25233"), "4,1 L"), W(OfClio, "4,1 L"), W(AideCaptur, "4,2 L (Captur)"), W(AutoDocCaptur, "4,2 L (Captur)")]),
        new("Renault", "Clio V", "1.0 SCe 65", 3m, "Deux sites donnent 3 L, un autre 3,8 L." + Jauge, [W(AutoData("Clio 1.0 SCe", "renault-clio-v-phase-i-1.0-sce-75hp-38616"), "3 L")]),
        new("Dacia", "Sandero II", "1.0 SCe 73", 3m, "Deux sites donnent 3 L, un autre 3,8 L." + Jauge, [W(AutoData("Clio 1.0 SCe, même moteur", "renault-clio-v-phase-i-1.0-sce-75hp-38616"), "3 L")]),
        new("Renault", "Clio V", "1.0 TCe 90/100", null, "Les sources donnent 3,1, 3,7 ou 4,1 L, et un lecteur signale un trop-plein à 4 L. Versez 3 L et complétez à la jauge.",
            [W(AutoData("Clio 1.0 TCe", "renault-clio-v-phase-i-1.0-tce-100hp-36964"), "3,7 L")]),
        new("Renault", "Mégane IV", "1.3 TCe 115/140", 5.4m, "Deux sites donnent 5,5 L, un autre 4,5 L. Commencez par 4,5 L et complétez à la jauge.",
            [W(AutoData("Mégane 1.3 TCe", "renault-megane-iv-1.3-tce-140hp-fap-35487"), "5,5 L"), W(OfMegane, "5,5 L")]),
        new("Renault", "Kangoo III", "1.5 Blue dCi 95", 5.7m, "D'autres voitures avec ce moteur prennent 4,8 L. Commencez par 4,5 L et complétez à la jauge.",
            [W(AutoData("Kangoo Blue dCi", "renault-kangoo-iii-1.5-blue-dci-95hp-44489"), "5,7 L"), W(OfMegane, "5,7 à 5,9 L (Mégane)")]),
        new("Dacia", "Duster II", "1.5 Blue dCi 95/115", 5.7m, "D'autres voitures avec ce moteur prennent 4,8 L. Commencez par 4,5 L et complétez à la jauge.",
            [W(AutoData("Duster Blue dCi", "dacia-duster-ii-facelift-2021-1.5-blue-dci-116hp-4wd-44418"), "5,7 L"), W(OfMegane, "5,7 à 5,9 L (Mégane)")]),

        // Peugeot et Citroën : le 3008 et l'Opel Grandland sont la même voiture ; l'Expert a un carter plus grand.
        new("Peugeot", "3008 II", "1.5 BlueHDi 130", 3.95m, "3,95 L : notice de l'Opel Grandland, voiture jumelle. L'Expert, avec un autre carter, prend 5,75 L." + Jauge,
            [W(AutoData("3008 1.5 BlueHDi", "peugeot-3008-ii-phase-i-2016-1.5-bluehdi-130hp-s-s-34443"), "4 L")]),
        new("Peugeot", "Partner / Rifter K9", "1.5 BlueHDi", 3.8m, "De 3,75 à 4 L selon les sources. L'Expert, avec un autre carter, prend 5,75 L." + Jauge,
            [W(AutoData("Rifter 1.5 BlueHDi", "peugeot-rifter-l1-1.5-bluehdi-102hp-33976"), "4 L"), W(OfPartner, "3,8 L")]),
        new("Citroën", "Berlingo K9", "1.5 BlueHDi", 3.8m, "De 3,75 à 4 L selon les sources. L'Expert, avec un autre carter, prend 5,75 L." + Jauge,
            [W(AutoData("Rifter 1.5 BlueHDi, même voiture", "peugeot-rifter-l1-1.5-bluehdi-102hp-33976"), "4 L"), W(OfPartner, "3,8 L (Partner, même voiture)")]),

        // Volkswagen et Seat
        new("Volkswagen", "Golf 5", "1.9 TDI 90/105", 3.8m, "Un site donne 4,3 L avec filtre à particules. Commencez par 3,8 L et complétez à la jauge.", [W(AutoData("Golf 5 1.9 TDI", "volkswagen-golf-v-1.9-tdi-105hp-manual-5-speed-45801"), "3,8 L")]),
        new("Volkswagen", "Golf 5", "2.0 TDI 140", 3.8m, "Un site donne 4,3 L. Commencez par 3,8 L et complétez à la jauge.", [W(AutoData("Golf 5 2.0 TDI", "volkswagen-golf-v-2.0-tdi-140hp-8633"), "3,8 L")]),
        new("Volkswagen", "Golf 7", "1.0 TSI 85/110/115", 4m, DeuxSites, [W(AutoData("Golf 7 1.0 TSI", "volkswagen-golf-vii-5-door-facelift-2017-1.0-tsi-116hp-dsg-35973"), "4 L")]),
        new("Volkswagen", "Golf 7", "1.5 TSI 130/150", 4.3m, DeuxSites, [W(AutoData("Golf 7 1.5 TSI", "volkswagen-golf-vii-5-door-facelift-2017-1.5-tsi-act-150hp-36005"), "4,3 L")]),
        new("Volkswagen", "Polo V", "1.0 MPI 60/75", 3.4m, DeuxSites, [W(AutoData("Polo 6 1.0, même moteur", "volkswagen-polo-vi-1.0-65hp-36050"), "3,4 L")]),
        new("Volkswagen", "Polo VI", "1.0 MPI 65/75/80", 3.4m, "Deux sites donnent 3,4 L, 3,75 L pour une autre puissance." + Jauge, [W(AutoData("Polo 6 1.0", "volkswagen-polo-vi-1.0-65hp-36050"), "3,4 L")]),
        new("Volkswagen", "Polo VI", "1.0 TSI 95", 4m, DeuxSites, [W(AutoData("Polo 6 1.0 TSI", "volkswagen-polo-vi-1.0-tsi-95hp-36035"), "4 L")]),
        new("Seat", "Ibiza V", "1.0 TSI 95/115", 4m, "Deux sites donnent 4 L pour la Polo, même base et même moteur." + Jauge, [W(AutoData("Polo 6 1.0 TSI", "volkswagen-polo-vi-1.0-tsi-95hp-36035"), "4 L (Polo VI)")]),

        new("Isuzu", "D-Max", "2.5 D", null, "Les sites donnent de 5,4 à 7 L, aucune notice lisible. Lisez le carnet, versez 5 L et complétez à la jauge.",
            [W(OfDmax, "5,9 L"), W(Gspec, "5,9 L (2015)"), W(AutoData("D-Max 2.5 TD", "isuzu-d-max-i-2.5-td-double-cab-136hp-15974"), "7 L")]),
    ];

    /// <summary>Couple de serrage d'un moteur. Modele : pour les voitures dont le modèle commence ainsi.</summary>
    private sealed record Serrage(DonneeFiche Donnee, decimal Couple, string Valeur, Doc Doc, string[] Codes, string Modele = "");

    private static readonly Doc
        Dep6 = new("departmentsix.com, qui cite le bulletin BMW SI B11 01 15", "https://www.departmentsix.com/articles/bmw-f30-f31-f34-torque-specs"),
        Tight = new("tighttorque.com, Série 3", "https://tighttorque.com/cars/bmw/3-series/oil-drain-plug-torque"),
        MotoInt = new("motointegrator.fr, Golf 7 1.4 TSI", "https://www.motointegrator.fr/blog/comment-vidanger-lhuile-moteur-et-remplacer-le-filtre-a-huile-sur-une-vw-golf-vii-1-4-tsi/"),
        PleinGaz = new("pleingazmag.fr, bouchons Volkswagen", "https://pleingazmag.fr/entretien/couple-serrage-bouchon-vidange-vw/"),
        Genie = new("torque-genie, Golf 7 TDI", "https://torque-genie.pirug.fr/en/torque-specs/volkswagen/golf-7/"),
        AideDv6 = new("aidetechniqueauto.fr, 1.6 HDi", "https://www.aidetechniqueauto.fr/tutoriels/vidange-citroen-c3-picasso-1-6-hdi-t662-a2.html"),
        AideDv4 = new("aidetechniqueauto.fr, 1.4 HDi", "https://www.aidetechniqueauto.fr/tutoriels/changer-filtre-huile-psa-1-4-hdi-dv4-t621-a2.html"),
        KiaAtelier = new("Manuel d'atelier Kia Soul, copie sur kisouman.com", "https://www.kisouman.com/engine_oil_and_filter_replacement-871.html"),
        KiaR = new("Manuel d'atelier Kia Sportage, copie sur ksportagegl.com", "https://www.ksportagegl.com/repair_procedures-627.html"),
        L137 = new("piecesauto.fr, voitures du filtre MISFAT L137", "https://www.piecesauto.fr/misfat-8003482.html"),
        L120 = new("auto-doc.fr, voitures du filtre MISFAT L120", "https://www.auto-doc.fr/misfat/7844322");

    private static readonly string[] TdiVw = ["1.9 TDI", "2.0 TDI injecteurs-pompes", "EA189 1.6 TDI", "EA189 2.0 TDI", "EA288", "EA288 1.6 TDI", "EA288 2.0 TDI"];

    private static readonly Serrage[] Serrages =
    [
        new(DonneeFiche.CoupleBouchon, 25, "25 N·m", Dep6, ["N47"], "Série 3 (F30)"), new(DonneeFiche.CoupleFiltre, 25, "25 N·m", Dep6, ["N47", "N20"], "Série 3 (F30)"),
        new(DonneeFiche.CoupleBouchon, 25, "25 N·m", Tight, ["N42 / N46", "M54 six cylindres", "M47", "M57"], "Série 3 (E46)"),
        new(DonneeFiche.CoupleFiltre, 25, "25 N·m", Tight, ["N42 / N46", "M54 six cylindres", "M47", "M57"], "Série 3 (E46)"),
        new(DonneeFiche.CoupleBouchon, 25, "25 N·m", Tight, ["N42 / N46 2.0", "N47", "M57 / N57"], "Série 3 (E90)"),
        new(DonneeFiche.CoupleFiltre, 25, "25 N·m", Tight, ["N42 / N46 2.0", "N47", "M57 / N57"], "Série 3 (E90)"),
        new(DonneeFiche.CoupleBouchon, 25, "25 N·m (320i)", Tight, ["B48"], "Série 3 (G20)"),
        new(DonneeFiche.CoupleBouchon, 30, "30 N·m", Youc651, ["OM651"]), new(DonneeFiche.CoupleFiltre, 25, "25 N·m", Youc651, ["OM651"]),
        new(DonneeFiche.CoupleBouchon, 30, "30 N·m", Youc274, ["M274 1.6", "M274 2.0"]),
        new(DonneeFiche.CoupleBouchon, 30, "30 N·m", MotoInt, ["EA211 1.4 TSI", "EA211"]), new(DonneeFiche.CoupleFiltre, 20, "20 N·m", MotoInt, ["EA211 1.4 TSI", "EA211"]),
        new(DonneeFiche.CoupleBouchon, 30, "30 N·m", PleinGaz, ["EA211 1.0 TSI", "EA211 1.0 MPI", "EA211 1.2 TSI", .. TdiVw]),
        new(DonneeFiche.CoupleFiltre, 25, "25 N·m", Genie, ["EA288", "EA288 1.6 TDI", "EA288 2.0 TDI"]),
        new(DonneeFiche.CoupleFiltre, 25, "25 N·m", AideDv6, ["DV6", "DV6 1.6 HDi"]), new(DonneeFiche.CoupleFiltre, 25, "25 N·m", AideDv4, ["DV4 1.4 HDi"]),
        new(DonneeFiche.CoupleBouchon, 25, "25 N·m", AideCaptur, ["H4B"]),
        new(DonneeFiche.CoupleBouchon, 39, "34 à 44 N·m", KiaAtelier, ["Gamma 1.6 GDi"]), new(DonneeFiche.CoupleFiltre, 14, "12 à 16 N·m", KiaAtelier, ["Gamma 1.6 GDi"]),
        new(DonneeFiche.CoupleBouchon, 39, "34 à 44 N·m", KiaR, ["R 2.0 CRDi"]), new(DonneeFiche.CoupleFiltre, 35, "31,5 à 38,5 N·m", KiaR, ["R 2.0 CRDi"]),
    ];

    /// <summary>Filtres MISFAT : voitures citées sur la page du filtre.</summary>
    private static readonly (string Reference, Doc Doc, string Marque, string Modele, string Moteur)[] Filtres =
    [
        ("L137", L137, "Volkswagen", "Golf 7", "1.6 / 2.0 TDI"), ("L137", L137, "Volkswagen", "Passat B8", "2.0 TDI 150"), ("L137", L137, "Volkswagen", "Polo VI", "1.6 TDI 80/95"),
        ("L137", L137, "Audi", "A3 (8V)", "1.6 / 2.0 TDI"), ("L137", L137, "Seat", "Leon III", "1.6 / 2.0 TDI"), ("L137", L137, "Skoda", "Octavia III", "1.6 / 2.0 TDI"),
        ("L120", L120, "Volkswagen", "Golf 6", "2.0 TDI 110/140"), ("L120", L120, "Volkswagen", "Polo V", "1.6 TDI 75/90/105"),
        ("L120", L120, "Volkswagen", "Tiguan I", "2.0 TDI 110/140"), ("L120", L120, "Seat", "Ibiza IV", "1.6 TDI 90/105"),
    ];

    private const string SensBouchon = " Vu de dessous : serrer dans le sens des aiguilles d''une montre, desserrer dans l''autre sens. S''il force dès le début, il est de travers : ressortez-le.";
    private const string SensFiltre = " Serrer : sens des aiguilles d''une montre, en regardant le filtre du côté de l''outil.";

    public static string InsertionConfirmations()
    {
        var sql = new StringBuilder();
        foreach (var c in Confirmations)
        {
            var cle = Cle(c.Marque, c.Modele, c.Moteur);
            // Une fiche vérifiée, ou dont le garage a changé la quantité, garde sa valeur : elle reçoit seulement les sources.
            sql.AppendLine($"""
                UPDATE "FichesMoteur" SET "Valeurs_Litres" = {N(c.Litres)}, "Valeurs_NoteLitres" = {T(c.Note)}
                WHERE {cle} AND "VerifieeLe" IS NULL AND "Valeurs_Litres" IS NOT DISTINCT FROM {N(LitresAvant(c))};
                """);
            Sources(sql, c.Marque, c.Modele, c.Moteur, c.Lues);
            // Le niveau affiché est celui de la meilleure source, anciennes comprises.
            sql.AppendLine($"""
                UPDATE "FichesMoteur" f SET "Valeurs_NiveauLitres" = CASE WHEN "Valeurs_Litres" IS NULL THEN NULL ELSE (
                    SELECT s."Niveau" FROM "SourcesFiches" s WHERE s."FicheMoteurId" = f."Id" AND s."Donnee" = 'Litres'
                    ORDER BY CASE s."Niveau" WHEN 'Constructeur' THEN 1 WHEN 'MemeMoteur' THEN 2 ELSE 3 END LIMIT 1) END
                WHERE {cle} AND "VerifieeLe" IS NULL AND "Valeurs_Litres" IS NOT DISTINCT FROM {N(c.Litres)};
                """);
        }
        foreach (var s in Serrages)
        {
            var colonne = $"\"Valeurs_{s.Donnee}\"";
            var qui = $"\"CodeMoteur\" IN ({string.Join(", ", s.Codes.Select(c => T(c)))}) AND \"Modele\" LIKE {T(s.Modele + "%")} AND \"Sources\" IS NOT NULL AND \"VerifieeLe\" IS NULL";
            sql.AppendLine($"UPDATE \"FichesMoteur\" SET {colonne} = {N(s.Couple)} WHERE {qui} AND {colonne} IS NULL;");
            sql.AppendLine($"""
                INSERT INTO "SourcesFiches" ("FicheMoteurId", "Donnee", "Valeur", "Nom", "Lien", "Niveau")
                SELECT "Id", {T(s.Donnee.ToString())}, {T(s.Valeur)}, {T(s.Doc.Nom)}, {T(s.Doc.Lien)}, 'NonOfficiel' FROM "FichesMoteur" WHERE {qui} AND {colonne} = {N(s.Couple)};
                """);
        }
        foreach (var f in Filtres)
        {
            sql.AppendLine($"""
                UPDATE "FichesMoteur" SET "Valeurs_FiltreHuile" = {T(f.Reference)}, "Valeurs_TypeFiltre" = 'Cartouche'
                WHERE {Cle(f.Marque, f.Modele, f.Moteur)} AND "VerifieeLe" IS NULL AND "Valeurs_FiltreHuile" IS NULL;
                """);
            Sources(sql, f.Marque, f.Modele, f.Moteur, [new Lue(DonneeFiche.FiltreHuile, f.Reference, f.Doc, NiveauSource.NonOfficiel)]);
        }
        // Deux bouchons à ne pas serrer comme les autres.
        Attention(sql, "N20", "Bouchon : 8 N·m seulement si le carter est en plastique (propulsion), 25 N·m sur les xDrive.");
        Attention(sql, "EA211 evo 1.5 TSI", "Bouchon en plastique sur certaines voitures : un quart de tour jusqu'à la butée, pas de clé dynamométrique.");
        // Sens de serrage, sauf si l'admin a réécrit la consigne.
        sql.AppendLine($"""
            UPDATE "EtapesTravail" SET "Consigne" = "Consigne" || '{SensBouchon}' WHERE "Libelle" LIKE '%couple-bouchon%' AND "Consigne" LIKE 'Joint : %trait de peinture entre le bouchon et le carter.';
            UPDATE "EtapesTravail" SET "Consigne" = "Consigne" || '{SensFiltre}' WHERE "Libelle" LIKE '%couple-filtre%' AND ("Consigne" LIKE 'Joints livrés avec le filtre%' OR "Consigne" LIKE 'L''outil (%');
            """);
        return sql.ToString();
    }

    private static void Attention(StringBuilder sql, string code, string texte) => sql.AppendLine(
        $"UPDATE \"FichesMoteur\" SET \"Valeurs_Attention\" = concat_ws(' ', {T(texte)}, \"Valeurs_Attention\") WHERE \"CodeMoteur\" = {T(code)} AND \"Sources\" IS NOT NULL AND \"VerifieeLe\" IS NULL;");

    /// <summary>La quantité écrite par la migration SourcesDesFiches.</summary>
    private static decimal? LitresAvant(Correction c) =>
        Corrections.SingleOrDefault(a => (a.Marque, a.Modele, a.Moteur) == (c.Marque, c.Modele, c.Moteur)) is { } ancienne ? ancienne.Litres
            : Nouvelles.Single(f => (f.Voiture.Marque, f.Voiture.Modele, f.Voiture.Moteur) == (c.Marque, c.Modele, c.Moteur)).Voiture.M.Litres;
}
