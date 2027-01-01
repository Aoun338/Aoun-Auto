using System.Text;
using AounAuto.Domain.Vidanges;
using static AounAuto.Infrastructure.Donnees.DonneesVidange;

namespace AounAuto.Infrastructure.Donnees;

/// <summary>
/// Sources des 30 premières fiches et nouvelles voitures, insérées une seule fois par la migration SourcesDesFiches.
/// Règle : chaque quantité d'huile a au moins une source avec son lien. Une notice du constructeur passe avant les autres sites.
/// Deux notices proches : la plus basse, à compléter à la jauge. Écart trop grand ou doute sur le carter : pas de quantité, et la note dit pourquoi.
/// </summary>
internal static partial class DonneesFichesSourcees
{
    internal sealed record Doc(string Nom, string? Lien);
    internal sealed record Lue(DonneeFiche Donnee, string Valeur, Doc Doc, NiveauSource Niveau);
    internal sealed record Fiche(V Voiture, Lue[] Lues);
    /// <summary>Une des 30 premières fiches : quantité à écrire (la même si elle ne change pas) et sources lues.</summary>
    internal sealed record Correction(string Marque, string Modele, string Moteur, decimal? Litres, string? Note, Lue[] Lues);

    private const string Releve = ", relevée par findservicehistory.fr";
    private const string Box = "https://public.servicebox.peugeot.com/APddb/modeles/", BoxOpel = "https://public.servicebox.peugeot.com/OVddb/OV/",
        Skoda = "https://ownersmanuals.blob.core.windows.net/ownersmanuals/en/", Hyu = "https://dmassets.hyundai.com/is/content/hyundaiautoever/",
        KiaW = "https://ownersmanual.kia.com/full_webhelp/", Suz = "https://media.prd.suzuki.nl/media/documents/", Seat = "https://www.seat.co.uk/datamanual-manual/",
        Toy = "https://myportalcontent.toyota-europe.com/Manuals/", MgUk = "https://www.mg.co.uk/sites/default/files/", Lib = "https://www.manualslib.com/manual/",
        FordC = "https://www.fordservicecontent.com/Ford_Content/Catalog/owner_information/";

    // Notices Peugeot, Citroën et Opel (mêmes moteurs).
    private static readonly Doc
        P208 = new("Notice Peugeot 208 (2016)" + Releve, Box + "208/208_208/ed01-16/en_us/208_208_208_ed01-16_en_us.pdf"),
        P208Lib = new("Notice Peugeot 208, pages diesel", Lib + "683649/Peugeot-208.html?page=209"),
        P308 = new("Notice Peugeot 308 (2016)" + Releve, Box + "308n/308n_308/ed01-16/en_us/308n_308n_308_ed01-16_en_us.pdf"),
        P207 = new("Notice Peugeot 207 (2011)" + Releve, Box + "207/207_207/ed01-11/en_us/207_207_207_ed01-11_en_us.pdf"),
        P508 = new("Notice Peugeot 508 (2016)" + Releve, Box + "508/508_508/ed01-16/en_us/508_508_508_ed01-16_en_us.pdf"),
        PExpert = new("Notice Peugeot Expert (2025)" + Releve, Box + "expert/expert_expert3vu/ed05-25/en_us/PEXTRCO2505en-1.pdf"),
        PBoxer = new("Notice Peugeot Boxer (2016)" + Releve, Box + "boxer/boxer_boxer/ed01-16/en_us/boxer_boxer_boxer_ed01-16_en_us.pdf"),
        CorsaF = new("Notice Opel Corsa F (2019)" + Releve, BoxOpel + "en_VX/Corsa_F/2017_2022/2019_10/manual_user/ID-VCRFORIE1910-en_3_online.pdf"),
        CorsaF23 = new("Notice Opel Corsa F (2023)" + Releve, BoxOpel + "en_VX/Corsa_F/2023_2028/2023_09/manual_user/VCORSFO2309en_23_online.pdf"),
        AstraL = new("Notice Opel Astra L (2022)" + Releve, BoxOpel + "en_VX/Astra_L/2021_2026/2022_04/manual_user/ID-VASLORIE2204-en_4_online.pdf"),
        Grandland = new("Notice Opel Grandland X (2019)" + Releve, BoxOpel + "en_VX/Grandland_X/2018_2023/2020/manual_user/ID-VGDAORIE1909-en_19_online.pdf"),
        Crossland = new("Notice Opel Crossland X (2019)" + Releve, BoxOpel + "en_VX/Crossland_X/2017_2022/2020/manual_user/ID-VCDAORIE1909-en_14_online.pdf"),
        CorsaD10 = new("Notice Opel Corsa D (2010)" + Releve, BoxOpel + "en_VX/Corsa_D/2010_2015/2010_5/manual_user/Corsa_5_en_Vx.pdf"),
        ComboD = new("Notice Opel Combo D (2017), jumeau du Fiat Doblo" + Releve, BoxOpel + "en_GB/Combo_D/2012_2018/2017/manual_user/ID-OCBDOBSE1605-en_13_online.pdf"),
        Dv5Norme = new("Page officielle Vauxhall sur le 1.5 BlueHDi", "https://www.vauxhall.co.uk/maintenance-services/warranties-care/1-5-blue-hdi-diesel-engine-key-information.html");

    // Notices Dacia, Renault, Nissan, Fiat.
    private static readonly Doc
        Lodgy = new("Notice Lodgy, page 124", Lib + "554578/Renault-Lodgy.html?page=124"),
        Duster = new("Notice Duster, page 120", Lib + "554581/Renault-Duster.html?page=120"),
        Sandero = new("Notice Sandero, page 108", Lib + "554584/Renault-Sandero.html?page=108"),
        Clio = new("Notice Clio, page 107 (génération non précisée)", Lib + "1080091/Renault-Clio.html?page=107"),
        Juke = new("Notice Nissan Juke (2020)" + Releve, "https://www.nissan.com.mt/content/dam/Nissan/malta/Owners-manual/JUKE/Juke-2020.pdf"),
        Micra = new("Notice Nissan Micra (2021)" + Releve, "https://libs-europe.nissan-cdn.net/nissan-prod-iom/gb/en/micra_0k14_e0_2021/pdf/om21en-0k14e0eur.pdf"),
        Qashqai = new("Notice Nissan Qashqai (2020)" + Releve, "https://www.nissan.com.mt/content/dam/Nissan/malta/Owners-manual/QASHQAI/Qashqai-2020.pdf"),
        Fiorino = new("Notice Fiat Fiorino, page 182", Lib + "2404741/Fiat-Fiorino.html?page=182"),
        Tipo = new("Notice Fiat Tipo (2017), copie d'un revendeur", "https://www.puretyre.co.uk/manuals/fiat/tipo-2017.pdf");

    // Volkswagen ne publie pas les litres : les notices Skoda et Seat donnent ceux des mêmes moteurs.
    private static readonly Doc
        Fabia2 = new("Notice Skoda Fabia II, page 161", Lib + "849032/Skoda-Fabia.html?page=161"),
        Fabia2Bis = new("Notice Skoda Fabia II, page 211", Lib + "831168/Skoda-Fabia.html?page=211"),
        Fabia08 = new("Notice Skoda Fabia II (2008)" + Releve, Skoda + "Fabia_54/05-2008/OwnersManual.pdf"),
        Yeti = new("Notice Skoda Yeti, page 212", Lib + "740001/Skoda-Yeti.html?page=212"),
        Octavia2 = new("Notice Skoda Octavia II (2012)" + Releve, Skoda + "Octavia_1Z/11-2012/OwnersManual.pdf"),
        Octavia3 = new("Notice Skoda Octavia III (2012)" + Releve, Skoda + "Octavia_5E/11-2012/OwnersManual.pdf"),
        Octavia3Lib = new("Notice Skoda Octavia, page 222", Lib + "829549/Skoda-Octavia.html?page=222"),
        Octavia3R = new("Notice Skoda Octavia III (2013)" + Releve, Skoda + "Octavia_5E/11-2013/OwnersManual.pdf"),
        Octavia16 = new("Notice Skoda Octavia III (2016)" + Releve, Skoda + "Octavia_5E/11-2016/OwnersManual.pdf"),
        Rapid = new("Notice Skoda Rapid (2014)" + Releve, Skoda + "Rapid_NH/11-2014/OwnersManual.pdf"),
        IbizaSt = new("Notice Seat Ibiza, page 262", Lib + "1275678/Seat-Ibiza-St.html?page=262"),
        Ibiza12 = new("Notice Seat Ibiza (2012)" + Releve, Seat + "ibiza/my12_w45/en-uk/Ibiza_EN.pdf"),
        Leon10 = new("Notice Seat Leon (2010)" + Releve, Seat + "leon/my10_w45/en-uk/Leon_EN.pdf"),
        Leon13 = new("Notice Seat Leon (2013)" + Releve, Seat + "leon/my13_w45/en-uk/Leon_SE370_EN.pdf");

    // Notices Hyundai, Kia, Suzuki, Toyota, MG, Ford.
    private static readonly Doc
        I10Lib = new("Notice Hyundai i10, page 406", Lib + "1277288/Hyundai-I10.html?page=406"),
        I10Ia = new("Notice Hyundai i10 (2014-2019)" + Releve, Hyu + "i10+IApdf"),
        I10Ac3 = new("Notice Hyundai i10 (depuis 2020)" + Releve, Hyu + "i10+AC3pdf"),
        I20Gb = new("Notice Hyundai i20 (2015-2020)" + Releve, Hyu + "i20+GBpdf"),
        I20Bc3 = new("Notice Hyundai i20 et Bayon (depuis 2020)" + Releve, Hyu + "i20+Bayon+BC3pdf"),
        KonaOs = new("Notice Hyundai Kona (2017-2023)" + Releve, Hyu + "Kona+OSpdf"),
        TucsonTl = new("Notice Hyundai Tucson (2015-2020)" + Releve, Hyu + "Tucscon+TLepdf"),
        I30Gd = new("Notice Hyundai i30 (2012-2017)" + Releve, Hyu + "i30+GDe+-combinedpdf"),
        I30Pd = new("Notice Hyundai i30 (2025)" + Releve, Hyu + "PDe_2025_en_UKpdf"),
        I40 = new("Notice Hyundai i40 (2011-2019)" + Releve, Hyu + "i40pdf"),
        SantaFe = new("Notice Hyundai Santa Fe (2018-2020)" + Releve, Hyu + "Santa+Fe+TMpdf"),
        HyuSite = new("Notices officielles Hyundai en ligne", "https://ownersmanual.hyundai.com/"),
        PicantoJa = new("Notice Kia Picanto (2022), chapitre 9", KiaW + "JA/2022/en_GB/topics/chapter9_7.html"),
        RioYb = new("Notice Kia Rio (2019)" + Releve, KiaW + "YB/2019/en_GB/manual/20180717040649896_2ZZ4OISC.pdf"),
        CeedJd = new("Notice Kia Ceed (2018)" + Releve, KiaW + "JD/2018/en_GB/manual/20180110062524727_1OLXYMD9.pdf"),
        CeedCd = new("Notice Kia Ceed (2022)" + Releve, KiaW + "CD/2022/en_GB/topics/chapter9_8.html"),
        Optima = new("Notice Kia Optima (2019)" + Releve, KiaW + "JF/2019/en_GB/manual/20180719040355353_25WD1G8F.pdf"),
        SportageNq5 = new("Notice Kia Sportage (2022)" + Releve, KiaW + "NQ5/2022/en_GB/topics/chapter9_8.html"),
        SportageQl = new("Notice Kia Sportage (2021)" + Releve, KiaW + "QL/2021/en_GB/manual/20210524003450153_3WP0AUZ7.pdf"),
        Celerio = new("Notice Suzuki Celerio (2016)" + Releve, Suz + "Gebruikershandleiding_Celerio_2016.pdf"),
        Swift17 = new("Notice Suzuki Swift (2017)" + Releve, Suz + "Gebruikershandleiding_Swift_2017_compressed.pdf"),
        Baleno = new("Notice Suzuki Baleno (2018)" + Releve, Suz + "Gebruikershandleiding_Baleno_2018.pdf"),
        Jimny16 = new("Notice Suzuki Jimny (2016)" + Releve, Suz + "Gebruikershandleiding_Jimny_2016.pdf"),
        Jimny19 = new("Notice Suzuki Jimny (2019)" + Releve, Suz + "Gebruikershandleiding_Jimny_2019-min.pdf"),
        Vitara16 = new("Notice Suzuki Vitara (2016)" + Releve, Suz + "Gebruikershandleiding_Vitara_2016.pdf"),
        Yaris = new("Notice Toyota Yaris" + Releve, Toy + "toyota/YARISHB_WE_OM52A70E.pdf"),
        VersoS = new("Notice Toyota Verso-S" + Releve, Toy + "Toyota/VERSO-S_EE_52D18E.pdf"),
        Corolla = new("Notice Toyota Corolla" + Releve, Toy + "Toyota/Corolla+TMMT_EE_12F04E.pdf"),
        AurisH = new("Notice Toyota Auris hybride" + Releve, Toy + "Toyota/Auris+Hybrid+Touring+Sports_EE_12J03E.pdf"),
        MgZs17 = new("Notice MG ZS (2017)" + Releve, MgUk + "2021-11/MG_ZS_MY17_Owner_Manual.pdf"),
        Mg3 = new("Notice MG3 (2016)" + Releve, MgUk + "2021-11/MG3%20MY16%20Owner%20Manual.pdf"),
        MgHs = new("Notice MG HS" + Releve, MgUk + "2021-11/MG%20HS%20Owner%20Manual.pdf"),
        FordDoc = new("Notices Ford relevées par findservicehistory.fr", "https://www.findservicehistory.fr/quelle-huile-moteur/ford"),
        Ford20 = new("Notice Ford (décembre 2020)" + Releve, FordC + "CG3654en-202012-20201214103157.pdf");

    // BMW et Mercedes, puis les sites qui ne sont pas officiels.
    private static readonly Doc
        BmwF30 = new("Fiche de presse BMW 320i (2012)", "https://www.press.bmwgroup.com/global/article/attachment/T0124415EN/182954"),
        BmwE46 = new("Notice BMW Série 3 E46 (2004), page 168", Lib + "18585/Bmw-325i.html?page=168"),
        MbNormes = new("Liste officielle des huiles Mercedes, relevée par findservicehistory.fr", "https://www.findservicehistory.fr/quelle-huile-moteur/mercedes-benz"),
        CarGolf = new("cararac.com, Golf", "https://cararac.com/engine_oil/volkswagen/golf.html"),
        CarPolo = new("cararac.com, Polo", "https://cararac.com/engine_oil/volkswagen/polo.html"),
        CarBmw = new("cararac.com, Série 3", "https://cararac.com/engine_oil/bmw/3-series.html"),
        AutoDataF30 = new("auto-data.net, 320d de 2015", "https://www.auto-data.net/en/bmw-3-series-sedan-f30-lci-facelift-2015-320d-190hp-22886"),
        CarMb = new("cararac.com, Classe C", "https://cararac.com/engine_oil/mercedes-benz/c-class.html"),
        Oscaro = new("Catalogue Oscaro, filtres MISFAT", null), Bymycar = new("bymycar", null), AutoDoc = new("auto-doc", null), Mavidange = new("engineoiljournal et mavidange", null);

    private static Lue C(Doc doc, string valeur, DonneeFiche donnee = DonneeFiche.Litres) => new(donnee, valeur, doc, NiveauSource.Constructeur);
    private static Lue Mm(Doc doc, string valeur, DonneeFiche donnee = DonneeFiche.Litres) => new(donnee, valeur, doc, NiveauSource.MemeMoteur);
    private static Lue W(Doc doc, string valeur, DonneeFiche donnee = DonneeFiche.Litres) => new(donnee, valeur, doc, NiveauSource.NonOfficiel);
    private static Lue Filtre(string reference) => new(DonneeFiche.FiltreHuile, reference, Oscaro, NiveauSource.NonOfficiel);

    private const string Jauge = " Complétez à la jauge.";

    /// <summary>Nouveau moteur : ce qu'on n'a pas lu reste vide (outils, couples, joint).</summary>
    private static M Mot(string code, bool diesel, string? viscosite, string? norme, decimal? litres, string? note = null, string? filtre = null, string type = "Inconnu", string? attention = null) =>
        new(code, diesel, viscosite, norme, litres, note, filtre, type, null, null, null, null, null, null, attention, "Une source par valeur, avec son lien, dans la liste de la fiche.");

    private static Fiche F(string marque, string modele, string moteur, int? debut, int? fin, M m, params Lue[] lues) =>
        new(new V(marque, modele, moteur, debut, fin, m), m.FiltreHuile is { } f ? [.. lues, Filtre(f)] : lues);

    private const string Vw = "VW 504 00 ou VW 502 00", VwD = "VW 507 00", Ll04 = "BMW Longlife-04";

    private static readonly Lue NVw2 = Mm(Octavia2, Vw, DonneeFiche.Norme), NVw3 = Mm(Octavia3, Vw, DonneeFiche.Norme), NVwD2 = Mm(Octavia2, VwD, DonneeFiche.Norme), NVwD3 = Mm(Octavia3, VwD, DonneeFiche.Norme);

    private static readonly M
        Ea111Mpi12 = Mot("EA111 1.2", false, "5W-30", Vw, 2.8m, "Les notices donnent de 2,75 à 3,2 L." + Jauge),
        Ea111Mpi14 = Mot("EA111 1.4 16V", false, "5W-30", Vw, 3.2m),
        Ea111Tsi14 = Mot("EA111 1.4 TSI", false, "5W-30", Vw, 3.6m, "Les notices donnent de 3,3 à 3,6 L." + Jauge),
        Ea111Tsi12 = Mot("EA111 1.2 TSI", false, "5W-30", Vw, 3.6m, "Les notices donnent 3,6 ou 3,9 L selon la voiture. Commencez par 3,6 L et complétez à la jauge."),
        Mpi16 = Mot("1.6 MPI 8V", false, "5W-30", Vw, 4.1m, "Les notices donnent de 4,1 à 4,5 L. Commencez par 4,1 L et complétez à la jauge."),
        Ea189x = Mot("EA189", true, "5W-30", VwD, 4.3m, "Jusqu'à 4,5 L sur certaines voitures du 1.6 TDI, 4,8 L pour le 2.0 TDI." + Jauge),
        Ea211x = Mot("EA211", false, "5W-30", Vw, 4m, null, null, "Visse"),
        Ea211Mpi = Mot("EA211 1.0 MPI", false, "5W-30", Vw, 3.4m, "Une autre version est donnée à 3,75 L." + Jauge),
        Ea211Evo = Mot("EA211 evo 1.5 TSI", false, null, null, 4.3m, "Un seul site trouvé, pas de notice officielle. Commencez par 3,8 L et complétez à la jauge.", attention: "L'huile change selon la voiture (0W-20 ou 5W-30) : lisez la norme dans le carnet."),
        Ea288x = Mot("EA288", true, "5W-30", VwD, 4.6m, "5,5 L sur certains codes moteur du 2.0 TDI." + Jauge, null, "Cartouche");

    private static readonly Lue[]
        LMpi12 = [Mm(Fabia2, "2,8 L"), Mm(Fabia2Bis, "2,8 L"), Mm(Fabia08, "2,75 à 3,2 L"), NVw2], LMpi14 = [Mm(Fabia2, "3,2 L"), Mm(Fabia2Bis, "3,2 L"), NVw2],
        LTsi14 = [Mm(Yeti, "3,6 L"), Mm(Octavia2, "3,3 à 3,6 L"), NVw2], LTsi12 = [Mm(Fabia2, "3,6 L"), Mm(Yeti, "3,9 L"), NVw2],
        LMpi16 = [Mm(Octavia2, "4,1 à 4,5 L"), Mm(Leon10, "4,1 à 4,5 L"), NVw2], LTdi189 = [Mm(Yeti, "4,3 L"), Mm(Fabia2, "4,3 L (1.6 TDI)"), NVwD2],
        L211 = [Mm(Octavia3, "4 L"), Mm(Leon13, "4 L (1.4 TSI)"), NVw3], LTdi288 = [Mm(Octavia3, "4,6 L"), Mm(Octavia3Lib, "4,6 L"), NVwD3];

    private static readonly M
        K9k = Mot("K9K", true, "5W-30", "RN0720", 4.5m, null, null, "Visse", "RN0720 est l'huile des versions avec filtre à particules. Sans filtre à particules, lisez la norme dans le carnet."),
        K7m = Mot("K7J / K7M 8V", false, null, null, 3.3m, attention: "Viscosité et norme : lisez le carnet."),
        K4m = Mot("K4M 1.6 16V", false, null, null, 4.8m, attention: "Viscosité et norme : lisez le carnet."),
        D4fx = Mot("D4F", false, "5W-40", "RN0710", 4m, "Un site non officiel donne 3,4 L. Commencez par 3,5 L et complétez à la jauge."),
        H5f = Mot("H5F 1.2 TCe", false, null, null, 4.6m, attention: "Viscosité et norme : lisez le carnet. Moteur connu pour consommer de l'huile : regardez la jauge de près."),
        Eb0 = Mot("EB0 1.0", false, null, null, 3.3m, "La notice donne 3,31 L.", attention: Courroie),
        Eb2x = Mot("EB2 1.2", false, "0W-30", "PSA B71 2312", 3.3m, "Les notices donnent de 3,25 à 3,56 L selon la version." + Jauge, attention: Courroie),
        Dv4 = Mot("DV4 1.4 HDi", true, null, null, 3.75m, attention: "Viscosité et norme : lisez le carnet."),
        Dv6x = Mot("DV6 1.6 HDi", true, "5W-30", "PSA B71 2290", 3.75m, null, null, "Cartouche", "Couvercle en plastique : douille exacte, jamais de pince."),
        Dv6Blue = Dv6x with { Code = "DV6F 1.6 BlueHDi", Viscosite = "0W-30", Norme = "PSA B71 2312" },
        Dv5x = Mot("DV5 1.5 BlueHDi", true, null, "FPW9.55535/03", null, "Les notices vont de 3,75 à 5,75 L selon la voiture. Mesurez l'huile vidangée, versez 3,5 L et complétez à la jauge.", attention: "Viscosité : lisez le carnet.");

    private const string Courroie = "Courroie de distribution dans l'huile : une huile sans la bonne norme l'abîme. Lisez la norme dans le carnet, jamais d'huile « équivalente ».";

    private static readonly Lue[]
        LK9k = [Mm(Lodgy, "4,5 L"), Mm(Duster, "4,5 L")], LEb2 = [Mm(P208, "3,31 ou 3,56 L"), Mm(P308, "3,25 ou 3,5 L")],
        LDv6 = [Mm(P208Lib, "3,75 L"), Mm(P308, "3,75 L")], LDv5 = [Mm(Crossland, "3,75 L"), Mm(AstraL, "3,8 L"), Mm(Grandland, "3,95 L"), Mm(CorsaF, "4 L"), Mm(PExpert, "5,75 L"), Mm(Dv5Norme, "FPW9.55535/03", DonneeFiche.Norme)];

    private const string A5 = "ACEA A5/B5", C23 = "ACEA C2 ou C3";

    private static readonly M
        Mpi12H = Mot("Kappa 1.2 MPI", false, "5W-30", A5, 3.5m), Mpi14H = Mot("1.4 MPI", false, null, A5, 3.5m, attention: "Viscosité : lisez le carnet."),
        Gdi16 = Mot("Gamma 1.6 GDi", false, "5W-30", A5, 3.6m), Tgdi10 = Mot("Kappa 1.0 T-GDi", false, null, null, 3.6m, attention: "L'huile change selon l'année (0W-20, 0W-30 ou 5W-30) : lisez le carnet."),
        CrdiU2 = Mot("U-II CRDi", true, "5W-30", C23, 5.3m), CrdiSm = Mot("Smartstream D1.6", true, "0W-20", "ACEA C5, C2 ou C3", 4.4m),
        Crdi20 = Mot("R 2.0 CRDi", true, "5W-30", C23, null, "Les notices donnent 6,3, 6,5 ou 7,6 L. Lisez le carnet, versez 5,5 L et complétez à la jauge.");

    private static readonly M
        Mjt13 = Mot("1.3 Multijet", true, null, null, 3.2m, "3,2 L sur les anciens carters, 3,9 L sur les Euro 6." + Jauge, attention: "Viscosité et norme : lisez le carnet."),
        BmwN46 = Mot("N42 / N46 2.0", false, null, null, 4.25m, "Un seul site trouvé, pas de notice officielle. Commencez par 3,75 L et complétez à la jauge.", attention: LireBmw),
        BmwN47 = Mot("N47", true, "5W-30", Ll04, 5.2m, "Un seul site trouvé, pas de notice officielle. Commencez par 4,7 L et complétez à la jauge.", attention: LireBmw),
        BmwB47 = BmwN47 with { Code = "B47", Litres = 5m, NoteLitres = "Deux sites non officiels donnent 5 L, pour la version de 2015. Complétez à la jauge." },
        MbK = Mot("M271", false, null, "MB 229.5", 5.5m, NoteMb, attention: LireMb), MbCdi = Mot("OM646 / OM651 CDI", true, null, null, 6.5m, NoteMb, attention: LireMb);

    private const string LireBmw = "Viscosité et norme Longlife : à confirmer dans le carnet. Certaines versions n'ont pas de jauge : le niveau se lit sur l'écran, moteur chaud.";
    private const string LireMb = "Viscosité : lisez le carnet. Certaines versions n'ont pas de jauge : le niveau se lit sur l'écran.";
    private const string NoteMb = "Un seul site trouvé, pas de notice officielle. Versez un demi-litre de moins et complétez au niveau.";

    internal static readonly Fiche[] Nouvelles =
    [
        // Volkswagen Golf
        F("Volkswagen", "Golf 5", "1.4 16V 75/80", 2003, 2008, Ea111Mpi14, LMpi14),
        F("Volkswagen", "Golf 5", "1.4 TSI 122/140", 2006, 2008, Ea111Tsi14 with { Attention = "Filtre MISFAT : L115 jusqu'en mai 2008, Z140 à partir de juin 2008 (Oscaro)." }, [.. LTsi14, W(CarGolf, "3,6 L")]),
        F("Volkswagen", "Golf 5", "1.6 102", 2003, 2008, Mpi16, [.. LMpi16, W(CarGolf, "4,5 L")]),
        F("Volkswagen", "Golf 5", "1.9 TDI 90/105", 2003, 2008, Mot("1.9 TDI", true, "5W-30", VwD, 4.3m, "Un seul site trouvé : 4,3 L avec filtre à particules, 3,8 à 4,3 L sans. Commencez par 3,8 L et complétez à la jauge.", "L105", "Cartouche",
            "VW 507 00 pour les versions avec filtre à particules ; sans, lisez le carnet."), W(CarGolf, "4,3 L (3,8 à 4,3 L sans filtre à particules)")),
        F("Volkswagen", "Golf 5", "2.0 TDI 140", 2003, 2008, Mot("2.0 TDI injecteurs-pompes", true, "5W-30", VwD, 4.3m, "Un site donne 4,3 L, un autre 3,8 L. Commencez par 3,8 L et complétez à la jauge.", "L105", "Cartouche",
            "VW 507 00 pour les versions avec filtre à particules ; sans, lisez le carnet."), W(CarGolf, "4,3 L")),
        F("Volkswagen", "Golf 6", "1.2 TSI 85/105", 2009, 2012, Ea111Tsi12, [.. LTsi12, W(CarGolf, "3,6 à 3,9 L")]),
        F("Volkswagen", "Golf 6", "1.4 80", 2008, 2012, Ea111Mpi14, LMpi14),
        F("Volkswagen", "Golf 6", "1.4 TSI 122/160", 2008, 2012, Ea111Tsi14, [.. LTsi14, W(CarGolf, "3,6 L")]),
        F("Volkswagen", "Golf 6", "1.6 102", 2008, 2012, Mpi16 with { FiltreHuile = "Z291", TypeFiltre = "Visse" }, LMpi16),
        F("Volkswagen", "Golf 6", "1.6 TDI 90/105", 2009, 2012, Ea189x with { Code = "EA189 1.6 TDI", FiltreHuile = "L120", TypeFiltre = "Cartouche" }, [.. LTdi189, W(CarGolf, "4,3 L")]),
        F("Volkswagen", "Golf 6", "2.0 TDI 110/140", 2008, 2012, Ea189x with { Code = "EA189 2.0 TDI" }, [.. LTdi189, W(CarGolf, "4 à 4,3 L")]),
        F("Volkswagen", "Golf 7", "1.0 TSI 85/110/115", 2015, 2020, Ea211x with { Code = "EA211 1.0 TSI", NoteLitres = "Un seul site trouvé, pas de notice officielle. Commencez par 3,5 L et complétez à la jauge.",
            Attention = "Les versions avec filtre à particules essence demandent une autre huile (0W-20 ou 5W-30) : lisez le carnet." }, W(CarGolf, "4 L"), Mm(Octavia16, Vw, DonneeFiche.Norme)),
        F("Volkswagen", "Golf 7", "1.2 TSI 85/105/110", 2012, 2017, Ea211x with { Code = "EA211 1.2 TSI", FiltreHuile = "Z646" }, [.. L211, W(CarGolf, "4 L")]),
        F("Volkswagen", "Golf 7", "1.4 TSI 122/125/150", 2012, 2018, Ea211x with { Code = "EA211 1.4 TSI" }, [.. L211, W(CarGolf, "4 L")]),
        F("Volkswagen", "Golf 7", "1.5 TSI 130/150", 2017, 2020, Ea211Evo, W(CarGolf, "4,3 L")),
        F("Volkswagen", "Golf 7", "GTI 2.0 TSI 220/230", 2013, 2020, Mot("EA888 2.0 TSI", false, "5W-30", Vw, 5.7m, "De 4,6 à 5,7 L selon la version du moteur. Commencez par 5,2 L et complétez à la jauge."), Mm(Octavia3R, "4,6 à 5,7 L"), W(CarGolf, "5,7 L"), NVw3),

        // Volkswagen Polo
        F("Volkswagen", "Polo IV", "1.2 55/65", 2002, 2009, Ea111Mpi12, [.. LMpi12, W(CarPolo, "2,8 L")]),
        F("Volkswagen", "Polo IV", "1.4 16V 75/80", 2002, 2009, Ea111Mpi14, [.. LMpi14, W(CarPolo, "3,2 L")]),
        F("Volkswagen", "Polo IV", "1.4 TDI 70/80", 2005, 2009, Mot("1.4 TDI injecteurs-pompes", true, null, null, 3.8m, "Un site donne de 3,8 à 4,4 L." + Jauge, attention: "VW 505 01 ou VW 507 00 selon la version : lisez le carnet."), Mm(Fabia08, "3,8 L"), W(CarPolo, "3,8 à 4,4 L")),
        F("Volkswagen", "Polo V", "1.0 MPI 60/75", 2014, 2017, Ea211Mpi with { NoteLitres = "Un seul site trouvé, pas de notice officielle. Commencez par 3 L et complétez à la jauge." }, W(CarPolo, "3,4 L")),
        F("Volkswagen", "Polo V", "1.2 60/70", 2009, 2014, Ea111Mpi12, [.. LMpi12, W(CarPolo, "2,8 L")]),
        F("Volkswagen", "Polo V", "1.2 TSI 90/105", 2009, 2014, Ea111Tsi12, [.. LTsi12, W(CarPolo, "3,6 à 3,9 L")]),
        F("Volkswagen", "Polo V (après 2014)", "1.2 TSI 90/110", 2014, 2017, Ea211x with { Code = "EA211 1.2 TSI" }, [.. L211, W(CarPolo, "4 L")]),
        F("Volkswagen", "Polo V", "1.4 85", 2009, 2014, Ea111Mpi14, [.. LMpi14, W(CarPolo, "3,2 L")]),
        F("Volkswagen", "Polo V", "1.6 TDI 75/90/105", 2009, 2014, Ea189x with { Code = "EA189 1.6 TDI" }, [.. LTdi189, W(CarPolo, "4,3 L")]),
        F("Volkswagen", "Polo VI", "1.0 MPI 65/75/80", 2017, null, Ea211Mpi, W(CarPolo, "3,4 L ou 3,75 L selon la puissance")),
        F("Volkswagen", "Polo VI", "1.6 MPI 90/110", 2017, null, Ea211x with { Code = "EA211 1.6 MPI", NoteLitres = "Un seul site trouvé, pas de notice officielle. Commencez par 3,5 L et complétez à la jauge.", Attention = "Norme à confirmer dans le carnet." }, W(CarPolo, "4 L")),
        F("Volkswagen", "Polo VI", "1.6 TDI 80/95", 2017, 2020, Ea288x with { Code = "EA288 1.6 TDI", NoteLitres = "Un site donne 4,7 L." + Jauge }, [.. LTdi288, W(CarPolo, "4,7 L")]),

        // Autres Volkswagen, Audi, Seat, Skoda
        F("Volkswagen", "Jetta VI", "1.6 TDI 105", 2010, 2014, Ea189x with { Code = "EA189 1.6 TDI" }, LTdi189),
        F("Volkswagen", "Tiguan I", "2.0 TDI 110/140", 2007, 2015, Ea189x with { Code = "EA189 2.0 TDI" }, LTdi189),
        F("Volkswagen", "Passat B8", "2.0 TDI 150", 2014, 2019, Ea288x with { Code = "EA288 2.0 TDI" }, LTdi288),
        F("Audi", "A3 (8V)", "1.6 / 2.0 TDI", 2012, 2020, Ea288x, LTdi288),
        F("Audi", "A3 (8V)", "1.2 / 1.4 TFSI", 2012, 2018, Ea211x, L211),
        F("Seat", "Ibiza IV", "1.2 60/70", 2008, 2015, Ea111Mpi12, [C(Ibiza12, "2,75 à 3,2 L"), .. LMpi12]),
        F("Seat", "Ibiza IV", "1.2 TSI 105", 2010, 2015, Ea111Tsi12 with { NoteLitres = null }, C(IbizaSt, "3,6 L"), NVw2),
        F("Seat", "Ibiza IV", "1.6 TDI 90/105", 2009, 2015, Ea189x with { Code = "EA189 1.6 TDI" }, LTdi189),
        F("Seat", "Ibiza V", "1.0 TSI 95/115", 2017, null, Ea211x with { Code = "EA211 1.0 TSI", FiltreHuile = "Z646", NoteLitres = "Quantité lue pour la Polo, même base, sur un site non officiel. Commencez par 3,5 L et complétez à la jauge.",
            Attention = "Les versions avec filtre à particules essence demandent une autre huile : lisez le carnet." }, W(CarPolo, "4 L (Polo VI)"), Mm(Octavia16, Vw, DonneeFiche.Norme)),
        F("Seat", "Leon III", "1.4 TSI 122/140", 2012, 2018, Ea211x with { Code = "EA211 1.4 TSI" }, C(Leon13, "4 L"), NVw3),
        F("Seat", "Leon III", "1.6 / 2.0 TDI", 2012, 2020, Ea288x, LTdi288),
        F("Skoda", "Fabia II", "1.2 60/70", 2007, 2014, Ea111Mpi12, C(Fabia2, "2,8 L"), C(Fabia2Bis, "2,8 L"), NVw2),
        F("Skoda", "Fabia II", "1.4 86", 2007, 2014, Ea111Mpi14, C(Fabia2, "3,2 L"), C(Fabia2Bis, "3,2 L"), NVw2),
        F("Skoda", "Fabia II", "1.6 TDI 75/90/105", 2010, 2014, Ea189x with { Code = "EA189 1.6 TDI", NoteLitres = null }, C(Fabia2, "4,3 L"), C(Fabia2Bis, "4,3 L"), C(Fabia2, VwD, DonneeFiche.Norme)),
        F("Skoda", "Octavia III", "1.2 / 1.4 TSI", 2012, 2018, Ea211x, C(Octavia3, "4 L"), C(Octavia3, Vw, DonneeFiche.Norme)),
        F("Skoda", "Octavia III", "1.6 / 2.0 TDI", 2012, 2020, Ea288x with { NoteLitres = null }, C(Octavia3, "4,6 L"), C(Octavia3Lib, "4,6 L"), C(Octavia3, VwD, DonneeFiche.Norme)),
        F("Skoda", "Yeti", "2.0 TDI 110/140", 2009, 2015, Ea189x with { Code = "EA189 2.0 TDI", NoteLitres = null }, C(Yeti, "4,3 L"), C(Yeti, VwD, DonneeFiche.Norme)),

        // BMW Série 3
        // Le tableau de la notice E46 est mélangé à la lecture : ces quantités sont gardées parce qu'un autre site donne les mêmes.
        F("BMW", "Série 3 (E46)", "316i / 318i", 2001, 2005, BmwN46 with { Code = "N42 / N46", NoteLitres = null }, C(BmwE46, "4,25 L"), W(CarBmw, "4 ou 4,25 L")),
        F("BMW", "Série 3 (E46)", "320i / 325i / 330i", 2000, 2005, Mot("M54 six cylindres", false, null, null, 6.5m, "6,2 L pour les 325xi et 330xi à quatre roues motrices." + Jauge, attention: LireBmw), C(BmwE46, "6,5 L"), W(CarBmw, "6,5 L")),
        F("BMW", "Série 3 (E46)", "318d / 320d", 2001, 2005, Mot("M47", true, null, null, 5.5m, "5 L pour certaines versions selon un site. Commencez par 5 L et complétez à la jauge.", attention: LireBmw), C(BmwE46, "5,5 L"), W(CarBmw, "5 ou 5,5 L")),
        F("BMW", "Série 3 (E46)", "330d", 2000, 2005, Mot("M57", true, null, null, 7m, "6,75 L pour certaines versions selon un site." + Jauge, attention: LireBmw), C(BmwE46, "7 L"), W(CarBmw, "6,75 ou 7 L")),
        F("BMW", "Série 3 (E90)", "316i / 318i / 320i", 2005, 2011, BmwN46, W(CarBmw, "4,25 L")),
        F("BMW", "Série 3 (E90)", "316d / 318d / 320d", 2007, 2011, BmwN47 with { Attention = "Filtre MISFAT : L021 ou L158 selon le moteur. " + LireBmw }, W(CarBmw, "5,2 L")),
        F("BMW", "Série 3 (E90)", "325d / 330d", 2005, 2011, Mot("M57 / N57", true, "5W-30", Ll04, 7.5m, "Un seul site trouvé, pour la 330d. Commencez par 6,5 L et complétez à la jauge.", attention: LireBmw), W(CarBmw, "7,5 L (330d)")),
        F("BMW", "Série 3 (F30)", "316i / 318i", 2012, 2018, BmwN46 with { Code = "N13 / B38", Litres = 4.2m, NoteLitres = "Un seul site trouvé : 4,2 L (316i), 4,25 L (318i). Commencez par 3,7 L et complétez à la jauge." }, W(CarBmw, "4,2 L (316i), 4,25 L (318i)")),
        F("BMW", "Série 3 (F30)", "320i / 328i", 2012, 2015, Mot("N20", false, null, null, null, "BMW donne 5,75 L pour la 320i de 2012, un site 5 L. Lisez le carnet, versez 4,5 L et complétez à la jauge.", attention: LireBmw), C(BmwF30, "5,75 L (320i)"), W(CarBmw, "5 L")),
        F("BMW", "Série 3 (F30)", "330i", 2015, 2018, Mot("B48", false, null, null, 5.25m, "Un seul site trouvé, pas de notice officielle. Commencez par 4,7 L et complétez à la jauge.", attention: LireBmw), W(CarBmw, "5,25 L")),
        F("BMW", "Série 3 (F30)", "316d / 318d / 320d", 2012, 2015, BmwN47 with { FiltreHuile = "L158" }, W(CarBmw, "5,2 L")),
        F("BMW", "Série 3 (F30, après 2015)", "318d / 320d", 2015, 2018, BmwB47, W(CarBmw, "5 L"), W(AutoDataF30, "5 L (320d)")),
        F("BMW", "Série 3 (F30)", "330d", 2012, 2018, Mot("N57", true, "5W-30", Ll04, 6.5m, "Un seul site trouvé. Commencez par 6 L et complétez à la jauge.", attention: LireBmw), W(CarBmw, "6,5 L")),
        F("BMW", "Série 3 (G20)", "320i / 330i", 2019, null, Mot("B48", false, null, null, 5.25m, "Un seul site trouvé, pas de notice officielle. Commencez par 4,7 L et complétez à la jauge.", attention: LireBmw), W(CarBmw, "5,25 L")),
        F("BMW", "Série 3 (G20)", "318d / 320d", 2019, null, Mot("B47", true, null, null, 5.5m, "Un seul site trouvé, pas de notice officielle. Commencez par 5 L et complétez à la jauge.", attention: LireBmw), W(CarBmw, "5,5 L")),
        F("BMW", "Série 3 (G20)", "330d", 2019, null, Mot("B57", true, null, null, 6.5m, "Un seul site trouvé, pas de notice officielle. Commencez par 6 L et complétez à la jauge.", attention: LireBmw), W(CarBmw, "6,5 L")),

        // Mercedes Classe C : Mercedes publie les normes, pas les litres
        F("Mercedes", "Classe C (W203)", "C180 / C200 Kompressor", 2002, 2007, MbK, W(CarMb, "5,5 L"), C(MbNormes, "MB 229.5", DonneeFiche.Norme)),
        F("Mercedes", "Classe C (W203)", "C200 CDI / C220 CDI", 2000, 2007, MbCdi with { Code = "OM611 / OM646", Attention = "Filtre MISFAT : L013 sur le C220 CDI, à comparer avec l'ancien. " + LireMb }, W(CarMb, "6,5 L")),
        F("Mercedes", "Classe C (W204)", "C180 / C200 Kompressor", 2007, 2010, MbK with { Attention = "Filtre MISFAT : L050 ou L144 selon le moteur. " + LireMb }, W(CarMb, "5,5 L"), C(MbNormes, "MB 229.5", DonneeFiche.Norme)),
        F("Mercedes", "Classe C (W204)", "C180 / C200 / C250 CGI", 2009, 2014, MbK with { Code = "M271 CGI" }, W(CarMb, "5,5 L"), C(MbNormes, "MB 229.5", DonneeFiche.Norme)),
        F("Mercedes", "Classe C (W204)", "C180 / C200 / C220 / C250 CDI", 2007, 2014, MbCdi with { Attention = "Filtre MISFAT : L013 sur le C220 CDI, à comparer avec l'ancien. MB 229.51 ou 229.52 pour le moteur OM651. " + LireMb }, W(CarMb, "6,5 L"), C(MbNormes, "MB 229.51 ou 229.52 (OM651)", DonneeFiche.Norme)),
        F("Mercedes", "Classe C (W205)", "C180 1.6", 2014, 2018, Mot("M274 1.6", false, null, "MB 229.5", 7m, NoteMb, "L184", "Cartouche", LireMb), W(CarMb, "7 L"), C(MbNormes, "MB 229.5, 229.51 ou 229.52", DonneeFiche.Norme)),
        F("Mercedes", "Classe C (W205)", "C200 / C250 / C300", 2014, 2018, Mot("M274 2.0", false, null, "MB 229.5", 7m, NoteMb, attention: LireMb), W(CarMb, "7 L"), C(MbNormes, "MB 229.5, 229.51 ou 229.52", DonneeFiche.Norme)),
        F("Mercedes", "Classe C (W205)", "C180d / C200d 1.6", 2014, 2018, Mot("OM626", true, null, null, 6.5m, NoteMb, attention: "Norme : lisez le carnet. " + LireMb), W(CarMb, "6,5 L")),
        F("Mercedes", "Classe C (W205)", "C200d / C220d 2.1", 2014, 2018, Mot("OM651", true, "5W-30", "MB 229.51 ou 229.52", 6m, NoteMb, attention: LireMb), W(CarMb, "6 L"), C(MbNormes, "MB 229.51 ou 229.52", DonneeFiche.Norme)),
        F("Mercedes", "Classe C (W205, après 2018)", "C180 / C200 / C300", 2018, 2021, Mot("M264", false, null, "MB 229.51, 229.52, 229.61, 229.71 ou 229.72", null, "Aucune source sûre pour ce moteur. Lisez le carnet.", attention: LireMb), C(MbNormes, "MB 229.51, 229.52, 229.61, 229.71 ou 229.72", DonneeFiche.Norme)),
        F("Mercedes", "Classe C (W205, après 2018)", "C200d / C220d 2.0", 2018, 2021, Mot("OM654", true, null, "MB 229.52, 229.61, 229.71 ou 229.72", null, "Aucune source sûre pour ce moteur. Lisez le carnet.", attention: LireMb), C(MbNormes, "MB 229.52, 229.61, 229.71 ou 229.72", DonneeFiche.Norme)),
        F("Mercedes", "Classe C (W206)", "C180 / C200", 2021, null, Mot("M254 / M264", false, null, "MB 229.71 ou 229.72", null, "Aucune source sûre pour ce moteur. Lisez le carnet.", attention: LireMb), C(MbNormes, "MB 229.71 ou 229.72", DonneeFiche.Norme)),
        F("Mercedes", "Classe C (W206)", "C200d / C220d", 2021, null, Mot("OM654", true, null, "MB 229.52, 229.61, 229.71 ou 229.72", null, "Aucune source sûre pour ce moteur. Lisez le carnet.", attention: LireMb), C(MbNormes, "MB 229.52, 229.61, 229.71 ou 229.72", DonneeFiche.Norme)),

        // Renault et Dacia
        F("Dacia", "Logan / Sandero I", "1.4 / 1.6 8V", 2005, 2012, K7m, C(Sandero, "3,3 L")),
        F("Dacia", "Logan / Sandero I", "1.2 16V 75", 2008, 2012, D4fx, C(Sandero, "4 L"), W(Mavidange, "3,4 L")),
        F("Dacia", "Logan / Sandero I", "1.6 16V 105", 2006, 2012, K4m, C(Sandero, "4,8 L")),
        F("Dacia", "Logan / Sandero I", "1.5 dCi 70/85", 2005, 2012, K9k with { Litres = 4.1m, NoteLitres = "Le même moteur prend 4,5 L dans le Duster." + Jauge }, C(Sandero, "4,1 L")),
        F("Dacia", "Duster I", "1.5 dCi 85/110", 2010, 2017, K9k with { Attention = "Filtre MISFAT : Z642 ou Z692 selon le moteur. " + K9k.Attention }, C(Duster, "4,5 L")),
        F("Dacia", "Duster I", "1.6 16V 105", 2010, 2017, K4m, C(Duster, "4,8 L")),
        F("Dacia", "Duster I", "2.0 16V", 2010, 2017, Mot("F4R", false, null, null, 5.4m, attention: "Viscosité et norme : lisez le carnet."), C(Duster, "5,4 L")),
        F("Dacia", "Duster II", "1.5 Blue dCi 95/115", 2018, null, Mot("K9K Blue dCi", true, "5W-30", "RN17", null, "Les sources vont de 4,5 à 5,9 L. Lisez le carnet, versez 4 L et complétez à la jauge.", "L213", "Cartouche"), Mm(Micra, "4,8 L (1.5 dCi)"), Mm(Qashqai, "5,7 L (1.5 dCi)")),
        F("Dacia", "Lodgy", "1.6 8V 85", 2012, 2017, K7m, C(Lodgy, "3,3 L")),
        F("Dacia", "Lodgy", "1.2 TCe 115", 2012, 2018, H5f, C(Lodgy, "4,6 L")),
        F("Dacia", "Dokker", "1.6 8V 85", 2012, 2017, K7m, Mm(Lodgy, "3,3 L")),
        F("Dacia", "Dokker", "1.2 TCe 115", 2013, 2018, H5f, Mm(Lodgy, "4,6 L")),
        F("Renault", "Clio III", "1.2 16V 75", 2005, 2012, D4fx, Mm(Sandero, "4 L"), Mm(Clio, "4 L"), W(Mavidange, "3,4 L")),
        F("Renault", "Clio III", "1.5 dCi 70/85", 2005, 2012, K9k with { Norme = null, Litres = 4.1m, NoteLitres = "Les notices donnent de 4,1 à 4,6 L selon la voiture." + Jauge, Attention = "Norme : lisez le carnet." }, Mm(Sandero, "4,1 L"), Mm(Clio, "4,6 L")),
        F("Renault", "Symbol II", "1.2 16V 75", 2008, 2013, D4fx, Mm(Sandero, "4 L"), Mm(Clio, "4 L"), W(Mavidange, "3,4 L")),
        F("Renault", "Mégane III", "1.5 dCi 90/110", 2008, 2016, K9k, LK9k),
        F("Renault", "Mégane IV", "1.5 dCi 90/110", 2016, 2018, K9k, LK9k),
        F("Renault", "Mégane IV", "1.3 TCe 115/140", 2018, null, Mot("H5Ht 1.3 TCe", false, null, null, null, "La notice Nissan du même moteur donne 5,4 L, d'autres sites 4,5 ou 5,5 L. Lisez le carnet, versez 4 L et complétez à la jauge.", "L145", "Cartouche", "Viscosité et norme : lisez le carnet."), Mm(Qashqai, "5,4 L (1.3 DIG-T)")),
        F("Renault", "Captur I", "1.5 dCi 90/110", 2013, 2019, K9k, LK9k),
        F("Renault", "Kangoo II", "1.5 dCi 75/90", 2008, 2021, K9k, LK9k),

        // Peugeot, Citroën, Opel
        F("Peugeot", "206 / 206+", "1.4 HDi 70", 2001, 2012, Dv4, Mm(P207, "3,75 L")),
        F("Peugeot", "207", "1.4 HDi 70", 2006, 2012, Dv4, C(P207, "3,75 L")),
        F("Peugeot", "207", "1.6 HDi 90/110", 2006, 2012, Dv6x with { Litres = 3.25m, NoteLitres = "3,75 L pour le même moteur dans la 208." + Jauge }, C(P207, "3,25 L"), Mm(P208Lib, "3,75 L")),
        F("Peugeot", "208 I", "1.0 VTi / PureTech 68", 2012, 2019, Eb0, C(P208, "3,31 L")),
        F("Peugeot", "208 I", "1.4 HDi 68", 2012, 2015, Dv4, C(new("Notice Peugeot 208, page 208", Lib + "683649/Peugeot-208.html?page=208"), "3,75 L")),
        F("Peugeot", "208 I", "1.6 HDi / e-HDi 92/115", 2012, 2015, Dv6x, C(P208Lib, "3,75 L"), C(P208, "3,83 L")),
        F("Peugeot", "301", "1.2 VTi / PureTech 72/82", 2012, 2020, Eb2x, LEb2),
        F("Peugeot", "308 II", "1.2 PureTech 110/130", 2013, 2021, Eb2x with { Litres = 3.25m, NoteLitres = "La notice donne 3,25 ou 3,5 L selon la version." + Jauge }, C(P308, "3,25 ou 3,5 L")),
        F("Peugeot", "308 II", "1.6 HDi / BlueHDi", 2013, 2018, Dv6Blue, C(P308, "3,75 L")),
        F("Peugeot", "2008 I", "1.6 HDi / BlueHDi", 2013, 2018, Dv6x with { Attention = "Huile B71 2290 pour le HDi, B71 2312 en 0W-30 pour le BlueHDi : vérifiez au carnet." }, LDv6),
        F("Peugeot", "3008 II", "1.5 BlueHDi 130", 2018, null, Dv5x, LDv5),
        F("Peugeot", "508 I", "2.0 HDi", 2011, 2018, Mot("DW10", true, null, null, 5m, "La notice donne 5 ou 5,25 L selon la version." + Jauge, attention: "Viscosité et norme : lisez le carnet."), C(P508, "5 ou 5,25 L")),
        F("Peugeot", "Expert / Citroën Jumpy", "1.5 BlueHDi", 2018, null, Dv5x with { Litres = 5.75m, NoteLitres = "Ce carter est plus grand que celui des voitures." + Jauge }, C(PExpert, "5,75 L"), Mm(Dv5Norme, "FPW9.55535/03", DonneeFiche.Norme)),
        F("Peugeot", "Boxer / Citroën Jumper", "2.2 HDi", 2006, 2016, Mot("2.2 HDi P22", true, null, null, 6.2m, attention: "Viscosité et norme : lisez le carnet."), C(PBoxer, "6,2 L")),
        F("Citroën", "C3 II", "1.4 HDi 68/70", 2009, 2015, Dv4, Mm(P207, "3,75 L")),
        F("Citroën", "C3 III", "1.2 PureTech 82/110", 2016, 2024, Eb2x, LEb2),
        F("Citroën", "C-Elysée", "1.2 VTi / PureTech", 2012, 2020, Eb2x, LEb2),
        F("Citroën", "C-Elysée", "1.6 HDi 92", 2012, 2015, Dv6x, LDv6),
        F("Opel", "Corsa D", "1.3 CDTI", 2006, 2014, Mjt13 with { Norme = "GM dexos2", Attention = "Viscosité : lisez le carnet." }, C(CorsaD10, "3,2 L"), C(CorsaD10, "GM dexos2", DonneeFiche.Norme)),
        F("Opel", "Corsa F", "1.2 75/100", 2019, null, Eb2x with { Litres = 3.5m, NoteLitres = null }, C(CorsaF, "3,5 L")),
        F("Opel", "Corsa F", "1.5 diesel 102", 2019, null, Dv5x with { Litres = 4m, NoteLitres = null }, C(CorsaF, "4 L"), C(Dv5Norme, "FPW9.55535/03", DonneeFiche.Norme)),
        F("Opel", "Crossland X", "1.5 diesel", 2018, null, Dv5x with { Litres = 3.75m, NoteLitres = null }, C(Crossland, "3,75 L"), C(Dv5Norme, "FPW9.55535/03", DonneeFiche.Norme)),

        // Hyundai et Kia
        F("Hyundai", "i10 II", "1.2", 2013, 2019, Mpi12H with { Litres = 3.6m }, C(I10Lib, "3,6 L"), C(I10Ia, "3,6 L"), C(I10Ia, "A5, 5W-30", DonneeFiche.Norme)),
        F("Hyundai", "Grand i10 / i10 III", "1.2", 2019, null, Mot("Kappa 1.2 MPI", false, null, null, 3.4m, attention: "Viscosité et norme : lisez le carnet."), Mm(I20Bc3, "3,4 L")),
        F("Hyundai", "i20 II", "1.2", 2014, 2020, Mpi12H with { Viscosite = null, FiltreHuile = "Z452", TypeFiltre = "Visse", Attention = "Viscosité : lisez le carnet." }, C(I20Gb, "3,5 L"), C(I20Gb, "A5/B5", DonneeFiche.Norme)),
        F("Hyundai", "i20 II", "1.4", 2014, 2020, Mpi14H, Mm(I20Bc3, "3,5 L"), C(I20Gb, "A5/B5", DonneeFiche.Norme)),
        F("Hyundai", "i20 III / Bayon", "1.2", 2020, null, Mot("Kappa 1.2 MPI", false, null, null, 3.4m, attention: "Viscosité et norme : lisez le carnet."), C(I20Bc3, "3,4 L")),
        F("Hyundai", "Accent", "1.4", 2011, 2018, Mpi14H with { FiltreHuile = "Z461", TypeFiltre = "Visse" }, Mm(I20Bc3, "3,5 L")),
        F("Hyundai", "i30 II", "1.6 CRDi", 2012, 2017, CrdiU2, C(I30Gd, "5,3 L"), C(I30Gd, C23, DonneeFiche.Norme)),
        F("Hyundai", "Kona", "1.0 T-GDi", 2017, 2023, Tgdi10, C(KonaOs, "3,6 L")),
        F("Hyundai", "Creta", "1.5 MPI", 2019, null, Mot("Smartstream 1.5 MPI", false, null, null, 3.8m, attention: "Viscosité et norme : lisez le carnet."), C(HyuSite, "3,8 L (Creta SU2i)")),
        F("Hyundai", "Creta", "1.5 CRDi", 2019, null, Mot("U-II 1.5 CRDi", true, null, null, 4.8m, attention: "Viscosité et norme : lisez le carnet."), C(HyuSite, "4,8 L (Creta SU2i)")),
        F("Hyundai", "Elantra (CN7)", "1.6", 2020, null, Mot("Smartstream 1.6", false, null, null, 3.8m, attention: "Viscosité et norme : lisez le carnet."), C(HyuSite, "3,8 L (Elantra CN7)")),
        F("Hyundai", "Tucson III (TL)", "1.6 GDi", 2015, 2020, Gdi16 with { Norme = C23 }, C(TucsonTl, "3,6 L"), C(TucsonTl, C23, DonneeFiche.Norme)),
        F("Hyundai", "Tucson III (TL)", "1.6 T-GDi", 2015, 2020, Mot("Gamma 1.6 T-GDi", false, "5W-30", C23, 4.5m), C(TucsonTl, "4,5 L"), C(TucsonTl, C23, DonneeFiche.Norme)),
        F("Hyundai", "Tucson III (TL)", "1.6 CRDi", 2018, 2020, CrdiSm with { FiltreHuile = "L221", TypeFiltre = "Cartouche" }, C(TucsonTl, "4,4 L"), C(TucsonTl, "C5, C2 ou C3, 0W-20", DonneeFiche.Norme)),
        F("Hyundai", "Tucson III (TL)", "1.7 CRDi", 2015, 2018, CrdiU2, Mm(I40, "5,3 L"), Mm(I40, C23, DonneeFiche.Norme)),
        F("Hyundai", "Tucson / Santa Fe", "2.0 CRDi", 2012, 2020, Crdi20, C(TucsonTl, "6,3 ou 7,6 L"), C(SantaFe, "6,5 L"), C(TucsonTl, C23, DonneeFiche.Norme)),
        F("Kia", "Picanto III (JA)", "1.2 MPI", 2017, null, Mpi12H, C(PicantoJa, "3,5 L"), C(PicantoJa, "ACEA A5/B5 ou API, 5W-30 (Tunisie)", DonneeFiche.Norme)),
        F("Kia", "Rio IV", "1.2", 2017, null, Mot("Kappa 1.25 MPI", false, null, null, 3.5m, attention: "Viscosité et norme : lisez le carnet."), C(RioYb, "3,5 L")),
        F("Kia", "Rio IV", "1.0 T-GDi", 2017, null, Tgdi10, Mm(CeedCd, "3,6 L")),
        F("Kia", "Stonic", "1.2", 2017, null, Mot("Kappa 1.25 MPI", false, null, null, 3.5m, attention: "Viscosité et norme : lisez le carnet."), Mm(RioYb, "3,5 L")),
        F("Kia", "Stonic", "1.0 T-GDi", 2017, null, Tgdi10, Mm(CeedCd, "3,6 L"), Mm(KonaOs, "3,6 L")),
        F("Kia", "Ceed II (JD)", "1.6 CRDi", 2012, 2018, CrdiU2 with { Viscosite = "0W-30", Norme = "ACEA C2" }, C(CeedJd, "5,3 L"), C(CeedJd, "C2, 0W-30", DonneeFiche.Norme)),
        F("Kia", "Ceed III (CD)", "1.6 CRDi", 2018, null, CrdiSm, C(CeedCd, "4,4 L"), C(CeedCd, "C5, C2 ou C3, 0W-20", DonneeFiche.Norme)),
        F("Kia", "Sportage III", "1.6 GDi", 2010, 2015, Gdi16 with { FiltreHuile = "Z461", TypeFiltre = "Visse" }, Mm(CeedJd, "3,6 L"), Mm(CeedJd, "A5, 5W-30", DonneeFiche.Norme)),
        F("Kia", "Sportage III / IV", "1.7 CRDi", 2010, 2018, CrdiU2, Mm(Optima, "5,3 L"), Mm(Optima, C23, DonneeFiche.Norme)),
        F("Kia", "Sportage IV", "2.0 CRDi", 2015, 2021, Crdi20 with { Litres = 7.6m, NoteLitres = "La notice donne 7,6 L ; d'autres voitures avec ce moteur prennent 6,5 L. Commencez par 6,5 L et complétez à la jauge." }, C(SportageQl, "7,6 L"), C(SportageQl, C23, DonneeFiche.Norme)),
        F("Kia", "Sportage V", "1.6 T-GDi", 2021, null, Mot("Smartstream G1.6 T-GDi", false, "0W-20", "API SN PLUS / SP ou ILSAC GF-6", 4.8m), C(SportageNq5, "4,8 L"), C(SportageNq5, "API SN PLUS / SP, 0W-20", DonneeFiche.Norme)),

        // Fiat, Suzuki, Toyota, Nissan, MG, Ford, Isuzu
        F("Fiat", "Fiorino", "1.3 Multijet Euro 6", 2016, null, Mjt13 with { Litres = 3.9m, NoteLitres = null }, C(Fiorino, "3,9 L")),
        F("Fiat", "Doblo II", "1.3 Multijet", 2010, 2018, Mjt13 with { NoteLitres = "La notice donne 3,2 ou 3,9 L selon la version. Commencez par 3,2 L et complétez à la jauge." }, Mm(ComboD, "3,2 ou 3,9 L")),
        F("Fiat", "Doblo II", "1.6 Multijet", 2010, 2021, Mot("1.6 Multijet", true, null, null, 4.9m, attention: "Viscosité et norme : lisez le carnet."), Mm(ComboD, "4,9 L")),
        F("Fiat", "Tipo", "1.3 Multijet 95", 2015, 2020, Mjt13 with { Litres = 3.9m, NoteLitres = null }, C(Tipo, "3,9 L")),
        F("Fiat", "Tipo", "1.4 95", 2015, 2020, Mot("1.4 FIRE", false, null, null, 3m, "La notice donne 2,95 L." + Jauge, attention: "Viscosité et norme : lisez le carnet."), C(Tipo, "2,95 L"), Mm(ComboD, "3 L")),
        F("Fiat", "Tipo", "1.6 Multijet 120", 2015, 2020, Mot("1.6 Multijet", true, null, null, 4.8m, attention: "Viscosité et norme : lisez le carnet."), C(Tipo, "4,8 L"), Mm(ComboD, "4,9 L")),
        F("Suzuki", "Celerio", "1.0", 2014, 2021, Mot("K10B", false, null, null, 2.9m, attention: "Filtre MISFAT : Z255 ou Z707 selon la version. Viscosité et norme : lisez le carnet."), C(Celerio, "2,9 L")),
        F("Suzuki", "Swift", "1.2 Dualjet", 2017, 2023, Mot("K12C", false, null, null, 3.3m, null, "Z707", "Visse", "Viscosité et norme : lisez le carnet."), C(Swift17, "3,3 L")),
        F("Suzuki", "Baleno", "1.2", 2016, 2022, Mot("K12C", false, null, null, 3.1m, attention: "Viscosité et norme : lisez le carnet."), C(Baleno, "3,1 L")),
        F("Suzuki", "Jimny", "1.3", 1998, 2018, Mot("M13A", false, null, null, 4m, attention: "Viscosité et norme : lisez le carnet."), C(Jimny16, "4 L")),
        F("Suzuki", "Jimny", "1.5", 2018, null, Mot("K15B", false, null, null, 3.6m, attention: "Viscosité et norme : lisez le carnet."), C(Jimny19, "3,6 L")),
        F("Suzuki", "Vitara", "1.6", 2015, 2019, Mot("M16A", false, null, null, 3.9m, attention: "Viscosité et norme : lisez le carnet."), C(Vitara16, "3,9 L")),
        F("Toyota", "Yaris III", "1.0", 2011, 2020, Mot("1KR-FE", false, null, null, 3.1m, attention: "Viscosité et norme : lisez le carnet."), C(Yaris, "3,1 L")),
        F("Toyota", "Yaris III", "1.33", 2011, 2017, Mot("1NR-FE", false, null, null, 3.4m, attention: "Viscosité et norme : lisez le carnet."), C(Yaris, "3,4 L")),
        F("Toyota", "Yaris / Corolla", "1.4 D-4D", 2005, 2017, Mot("1ND-TV", true, "0W-30", "ACEA C2", 3.9m), Mm(VersoS, "3,9 L"), Mm(VersoS, "C2, 0W-30", DonneeFiche.Norme)),
        F("Toyota", "Corolla", "1.6", 2013, 2018, Mot("1ZR-FE", false, null, null, 4.2m, attention: "Viscosité et norme : lisez le carnet."), C(Corolla, "4,2 L")),
        F("Toyota", "Auris / Corolla hybride", "1.8 hybride", 2012, 2022, Mot("2ZR-FXE", false, null, null, 4.2m, attention: "Viscosité et norme : lisez le carnet. Hybride : voiture coupée, clé loin de la voiture, le moteur peut démarrer seul."), C(AurisH, "4,2 L (Auris)")),
        F("Nissan", "Micra V", "1.5 dCi 90", 2017, 2019, Mot("K9K", true, "5W-30", "ACEA C3 ou C4", 4.8m), C(Micra, "4,8 L")),
        F("Nissan", "Juke II", "1.0 DIG-T", 2019, null, Mot("HR10DDT", false, "5W-30", "ACEA C3", 4.1m), C(Juke, "4,1 L"), C(Juke, "C3, 5W-30", DonneeFiche.Norme)),
        F("Nissan", "Qashqai II", "1.5 dCi 115", 2018, 2021, Mot("K9K", true, "5W-30", "ACEA C3", 5.7m), C(Qashqai, "5,7 L"), C(Qashqai, "C3, 5W-30", DonneeFiche.Norme)),
        F("Nissan", "Qashqai II", "1.3 DIG-T", 2018, 2021, Mot("HR13DDT", false, "5W-30", "ACEA C3", 5.4m), C(Qashqai, "5,4 L"), C(Qashqai, "C3, 5W-30", DonneeFiche.Norme)),
        F("MG", "ZS", "1.5", 2017, 2024, Mot("15S4C", false, null, null, 4.1m, attention: "5W-30 A5/B5 ou 0W-20 C5 selon l'année : lisez le carnet."), C(MgZs17, "4,1 L")),
        F("MG", "ZS", "1.0 Turbo", 2017, 2022, Mot("G10DT", false, null, null, 4m, attention: "5W-30 C3 ou 0W-20 C5 selon l'année : lisez le carnet."), C(MgZs17, "4 L")),
        F("MG", "MG3", "1.5", 2013, 2018, Mot("15S4U", false, "5W-20", "ACEA A1/B1", 4.5m), C(Mg3, "4,5 L"), C(Mg3, "A1/B1, 5W-20", DonneeFiche.Norme)),
        F("MG", "HS", "1.5 Turbo", 2018, 2024, Mot("15E4E", false, "0W-20", "ACEA C5", 4m), C(MgHs, "4 L"), C(MgHs, "C5, 0W-20", DonneeFiche.Norme)),
        F("Ford", "Fiesta VI", "1.25 / 1.4", 2008, 2017, Mot("Duratec 16V", false, null, null, 4.1m, attention: "5W-20 ou 5W-30 selon l'année : lisez la norme Ford dans le carnet."), Mm(FordDoc, "4,1 L")),
        F("Ford", "Fiesta VII", "1.1", 2017, 2023, Mot("1.1 Ti-VCT", false, "5W-20", "Ford WSS-M2C948-B", 4.1m), Mm(Ford20, "4,1 L"), Mm(Ford20, "WSS-M2C948-B, 5W-20", DonneeFiche.Norme)),
        F("Ford", "Ranger", "2.2 TDCi", 2011, 2019, Mot("2.2 TDCi Duratorq", true, "5W-30", "Ford WSS-M2C913-D", null, "Les notices Ford donnent 6,2, 7,3 ou 8,6 L selon la voiture. Lisez le carnet, versez 6 L et complétez à la jauge.", "L129", "Cartouche"), Mm(FordDoc, "6,2, 7,3 ou 8,6 L"), Mm(FordDoc, "WSS-M2C913-D, 5W-30", DonneeFiche.Norme)),
        F("Isuzu", "D-Max", "2.5 D", 2007, 2017, Mot("4JK1", true, null, null, null, "Les sites donnent de 5,4 à 5,9 L, aucune notice lisible. Lisez le carnet, versez 5 L et complétez à la jauge.", attention: "Filtre MISFAT : Z274, Z244 ou Z141 selon l'année. Viscosité et norme : lisez le carnet.")),
    ];

    private static readonly Lue[] SourcesKappa = [Mm(I10Ia, "3 L"), Mm(I10Ia, "A5, 5W-30", DonneeFiche.Norme)];

    internal static readonly Correction[] Corrections =
    [
        new("Dacia", "Dokker", "1.5 dCi 75/90", 4.5m, null, LK9k),
        new("Dacia", "Dokker", "1.5 Blue dCi 95", null, Ancienne("Dacia", "Dokker", "1.5 Blue dCi 95"), [Mm(Micra, "4,8 L (1.5 dCi)"), Mm(Qashqai, "5,7 L (1.5 dCi)"), W(AutoDoc, "4,5 à 5,9 L")]),
        new("Dacia", "Lodgy", "1.5 dCi 107", 4.5m, null, [C(Lodgy, "4,5 L")]),
        new("Dacia", "Sandero II", "1.0 SCe 73", null, Ancienne("Dacia", "Sandero II", "1.0 SCe 73"), [W(Mavidange, "3 ou 3,8 L")]),
        new("Renault", "Clio IV", "1.5 dCi 75/90", 4.5m, "4,6 L dans une notice Clio dont la génération n'est pas précisée." + Jauge, [.. LK9k, Mm(Clio, "4,6 L")]),
        new("Renault", "Clio IV", "1.2 16V 75", 4m, "Un site non officiel donne 3,4 L. Commencez par 3,5 L et complétez à la jauge.", [Mm(Sandero, "4 L"), Mm(Clio, "4 L"), W(Mavidange, "3,4 L")]),
        new("Renault", "Clio IV", "0.9 TCe 75/90", null, Ancienne("Renault", "Clio IV", "0.9 TCe 75/90"), [W(new("aidetechniqueauto.fr et autres sites", null), "3,2 ou 4,1 L")]),
        new("Renault", "Clio V", "1.0 SCe 65", null, Ancienne("Renault", "Clio V", "1.0 SCe 65"), [W(Mavidange, "3 ou 3,8 L")]),
        new("Renault", "Clio V", "1.0 TCe 90/100", null, Ancienne("Renault", "Clio V", "1.0 TCe 90/100"), [Mm(Juke, "4,1 L (1.0 DIG-T, moteur proche)"), W(new("aidetechniqueauto.fr", null), "3,1 ou 4,1 L")]),
        new("Renault", "Kangoo III", "1.5 Blue dCi 95", null, Ancienne("Renault", "Kangoo III", "1.5 Blue dCi 95"), [Mm(Micra, "4,8 L (1.5 dCi)"), Mm(Qashqai, "5,7 L (1.5 dCi)"), W(AutoDoc, "4,5 à 5,9 L")]),
        new("Peugeot", "Partner B9", "1.6 HDi 75/90", 3.75m, null, LDv6),
        new("Peugeot", "Partner B9", "1.6 BlueHDi 75/100", 3.75m, null, [Mm(P308, "3,75 L"), Mm(Grandland, "3,75 L")]),
        new("Peugeot", "Partner / Rifter K9", "1.5 BlueHDi", null, Dv5x.NoteLitres, LDv5),
        new("Peugeot", "208 I", "1.2 VTi / PureTech 82", 3.3m, "La notice donne 3,31 ou 3,56 L selon la version." + Jauge, [C(P208, "3,31 ou 3,56 L")]),
        new("Peugeot", "208 II", "1.2 PureTech 100", 3.5m, null, [Mm(CorsaF, "3,5 L"), Mm(P308, "3,25 ou 3,5 L")]),
        new("Peugeot", "301", "1.6 HDi 92", 3.75m, null, LDv6),
        new("Citroën", "Berlingo (ancien, M59)", "1.9 D", 4.75m, "Un seul site trouvé, pas de notice officielle. Commencez par 4,25 L et complétez à la jauge.", [W(Bymycar, "4,75 L")]),
        new("Citroën", "Berlingo B9", "1.6 HDi 75/90", 3.75m, null, LDv6),
        new("Citroën", "Berlingo B9", "1.6 BlueHDi 75/100", 3.75m, null, [Mm(P308, "3,75 L"), Mm(Grandland, "3,75 L")]),
        new("Citroën", "Berlingo K9", "1.5 BlueHDi", null, Dv5x.NoteLitres, LDv5),
        new("Citroën", "C-Elysée", "1.6 BlueHDi 100", 3.75m, null, [Mm(P308, "3,75 L"), Mm(Grandland, "3,75 L")]),
        new("Volkswagen", "Caddy III", "1.6 TDI 102", 4.3m, null, LTdi189),
        new("Volkswagen", "Caddy IV", "2.0 TDI", 4.6m, "5,5 L sur certains codes moteur." + Jauge, LTdi288),
        new("Volkswagen", "Caddy V", "2.0 TDI", null, Ancienne("Volkswagen", "Caddy V", "2.0 TDI"), [W(AutoDoc, "4,5 L")]),
        new("Volkswagen", "Golf 7", "1.6 / 2.0 TDI", 4.6m, "5,5 L sur certains codes moteur du 2.0 TDI." + Jauge, [.. LTdi288, W(CarGolf, "4,6 à 4,7 L, 5,5 L sur certains")]),
        new("Volkswagen", "Polo VI", "1.0 TSI 95", 4m, "Un seul site trouvé, pas de notice officielle. Commencez par 3,5 L et complétez à la jauge.", [W(CarPolo, "4 L")]),
        new("Hyundai", "i10 II", "1.0", 3m, null, [C(I10Lib, "3 L"), C(I10Ia, "3 L"), C(I10Ia, "A5, 5W-30", DonneeFiche.Norme)]),
        new("Hyundai", "Grand i10 / i10 III", "1.0", 3.1m, null, [C(I10Ac3, "3,1 L"), C(I10Ac3, "API SN PLUS / SP, 0W-20 en Europe", DonneeFiche.Norme)]),
        new("Kia", "Picanto II (TA)", "1.0", 3m, null, SourcesKappa),
        new("Kia", "Picanto III (JA)", "1.0 MPI", 2.9m, "La notice donne 3 L en 2022, 2,9 L pour la plus récente." + Jauge, [C(PicantoJa, "3 L"), C(PicantoJa, "ACEA A5/B5 ou API, 5W-30 (Tunisie)", DonneeFiche.Norme)]),
    ];

    private static string? Ancienne(string marque, string modele, string moteur) => Trouver(marque, modele, moteur).M.NoteLitres;
    private static V Trouver(string marque, string modele, string moteur) => Voitures.Single(v => (v.Marque, v.Modele, v.Moteur) == (marque, modele, moteur));

    /// <summary>La meilleure source de la quantité ; null sans quantité.</summary>
    internal static NiveauSource? Niveau(decimal? litres, Lue[] lues) => litres is null ? null : lues.Where(l => l.Donnee == DonneeFiche.Litres).Min(l => l.Niveau);

    public static string Insertion()
    {
        // Toute quantité déjà en base est « non officielle » tant qu'on n'a pas lu de notice pour elle.
        var sql = new StringBuilder("""
            UPDATE "FichesMoteur" SET "Valeurs_NiveauLitres" = 'NonOfficiel' WHERE "Valeurs_Litres" IS NOT NULL;
            UPDATE "Vidanges" SET "Valeurs_NiveauLitres" = 'NonOfficiel' WHERE "Valeurs_Litres" IS NOT NULL;

            """);
        foreach (var c in Corrections)
        {
            // Une fiche vérifiée ou dont le garage a changé la quantité garde sa valeur : elle reçoit seulement les sources.
            var avant = Trouver(c.Marque, c.Modele, c.Moteur).M.Litres;
            sql.AppendLine($"""
                UPDATE "FichesMoteur" SET "Valeurs_Litres" = {N(c.Litres)}, "Valeurs_NoteLitres" = {T(c.Note)}, "Valeurs_NiveauLitres" = {T(Niveau(c.Litres, c.Lues)?.ToString())}
                WHERE {Cle(c.Marque, c.Modele, c.Moteur)} AND "VerifieeLe" IS NULL AND "Valeurs_Litres" IS NOT DISTINCT FROM {N(avant)};
                """);
            Sources(sql, c.Marque, c.Modele, c.Moteur, c.Lues);
        }
        foreach (var (v, lues) in Nouvelles)
        {
            // Le garage a pu créer cette fiche lui-même : elle n'est pas doublée.
            sql.AppendLine($"DO $fiche$ BEGIN IF NOT EXISTS (SELECT 1 FROM \"FichesMoteur\" WHERE {Cle(v.Marque, v.Modele, v.Moteur)}) THEN");
            sql.AppendLine(InsertionFiche(v));
            sql.AppendLine($"UPDATE \"FichesMoteur\" SET \"Valeurs_NiveauLitres\" = {T(Niveau(v.M.Litres, lues)?.ToString())} WHERE {Cle(v.Marque, v.Modele, v.Moteur)};");
            Sources(sql, v.Marque, v.Modele, v.Moteur, lues);
            sql.AppendLine("END IF; END $fiche$;");
        }
        // Le contrôle par un collègue devient facultatif : la consigne de départ ne parle plus d'un collègue, sauf si l'admin l'a réécrite.
        sql.AppendLine("""
            UPDATE "EtapesTravail" SET "Consigne" = 'Ne démarrez pas encore : le contrôle sous la voiture et à la jauge passe d''abord.'
            WHERE "Consigne" = 'Ne démarrez pas : votre collègue regarde d''abord sous la voiture et à la jauge, puis il démarre.';
            """);
        return sql.ToString();
    }

    private static string Cle(string marque, string modele, string moteur) => $"\"Marque\" = {T(marque)} AND \"Modele\" = {T(modele)} AND \"Moteur\" = {T(moteur)}";

    private static void Sources(StringBuilder sql, string marque, string modele, string moteur, Lue[] lues)
    {
        foreach (var l in lues)
            sql.AppendLine($"""
                INSERT INTO "SourcesFiches" ("FicheMoteurId", "Donnee", "Valeur", "Nom", "Lien", "Niveau")
                SELECT "Id", {T(l.Donnee.ToString())}, {T(l.Valeur)}, {T(l.Doc.Nom)}, {T(l.Doc.Lien)}, {T(l.Niveau.ToString())} FROM "FichesMoteur" WHERE {Cle(marque, modele, moteur)};
                """);
    }
}
