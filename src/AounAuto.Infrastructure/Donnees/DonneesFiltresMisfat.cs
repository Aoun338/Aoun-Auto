using System.Text;
using AounAuto.Domain.Vidanges;
using static AounAuto.Infrastructure.Donnees.DonneesVidange;

namespace AounAuto.Infrastructure.Donnees;

/// <summary>
/// Filtres lus dans le catalogue officiel MISFAT (1er janvier 2027), appliqués une seule fois par la migration FiltresMisfat.
/// Une case déjà remplie ou une fiche vérifiée garde sa valeur. Voiture absente du catalogue = case vide, sauf si MISFAT cite le même moteur ailleurs.
/// </summary>
internal static partial class DonneesFichesSourcees
{
    private const string Catalogue = "https://misfat.com.tn/catalogue/";

    /// <summary>Page d'une voiture dans le catalogue MISFAT.</summary>
    private sealed record PageMisfat(string Voiture, int SousModele, int Vehicule)
    {
        public Doc Doc => new($"Catalogue MISFAT, {Voiture}", $"{Catalogue}index.php?cat=1-2-3-4&sousmodele={SousModele}&vehicule={Vehicule}");
    }

    private sealed record FiltresMisfat(string Marque, string Modele, string Moteur, string? Huile, string? Type, (PageMisfat Page, string Lu)[] PagesHuile)
    {
        /// <summary>La page parle du même moteur, dans une autre voiture.</summary>
        public bool MemeMoteur { get; init; }
        public Lue[] Autres { get; init; } = [];
        public string? Air { get; init; }
        public string? Habitacle { get; init; }
        public string? Carburant { get; init; }
        public string? Note { get; init; }
        public PageMisfat? Page { get; init; }
        public PageMisfat? PageHabitacle { get; init; }
    }

    private static Lue Oem(string reference, string origine) =>
        new(DonneeFiche.FiltreHuile, $"{reference} (pièce d'origine {origine})", new("Catalogue MISFAT, correspondances", $"{Catalogue}correspondance.php?search={origine.Replace("-", "")}"), NiveauSource.MemeMoteur);

    private static Lue Vendeur(string valeur, string nom, string lien) => new(DonneeFiche.FiltreHuile, valeur, new(nom, lien), NiveauSource.NonOfficiel);

    private static readonly Lue[]
        FiltreR = [Oem("L136", "26320-2F100"), Vendeur("26320-2F100 (Tucson, Santa Fe et Sportage 2.0 CRDi)", "filtron.eu, filtre OE 674/6", "https://filtron.eu/en/catalog/search-results/product.html/oe674/6_filtron.html")],
        FiltreUii = [Vendeur("même filtre que l'i30 1.6 CRDi", "filtron.eu, filtre OE 674/5", "https://filtron.eu/en/catalog/search-results/product.html/oe674/5_filtron.html")],
        FiltreKappa = [Oem("Z452", "26300-02503"), Vendeur("26300-02503 (Picanto III 1.0)", "auto-doc.fr, filtre Blue Print ADG02109", "https://www.auto-doc.fr/blue-print/2882678")],
        FiltreStonic = [Vendeur("Z452 (Stonic 1.0 T-GDi)", "Oscaro, Stonic 1.0 T-GDi", "https://www.oscaro.com/filtre-a-huile-kia-stonic-1-0-t-gdi-12v-gpf-isg-100-cv-7-60887-0-gt")],
        FiltreD16 = [Oem("L221", "26320-2U000")],
        FiltreK12c = [Oem("Z707", "16510-84M00")],
        FiltreK9k636 = [new(DonneeFiche.FiltreHuile, "Z692 (110 ch)", new PageMisfat("Qashqai 1.5 dCi 110 (K9K636)", 2185, 76616).Doc, NiveauSource.MemeMoteur)];

    private static readonly FiltresMisfat[] RelevesMisfat =
    [
        new("Volkswagen", "Golf 5", "1.4 16V 75/80", "Z282A", "Visse", [(new("Golf 1.4 80 (BUD, CGG)", 3198, 108831), "Z282A"), (new("Golf 1.4 75 (BCA)", 3198, 108827), "Z282A")]) { Air = "P342 (80 ch) ou P423 (75 ch)", Habitacle = "HB166 (HB166C avec clim)", Carburant = "E100 (avant 10/2005) ou E100/4", Page = new("Golf 1.4 75 et 80", 3198, 108827), PageHabitacle = new("Golf 5", 3198, 108805) },
        new("Volkswagen", "Golf 5", "1.4 TSI 122/140", "L115, ou Z140 (122 ch dès 06/2008)", "Inconnu", [(new("Golf 1.4 TSI 140 (BLG)", 3198, 108807), "L115"), (new("Golf 1.4 TSI 122 (CAXA)", 3198, 108811), "L115 (06/2007 à 05/2008), Z140 (06/2008 à 05/2010)")]) { Air = "R433B (122 ch) ou P419 (140 ch)", Habitacle = "HB166 (HB166C avec clim)", Carburant = "E103", Note = "L115 est un filtre en papier sous couvercle, Z140 un filtre vissé : regardez le moteur avant de sortir le filtre.", Page = new("Golf 1.4 TSI 122 (CAXA)", 3198, 108811), PageHabitacle = new("Golf 5", 3198, 108805) },
        new("Volkswagen", "Golf 5", "1.6 102", "Z291", "Visse", [(new("Golf 1.6 102 (BSE, BSF)", 3198, 108839), "Z291")]) { Air = "R433B", Habitacle = "HB166 (HB166C avec clim)", Carburant = "E100 (avant 10/2005) ou E100/4", Page = new("Golf 1.6 102 (BSE, BSF)", 3198, 108839), PageHabitacle = new("Golf 5", 3198, 108805) },
        new("Volkswagen", "Golf 5", "2.0 TDI 140", null, null, [(new("Golf 2.0 TDI 140 (BKD, AZV)", 3198, 108878), "L105")]) { Air = "P419", Habitacle = "HB166 (HB166C avec clim)", Carburant = "F107 ou F119 selon le châssis", Page = new("Golf 2.0 TDI 140 (BKD, AZV)", 3198, 108878), PageHabitacle = new("Golf 5", 3198, 108805) },
        new("Volkswagen", "Golf 5", "1.9 TDI 90/105", null, null, []) { Habitacle = "HB166 (HB166C avec clim)", PageHabitacle = new("Golf 5", 3198, 108805) },
        new("Volkswagen", "Golf 6", "1.2 TSI 85/105", "Z340", "Visse", [(new("Golf 1.2 TSI (CBZA)", 3199, 108918), "Z340")]) { Air = "R433B", Habitacle = "HB166 (HB166C avec clim)", Carburant = "E103", Page = new("Golf 1.2 TSI (CBZA)", 3199, 108918), PageHabitacle = new("Golf 6", 3199, 108916) },
        new("Volkswagen", "Golf 6", "1.4 80", "Z282A", "Visse", [(new("Golf 1.4 80 (CGGA)", 3199, 108949), "Z282A")]) { Air = "P342", Habitacle = "HB166 (HB166C avec clim)", Carburant = "E100/4", Page = new("Golf 1.4 80 (CGGA)", 3199, 108949), PageHabitacle = new("Golf 6", 3199, 108916) },
        new("Volkswagen", "Golf 6", "1.4 TSI 122/160", "Z140 (avant 07/2010) ou Z340", "Visse", [(new("Golf 1.4 TSI 122 (CAXA)", 3199, 108934), "Z140 (10/2008 à 06/2010), Z340 (dès 07/2010)")]) { Air = "R433B (122 ch)", Habitacle = "HB166 (HB166C avec clim)", Carburant = "E103", Page = new("Golf 1.4 TSI 122 (CAXA)", 3199, 108934), PageHabitacle = new("Golf 6", 3199, 108916) },
        new("Volkswagen", "Golf 6", "2.0 TDI 110/140", null, null, [(new("Golf 2.0 TDI 140 (CFFB)", 3199, 108998), "L120")]) { Air = "P419", Habitacle = "HB166 (HB166C avec clim)", Carburant = "F119", Page = new("Golf 2.0 TDI 140 (CFFB)", 3199, 108998), PageHabitacle = new("Golf 6", 3199, 108916) },
        new("Volkswagen", "Golf 6", "1.6 102", null, null, []) { Habitacle = "HB166 (HB166C avec clim)", PageHabitacle = new("Golf 6", 3199, 108916) },
        new("Volkswagen", "Golf 6", "1.6 TDI 90/105", null, null, []) { Habitacle = "HB166 (HB166C avec clim)", PageHabitacle = new("Golf 6", 3199, 108916) },
        new("Volkswagen", "Golf 7", "1.0 TSI 85/110/115", "Z646", "Visse", [(new("Golf 1.0 TSI 110 (CHZC)", 3200, 109037), "Z646")]) { Air = "P827", Habitacle = "HB252", Page = new("Golf 1.0 TSI 110 (CHZC)", 3200, 109037), PageHabitacle = new("Golf 7", 3200, 109029) },
        new("Volkswagen", "Golf 7", "1.4 TSI 122/125/150", "Z646", "Visse", [(new("Golf 1.4 TSI 125 (CZCA)", 3200, 109058), "Z646")]) { Air = "P255", Habitacle = "HB252", Page = new("Golf 1.4 TSI 125 (CZCA)", 3200, 109058), PageHabitacle = new("Golf 7", 3200, 109029) },
        new("Volkswagen", "Golf 7", "1.5 TSI 130/150", "Z646", "Visse", [(new("Golf 1.5 TSI 130 (DACA)", 3200, 109069), "Z646")]) { Air = "P733", Habitacle = "HB252", Page = new("Golf 1.5 TSI 130 (DACA)", 3200, 109069), PageHabitacle = new("Golf 7", 3200, 109029) },
        new("Volkswagen", "Golf 7", "GTI 2.0 TSI 220/230", "L128", "Cartouche", [(new("Golf 2.0 GTI 220 (CHHB)", 3200, 109120), "L128")]) { Air = "P536", Habitacle = "HB252", Page = new("Golf 2.0 GTI 220 (CHHB)", 3200, 109120), PageHabitacle = new("Golf 7", 3200, 109029) },
        new("Volkswagen", "Golf 7", "1.6 / 2.0 TDI", null, null, [(new("Golf 1.6 TDI 110 (CRKB)", 3200, 109087), "L137")]) { Air = "P536 (1.6)", Habitacle = "HB252", Carburant = "F138 (capteur d'eau), F134 ou F166 sans (1.6)", Page = new("Golf 1.6 TDI 110 (CRKB)", 3200, 109087), PageHabitacle = new("Golf 7", 3200, 109029) },
        new("Volkswagen", "Golf 7", "1.2 TSI 85/105/110", null, null, []) { Habitacle = "HB252", PageHabitacle = new("Golf 7", 3200, 109029) },
        new("Volkswagen", "Polo IV", "1.2 55/65", "L100", "Cartouche", [(new("Polo 1.2 60 (BBM)", 3230, 110476), "L100")]) { Air = "P132", Habitacle = "HB151 (dès 04/2005)", Carburant = "E100/4", Page = new("Polo 1.2 60 (BBM)", 3230, 110476), PageHabitacle = new("Polo IV", 3230, 110474) },
        new("Volkswagen", "Polo IV", "1.4 16V 75/80", "Z282A", "Visse", [(new("Polo 1.4 80 (BUD)", 3230, 110490), "Z282A")]) { Air = "P342 (80 ch, dès 05/2006)", Habitacle = "HB151 (dès 04/2005)", Carburant = "E100/4", Page = new("Polo 1.4 80 (BUD)", 3230, 110490), PageHabitacle = new("Polo IV", 3230, 110474) },
        new("Volkswagen", "Polo IV", "1.4 TDI 70/80", "L105", "Cartouche", [(new("Polo 1.4 TDI 69 (BNM)", 3230, 110482), "L105")]) { Air = "P133", Habitacle = "HB151", Carburant = "M518", Page = new("Polo 1.4 TDI 69 (BNM)", 3230, 110482), PageHabitacle = new("Polo IV", 3230, 110474) },
        new("Volkswagen", "Polo V", "1.0 MPI 60/75", "Z646", "Visse", [(new("Polo 1.0 60 (CHYA)", 3232, 110519), "Z646")]) { Air = "P700", Habitacle = "HB266", Carburant = "E103", Page = new("Polo 1.0 60 (CHYA)", 3232, 110519), PageHabitacle = new("Polo V", 3232, 110517) },
        new("Volkswagen", "Polo V", "1.2 60/70", "L100", "Cartouche", [(new("Polo 1.2 60 (CGPB)", 3232, 110553), "L100")]) { Air = "P132", Habitacle = "HB151 (avant 06/2010) ou HB266", Carburant = "E100/4", Page = new("Polo 1.2 60 (CGPB)", 3232, 110553), PageHabitacle = new("Polo V", 3232, 110517) },
        new("Volkswagen", "Polo V", "1.2 TSI 90/105", "Z340", "Visse", [(new("Polo 1.2 TSI 90 (CBZC)", 3232, 110540), "Z340")]) { Air = "R464", Habitacle = "HB151 (avant 06/2010) ou HB266", Carburant = "E103 ou E100/4", Page = new("Polo 1.2 TSI 90 (CBZC)", 3232, 110540), PageHabitacle = new("Polo V", 3232, 110517) },
        new("Volkswagen", "Polo V", "1.4 85", "Z282A", "Visse", [(new("Polo 1.4 85 (CGGB)", 3232, 110578), "Z282A")]) { Air = "P342", Habitacle = "HB151 (avant 06/2010) ou HB266", Carburant = "E100/4", Page = new("Polo 1.4 85 (CGGB)", 3232, 110578), PageHabitacle = new("Polo V", 3232, 110517) },
        new("Volkswagen", "Polo V", "1.6 TDI 75/90/105", null, null, [(new("Polo 1.6 TDI 105 (CAYC)", 3232, 110601), "L120")]) { Air = "R464", Habitacle = "HB151 (avant 06/2010) ou HB266", Carburant = "M518 (sans purge) ou M680 (avec purge)", Page = new("Polo 1.6 TDI 105 (CAYC)", 3232, 110601), PageHabitacle = new("Polo V", 3232, 110517) },
        new("Volkswagen", "Polo V (après 2014)", "1.2 TSI 90/110", "Z646", "Visse", [(new("Polo 1.2 TSI 90 (CJZC)", 3232, 110544), "Z646")]) { Air = "P255", Habitacle = "HB266", Carburant = "E103", Page = new("Polo 1.2 TSI 90 (CJZC)", 3232, 110544), PageHabitacle = new("Polo V", 3232, 110517) },
        new("Volkswagen", "Polo VI", "1.0 MPI 65/75/80", "Z646", "Visse", [(new("Polo 1.0 60 (CHYA)", 3232, 110519), "Z646")]) { MemeMoteur = true },
        new("Volkswagen", "Polo VI", "1.6 MPI 90/110", "Z646", "Visse", [(new("Polo 1.6 110 (CWVA)", 3232, 110608), "Z646")]) { MemeMoteur = true },
        new("Volkswagen", "Jetta VI", "1.6 TDI 105", "L120", "Cartouche", [(new("Polo 1.6 TDI 105 (CAYC)", 3232, 110601), "L120")]) { MemeMoteur = true },
        new("Skoda", "Fabia II", "1.6 TDI 75/90/105", "L120", "Cartouche", [(new("Polo 1.6 TDI 105 (CAYC)", 3232, 110601), "L120")]) { MemeMoteur = true },
        new("Skoda", "Yeti", "2.0 TDI 110/140", "L120", "Cartouche", [(new("Golf 2.0 TDI 140 (CFFB)", 3199, 108998), "L120")]) { MemeMoteur = true },
        new("Skoda", "Fabia II", "1.2 60/70", "L100", "Cartouche", [(new("Polo 1.2 60 (CGPB)", 3232, 110553), "L100")]) { MemeMoteur = true },
        new("Skoda", "Fabia II", "1.4 86", "Z282A", "Visse", [(new("Polo 1.4 85 (CGGB)", 3232, 110578), "Z282A")]) { MemeMoteur = true },
        new("Skoda", "Octavia III", "1.2 / 1.4 TSI", "Z646", "Visse", [(new("Golf 1.4 TSI 125 (CZCA)", 3200, 109058), "Z646")]) { MemeMoteur = true },
        new("Audi", "A3 (8V)", "1.2 / 1.4 TFSI", "Z646", "Visse", [(new("Golf 1.4 TSI 125 (CZCA)", 3200, 109058), "Z646")]) { MemeMoteur = true },
        new("Seat", "Leon III", "1.4 TSI 122/140", "Z646", "Visse", [(new("Golf 1.4 TSI 125 (CZCA)", 3200, 109058), "Z646")]) { MemeMoteur = true },
        new("Seat", "Ibiza IV", "1.2 60/70", "L100", "Cartouche", [(new("Polo 1.2 60 (CGPB)", 3232, 110553), "L100")]) { MemeMoteur = true },
        new("Seat", "Ibiza IV", "1.2 TSI 105", "Z340", "Visse", [(new("Polo 1.2 TSI 90 (CBZC)", 3232, 110540), "Z340")]) { MemeMoteur = true },
        new("Peugeot", "208 I", "1.0 VTi / PureTech 68", "Z439", "Visse", [(new("208 1.0 VTi (EB0)", 2330, 81177), "Z439")]) { Air = "P476", Habitacle = "HB181 (HB181C avec clim auto)", Carburant = "E710", Page = new("208 1.0 VTi (EB0)", 2330, 81177), PageHabitacle = new("208", 2330, 81175) },
        new("Peugeot", "208 I", "1.2 VTi / PureTech 82", null, null, [(new("208 1.2 VTi (EB2)", 2330, 81184), "Z439")]) { Air = "P476", Habitacle = "HB181 (HB181C avec clim auto)", Carburant = "E710", Page = new("208 1.2 VTi (EB2)", 2330, 81184), PageHabitacle = new("208", 2330, 81175) },
        new("Peugeot", "208 I", "1.4 HDi 68", "L104", "Cartouche", [(new("208 1.4 HDi (DV4C)", 2330, 81187), "L104 ou L104B")]) { Air = "P520A", Habitacle = "HB181 (HB181C avec clim auto)", Carburant = "M631", Page = new("208 1.4 HDi (DV4C)", 2330, 81187), PageHabitacle = new("208", 2330, 81175) },
        new("Peugeot", "208 I", "1.6 HDi / e-HDi 92/115", "L104", "Cartouche", [(new("208 1.6 HDi 92 (DV6DTED)", 2330, 81219), "L104 ou L104B")]) { Air = "P520A (92 ch)", Habitacle = "HB181 (HB181C avec clim auto)", Carburant = "M631 (92 ch)", Page = new("208 1.6 HDi 92 (DV6DTED)", 2330, 81219), PageHabitacle = new("208", 2330, 81175) },
        new("Peugeot", "207", "1.4 HDi 70", "L104", "Cartouche", [(new("208 1.4 HDi (DV4C)", 2330, 81187), "L104")]) { MemeMoteur = true, Habitacle = "HB181 (HB181C avec clim auto)", PageHabitacle = new("207", 2329, 81093) },
        new("Peugeot", "207", "1.6 HDi 90/110", "L104", "Cartouche", [(new("208 1.6 HDi 92 (DV6DTED)", 2330, 81219), "L104")]) { MemeMoteur = true, Habitacle = "HB181 (HB181C avec clim auto)", PageHabitacle = new("207", 2329, 81093) },
        new("Peugeot", "206 / 206+", "1.4 HDi 70", "L104", "Cartouche", [(new("208 1.4 HDi (DV4C)", 2330, 81187), "L104")]) { MemeMoteur = true },
        new("Citroën", "C3 II", "1.4 HDi 68/70", "L104", "Cartouche", [(new("208 1.4 HDi (DV4C)", 2330, 81187), "L104")]) { MemeMoteur = true },
        new("Citroën", "C-Elysée", "1.6 HDi 92", "L104", "Cartouche", [(new("208 1.6 HDi 92 (DV6DTED)", 2330, 81219), "L104")]) { MemeMoteur = true },
        new("Peugeot", "2008 I", "1.6 HDi / BlueHDi", "L104 (HDi) ou L157 (BlueHDi)", "Cartouche", [(new("208 1.6 HDi 92 (DV6DTED)", 2330, 81219), "L104"), (new("508 1.6 BlueHDi 120 (DV6FC)", 2352, 82257), "L157")]) { MemeMoteur = true },
        new("Peugeot", "308 II", "1.6 HDi / BlueHDi", "L104 (HDi) ou L157 (BlueHDi)", "Cartouche", [(new("208 1.6 HDi 92 (DV6DTED)", 2330, 81219), "L104"), (new("508 1.6 BlueHDi 120 (DV6FC)", 2352, 82257), "L157")]) { MemeMoteur = true },
        new("Citroën", "C3 III", "1.2 PureTech 82/110", "Z439", "Visse", [(new("208 1.2 VTi (EB2)", 2330, 81184), "Z439"), (new("208 1.2 PureTech 110 (EB2DT)", 2330, 81180), "Z439")]) { MemeMoteur = true },
        new("Citroën", "C-Elysée", "1.2 VTi / PureTech", "Z439", "Visse", [(new("208 1.2 VTi (EB2)", 2330, 81184), "Z439"), (new("208 1.2 PureTech 110 (EB2DT)", 2330, 81180), "Z439")]) { MemeMoteur = true },
        new("Opel", "Corsa F", "1.2 75/100", "Z439", "Visse", [(new("208 1.2 VTi (EB2)", 2330, 81184), "Z439"), (new("208 1.2 PureTech 110 (EB2DT)", 2330, 81180), "Z439")]) { MemeMoteur = true },
        new("Peugeot", "301", "1.2 VTi / PureTech 72/82", "Z439", "Visse", [(new("208 1.2 VTi (EB2)", 2330, 81184), "Z439"), (new("208 1.2 PureTech 110 (EB2DT)", 2330, 81180), "Z439")]) { MemeMoteur = true },
        new("Peugeot", "308 II", "1.2 PureTech 110/130", "Z439", "Visse", [(new("208 1.2 VTi (EB2)", 2330, 81184), "Z439"), (new("208 1.2 PureTech 110 (EB2DT)", 2330, 81180), "Z439")]) { MemeMoteur = true },
        new("Opel", "Corsa F", "1.5 diesel 102", "L199", "Cartouche", [(new("208 1.5 BlueHDi 102 (DV5RD)", 2330, 81195), "L199")]) { MemeMoteur = true },
        new("Opel", "Crossland X", "1.5 diesel", "L199", "Cartouche", [(new("208 1.5 BlueHDi 102 (DV5RD)", 2330, 81195), "L199")]) { MemeMoteur = true },
        new("Peugeot", "3008 II", "1.5 BlueHDi 130", "L199", "Cartouche", [(new("208 1.5 BlueHDi 102 (DV5RD)", 2330, 81195), "L199")]) { MemeMoteur = true },
        new("Peugeot", "Expert / Citroën Jumpy", "1.5 BlueHDi", "L199", "Cartouche", [(new("208 1.5 BlueHDi 102 (DV5RD)", 2330, 81195), "L199")]) { MemeMoteur = true },
        new("Peugeot", "508 I", "2.0 HDi", "L108", "Cartouche", [(new("508 2.0 HDi 163 (DW10CTED4)", 2352, 82298), "L108"), (new("508 2.0 BlueHDi 136 (DW10FD)", 2352, 82286), "Z439 (BlueHDi)")]) { Air = "P322", Habitacle = "HB232C", Carburant = "F128", Note = "Le 2.0 BlueHDi prend un autre filtre, vissé : MISFAT Z439, et F142 pour le gazole.", Page = new("508 2.0 HDi 163 (DW10CTED4)", 2352, 82298), PageHabitacle = new("508", 2352, 82252) },
        new("Peugeot", "Boxer / Citroën Jumper", "2.2 HDi", "L141 (sous couvercle) ou Z644 (vissé, dès 06/2014)", "Inconnu", [(new("Boxer 2.2 HDi 120 (22DT)", 2361, 82619), "L141 (immergé, dès 04/2006), Z644 (vissé, dès 06/2014)")]) { Air = "R449", Carburant = "F116", Page = new("Boxer 2.2 HDi 120 (22DT)", 2361, 82619) },
        new("Renault", "Clio III", "1.2 16V 75", "Z424A", "Visse", [(new("Clio 1.2 16V 75 (D4F 740)", 2420, 83985), "Z424A")]) { Air = "P441", Habitacle = "HB170", Carburant = "E710", Page = new("Clio 1.2 16V 75 (D4F 740)", 2420, 83985), PageHabitacle = new("Clio III", 2420, 83980) },
        new("Renault", "Clio III", "1.5 dCi 70/85", "Z691 (avant 09/2007) ou Z692", "Visse", [(new("Clio 1.5 dCi 86 (K9K766)", 2420, 84007), "Z691 (06/2005 à 08/2007), Z692 (dès 09/2007)")]) { Air = "P448", Habitacle = "HB170", Carburant = "F120 (F120A avec capteur d'eau)", Page = new("Clio 1.5 dCi 86 (K9K766)", 2420, 84007), PageHabitacle = new("Clio III", 2420, 83980) },
        new("Renault", "Symbol II", "1.2 16V 75", "Z424A", "Visse", [(new("Clio 1.2 16V 75 (D4F 740)", 2420, 83985), "Z424A")]) { MemeMoteur = true },
        new("Renault", "Captur I", "1.5 dCi 90/110", "Z642 (90 ch) ou Z692 (110 ch)", "Visse", [(new("Captur 1.5 dCi 90 (K9K608)", 2417, 83773), "Z642")]) { Autres = FiltreK9k636, Air = "P528 (90 ch)", Habitacle = "HB254", Carburant = "F140 (90 ch)", Page = new("Captur 1.5 dCi 90 (K9K608)", 2417, 83773), PageHabitacle = new("Captur", 2417, 83759) },
        new("Renault", "Kangoo II", "1.5 dCi 75/90", "Z692, ou Z642 (moteur K9K608, dès 2013)", "Visse", [(new("Kangoo 1.5 dCi 86 (K9K800)", 2434, 84458), "Z692 (dès 02/2008)"), (new("Kangoo 1.5 dCi 90 (K9K608)", 2434, 84464), "Z642 (dès 01/2013)")]) { Air = "P543", Habitacle = "HB231", Carburant = "M311 (dès 05/2009) ou F140 (K9K608)", Page = new("Kangoo 1.5 dCi 86 (K9K800)", 2434, 84458), PageHabitacle = new("Kangoo II", 2434, 84436) },
        new("Renault", "Mégane III", "1.5 dCi 90/110", null, null, []) { Habitacle = "HB285", Note = "Filtre à huile MISFAT : Z692 ou Z642 selon le moteur K9K, comparez avec l'ancien.", PageHabitacle = new("Mégane III", 2448, 85082) },
        new("Renault", "Mégane IV", "1.5 dCi 90/110", null, null, []) { Note = "Filtre à huile MISFAT : Z692 ou Z642 selon le moteur K9K, comparez avec l'ancien." },
        new("Dacia", "Logan / Sandero I", "1.2 16V 75", "Z424A", "Visse", [(new("Logan 1.2 16V (D4F 732)", 571, 19240), "Z424A")]) { Air = "P441", Habitacle = "HB101 (avant 09/2008) ou HB170", Carburant = "E710", Page = new("Logan 1.2 16V (D4F 732)", 571, 19240), PageHabitacle = new("Logan I", 571, 19238) },
        new("Dacia", "Logan / Sandero I", "1.4 / 1.6 8V", "Z691", "Visse", [(new("Logan 1.6 (K7M800)", 571, 19283), "Z691")]) { Air = "RM819 (05/2010 à 10/2011) ou P523A (après)", Habitacle = "HB101 (avant 09/2008) ou HB170", Carburant = "E710", Page = new("Logan 1.6 (K7M800)", 571, 19283), PageHabitacle = new("Logan I", 571, 19238) },
        new("Dacia", "Logan / Sandero I", "1.5 dCi 70/85", "Z691 (avant 09/2007) ou Z692", "Visse", [(new("Logan 1.5 dCi 86 (K9K796)", 571, 19269), "Z691 (01/2007 à 08/2007), Z692 (dès 09/2007)")]) { Air = "P417", Habitacle = "HB101 (avant 09/2008) ou HB170", Carburant = "M588 ou M503 (Mahle), M294 (Delphi)", Page = new("Logan 1.5 dCi 86 (K9K796)", 571, 19269), PageHabitacle = new("Logan I", 571, 19238) },
        new("Dacia", "Logan / Sandero I", "1.6 16V 105", "Z691", "Visse", [(new("Logan 1.6 16V (K4M690)", 571, 19294), "Z691")]) { Air = "P412", Habitacle = "HB101 (avant 09/2008) ou HB170", Carburant = "E710", Page = new("Logan 1.6 16V (K4M690)", 571, 19294), PageHabitacle = new("Logan I", 571, 19238) },
        new("Dacia", "Dokker", "1.2 TCe 115", "L145", "Cartouche", [(new("Dokker 1.2 TCe (H5F402)", 568, 19142), "L145")]) { Air = "P528", Page = new("Dokker 1.2 TCe (H5F402)", 568, 19142) },
        new("Dacia", "Dokker", "1.6 8V 85", "Z418", "Visse", [(new("Dokker 1.6 (K7M812)", 568, 19155), "Z418")]) { Air = "P523A", Page = new("Dokker 1.6 (K7M812)", 568, 19155) },
        new("Dacia", "Lodgy", "1.2 TCe 115", "L145", "Cartouche", [(new("Dokker 1.2 TCe (H5F402)", 568, 19142), "L145")]) { MemeMoteur = true, Habitacle = "HB284", PageHabitacle = new("Lodgy", 570, 19209) },
        new("Dacia", "Lodgy", "1.6 8V 85", "Z418", "Visse", [(new("Dokker 1.6 (K7M812)", 568, 19155), "Z418")]) { MemeMoteur = true, Habitacle = "HB284", PageHabitacle = new("Lodgy", 570, 19209) },
        new("Dacia", "Lodgy", "1.5 dCi 107", null, null, []) { Habitacle = "HB284", PageHabitacle = new("Lodgy", 570, 19209) },
        new("Dacia", "Duster I", "1.5 dCi 85/110", "Z692, ou Z642 avec Stop and Start", "Visse", [(new("Duster 1.5 dCi 109 (K9K898)", 569, 19185), "Z692 (sans Stop and Start), Z642 (avec)")]) { Air = "P528 (63 mm de haut) ou P585 (72 mm)", Habitacle = "HB170", Carburant = "M294 (Delphi) ou F140 (Mahle)", Page = new("Duster 1.5 dCi 109 (K9K898)", 569, 19185), PageHabitacle = new("Duster", 569, 19162) },
        new("Dacia", "Duster I", "1.6 16V 105", "Z691", "Visse", [(new("Duster 1.6 16V (K4M606)", 569, 19198), "Z691")]) { Air = "P412", Habitacle = "HB170", Page = new("Duster 1.6 16V (K4M606)", 569, 19198), PageHabitacle = new("Duster", 569, 19162) },
        new("Dacia", "Duster I", "2.0 16V", "Z691", "Visse", [(new("Duster 2.0 (F4R)", 569, 19205), "Z691")]) { Air = "P412 (avant 06/2015) ou P593A", Habitacle = "HB170", Carburant = "E710", Page = new("Duster 2.0 (F4R)", 569, 19205), PageHabitacle = new("Duster", 569, 19162) },
        new("Dacia", "Duster II", "1.5 Blue dCi 95/115", null, null, [(new("Qashqai 1.5 dCi 116 (K9K872)", 2185, 76620), "L213")]) { MemeMoteur = true },
        new("Dacia", "Sandero II", "1.0 SCe 73", null, null, []) { Habitacle = "HB254", PageHabitacle = new("Sandero II", 576, 19387) },
        new("Nissan", "Qashqai II", "1.3 DIG-T", "L145", "Cartouche", [(new("Qashqai 1.3 DIG-T 140 (HR13DDT)", 2185, 76610), "L145")]) { Air = "P696A", Habitacle = "HB303", Page = new("Qashqai 1.3 DIG-T 140 (HR13DDT)", 2185, 76610), PageHabitacle = new("Qashqai II", 2185, 76605) },
        new("Nissan", "Qashqai II", "1.5 dCi 115", "L213", "Cartouche", [(new("Qashqai 1.5 dCi 116 (K9K872)", 2185, 76620), "L213")]) { Habitacle = "HB303", PageHabitacle = new("Qashqai II", 2185, 76605) },
        new("BMW", "Série 3 (E46)", "316i / 318i", "L028", "Cartouche", [(new("318i 143 (N42B20)", 315, 8154), "L028")]) { Air = "R145", Habitacle = "HB191", Carburant = "E847", Page = new("318i 143 (N42B20)", 315, 8154), PageHabitacle = new("Série 3 E46", 315, 8122) },
        new("BMW", "Série 3 (E46)", "318d / 320d", "L001 (avant 09/2001) ou L021", "Cartouche", [(new("320d 136 (M47D20)", 315, 8165), "L001 (02/1998 à 08/2001)"), (new("320d 150 (M47N20)", 315, 8168), "L021 (dès 09/2001)")]) { Air = "R353", Habitacle = "HB191", Carburant = "F005 (avant 09/2001) ou M685", Page = new("320d 150 (M47N20)", 315, 8168), PageHabitacle = new("Série 3 E46", 315, 8122) },
        new("BMW", "Série 3 (E46)", "320i / 325i / 330i", "L004", "Cartouche", [(new("320i 170 (M54B22)", 315, 8175), "L004")]) { Air = "P991A (320i)", Habitacle = "HB191", Carburant = "E569 (avant 06/2001) ou E847 (320i)", Page = new("320i 170 (M54B22)", 315, 8175), PageHabitacle = new("Série 3 E46", 315, 8122) },
        new("BMW", "Série 3 (E46)", "330d", "L030 (avant 03/2003) ou L048", "Cartouche", [(new("330d 184 (M57D30)", 315, 8193), "L030 (01/1999 à 02/2003)"), (new("330d 204 (M57N)", 315, 8197), "L048 (dès 03/2003)")]) { Air = "R404", Habitacle = "HB191", Carburant = "M427 (avant 03/2003) ou M685", Page = new("330d 204 (M57N)", 315, 8197), PageHabitacle = new("Série 3 E46", 315, 8122) },
        new("BMW", "Série 3 (E90)", "316d / 318d / 320d", "L154 (N47D20A) ou L158 (N47D20C, dès 02/2010)", "Cartouche", [(new("320d 163 (N47D20A, N47D20C)", 316, 7766), "L154 (N47D20A, dès 09/2007), L158 (N47D20C, dès 02/2010)")]) { Air = "P521A", Habitacle = "HB316", Carburant = "E101 (avant 02/2010) ou M688", Note = "Le code du moteur (N47D20A ou N47D20C) décide du filtre à huile : lisez-le sur le moteur ou la carte grise.", Page = new("320d 163 (N47D20A, N47D20C)", 316, 7766), PageHabitacle = new("Série 3 E90", 316, 7719) },
        new("BMW", "Série 3 (E90)", "316i / 318i / 320i", "L028", "Cartouche", [(new("318i 143 (N43, N46)", 316, 7759), "L028")]) { Air = "R291 (318i, dès 09/2007)", Habitacle = "HB316", Page = new("318i 143 (N43, N46)", 316, 7759), PageHabitacle = new("Série 3 E90", 316, 7719) },
        new("BMW", "Série 3 (E90)", "325d / 330d", "L048 (M57) ou L183 (N57)", "Cartouche", [(new("325d 197 (M57)", 316, 7797), "L048"), (new("330d 245 (N57)", 316, 7814), "L183")]) { Air = "R404 (M57) ou P521A (N57)", Habitacle = "HB316", Carburant = "E101 (avant 02/2010) ou M688", Page = new("330d 245 (N57)", 316, 7814), PageHabitacle = new("Série 3 E90", 316, 7719) },
        new("BMW", "Série 3 (F30)", "316i / 318i", "L182 (318i B38, dès 2015)", "Cartouche", [(new("Série 4 418i (B38)", 317, 8333), "L182")]) { MemeMoteur = true, Note = "L182 est le filtre du moteur B38. Pour le moteur N13 (jusqu'en 2015), MISFAT : à comparer avec l'ancien." },
        new("BMW", "Série 3 (F30)", "320i / 328i", "L147", "Cartouche", [(new("Série 4 420i (N20)", 317, 8373), "L147")]) { MemeMoteur = true },
        new("BMW", "Série 3 (F30)", "330d", "L158", "Cartouche", [(new("Série 4 430d (N57)", 317, 8390), "L158")]) { MemeMoteur = true },
        new("BMW", "Série 3 (F30)", "330i", "L182", "Cartouche", [(new("Série 4 420i (B48)", 317, 8369), "L182")]) { MemeMoteur = true },
        new("BMW", "Série 3 (F30, après 2015)", "318d / 320d", "L182", "Cartouche", [(new("Série 4 420d (B47)", 317, 8354), "L182")]) { MemeMoteur = true },
        new("Mercedes", "Classe C (W203)", "C180 / C200 Kompressor", "L050", "Cartouche", [(new("C180 Kompressor (M271.946)", 1888, 70343), "L050")]) { Air = "R432", Habitacle = "HB164 (avec Thermotronic)", Carburant = "E841", Page = new("C180 Kompressor (M271.946)", 1888, 70343), PageHabitacle = new("Classe C W203", 1888, 70333) },
        new("Mercedes", "Classe C (W203)", "C200 CDI / C220 CDI", "L013", "Cartouche", [(new("C220 CDI (OM611)", 1888, 70366), "L013"), (new("C220 CDI (OM646)", 1888, 70369), "L013")]) { Air = "P405 (OM611) ou R434 (OM646)", Habitacle = "HB164 (avec Thermotronic)", Carburant = "M600 (OM611) ou M601 (OM646)", Page = new("C220 CDI (OM611)", 1888, 70366), PageHabitacle = new("Classe C W203", 1888, 70333) },
        new("Mercedes", "Classe C (W204)", "C180 / C200 Kompressor", "L050", "Cartouche", [(new("C200 Kompressor (M271.950)", 1889, 70457), "L050")]) { Air = "R432", Page = new("C200 Kompressor (M271.950)", 1889, 70457) },
        new("Mercedes", "Classe C (W204)", "C180 / C200 / C250 CGI", "L144", "Cartouche", [(new("C180 CGI (M271.820)", 1889, 70423), "L144")]) { Air = "P723", Page = new("C180 CGI (M271.820)", 1889, 70423) },
        new("Mercedes", "Classe C (W204)", "C180 / C200 / C220 / C250 CDI", "L013 (OM646) ou L159 (OM651)", "Cartouche", [(new("C220 CDI (OM646)", 1889, 70460), "L013"), (new("C220 CDI 170 (OM651)", 1889, 70472), "L159")]) { Air = "R148 (OM646) ou R1210 (OM651)", Carburant = "M601 (OM646), M654 ou M660 (OM651)", Page = new("C220 CDI 170 (OM651)", 1889, 70472) },
        new("Mercedes", "Classe C (W205)", "C180 1.6", null, null, []) { Habitacle = "HB255", PageHabitacle = new("Classe C W205", 1890, 70543) },
        new("Mercedes", "Classe C (W205)", "C180d / C200d 1.6", "L134", "Cartouche", [(new("C180 BlueTEC (OM626)", 1890, 70551), "L134")]) { Air = "P582A", Habitacle = "HB255", Page = new("C180 BlueTEC (OM626)", 1890, 70551), PageHabitacle = new("Classe C W205", 1890, 70543) },
        new("Mercedes", "Classe C (W205)", "C200 / C250 / C300", "L184", "Cartouche", [(new("C200 (M274.920)", 1890, 70556), "L184")]) { Air = "P335 (C200)", Habitacle = "HB255", Page = new("C200 (M274.920)", 1890, 70556), PageHabitacle = new("Classe C W205", 1890, 70543) },
        new("Mercedes", "Classe C (W205)", "C200d / C220d 2.1", "L159", "Cartouche", [(new("C220 BlueTEC (OM651)", 1890, 70570), "L159")]) { Air = "R575", Habitacle = "HB255", Carburant = "M660", Page = new("C220 BlueTEC (OM651)", 1890, 70570), PageHabitacle = new("Classe C W205", 1890, 70543) },
        new("Mercedes", "Classe C (W205, après 2018)", "C180 / C200 / C300", null, null, []) { Habitacle = "HB255", PageHabitacle = new("Classe C W205", 1890, 70543) },
        new("Mercedes", "Classe C (W205, après 2018)", "C200d / C220d 2.0", null, null, []) { Air = "P603", Habitacle = "HB255", Page = new("C220d (OM654)", 1890, 70576), PageHabitacle = new("Classe C W205", 1890, 70543) },
        new("Fiat", "Doblo II", "1.3 Multijet", "L061, ou L202 (Euro 6, dès 03/2016)", "Cartouche", [(new("Doblo 1.3 Multijet 90 (263A2000, Euro 5)", 882, 25172), "L061"), (new("Doblo 1.3 Multijet 95 (330A1000, Euro 6)", 882, 25176), "L202")]) { Air = "P606A", Carburant = "M656 (sans réchauffeur) ou F162 (avec)", Page = new("Doblo 1.3 Multijet 90 (263A2000, Euro 5)", 882, 25172) },
        new("Fiat", "Doblo II", "1.6 Multijet", "L061, ou L170 avec Stop and Start", "Cartouche", [(new("Doblo 1.6 Multijet 100 (263A3000)", 882, 25189), "L061 (sans Stop and Start), L170 (avec)")]) { Air = "P449", Carburant = "M656 (sans réchauffeur) ou F162 (avec)", Page = new("Doblo 1.6 Multijet 100 (263A3000)", 882, 25189) },
        new("Fiat", "Tipo", "1.6 Multijet 120", "L061, ou L170 avec Stop and Start", "Cartouche", [(new("Doblo 1.6 Multijet 100 (263A3000)", 882, 25189), "L061 (sans Stop and Start), L170 (avec)")]) { MemeMoteur = true },
        new("Fiat", "Tipo", "1.3 Multijet 95", "L202", "Cartouche", [(new("Doblo 1.3 Multijet 95 (330A1000, Euro 6)", 882, 25176), "L202")]) { MemeMoteur = true },
        new("Fiat", "Fiorino", "1.3 Multijet Euro 6", "L202", "Cartouche", [(new("Doblo 1.3 Multijet 95 (330A1000, Euro 6)", 882, 25176), "L202")]) { MemeMoteur = true },
        new("Fiat", "Tipo", "1.4 95", "Z438", "Visse", [(new("Doblo 1.4 95 (843A1000)", 882, 25179), "Z438 (remplace Z265A)")]) { MemeMoteur = true },
        new("Opel", "Corsa D", "1.3 CDTI", "L061", "Cartouche", [(new("Corsa D 1.3 CDTI 95 (A13DTE)", 2245, 78407), "L061")]) { Air = "P449 (95 ch, dès 06/2010)", Carburant = "M658 ou M652 selon le châssis (95 ch)", Page = new("Corsa D 1.3 CDTI 95 (A13DTE)", 2245, 78407) },
        new("Ford", "Fiesta VI", "1.25 / 1.4", "Z622", "Visse", [(new("Fiesta 1.25 82 (SNJA)", 965, 28274), "Z622")]) { Air = "P468 (1.25)", Page = new("Fiesta 1.25 82 (SNJA)", 965, 28274) },
        new("Hyundai", "i30 II", "1.6 CRDi", "L124", "Cartouche", [(new("i30 1.6 CRDi 128 (D4FB)", 1233, 34884), "L124")]) { Air = "P554", Habitacle = "HB223 ou HB296", Carburant = "M625", Page = new("i30 1.6 CRDi 128 (D4FB)", 1233, 34884), PageHabitacle = new("i30", 1233, 34873) },
        new("Kia", "Ceed II (JD)", "1.6 CRDi", "L124", "Cartouche", [(new("i30 1.6 CRDi 128 (D4FB)", 1233, 34884), "L124")]) { MemeMoteur = true, Autres = FiltreUii },
        new("Hyundai", "Tucson III (TL)", "1.7 CRDi", "L124", "Cartouche", [(new("i30 1.6 CRDi 128 (D4FB)", 1233, 34884), "L124")]) { MemeMoteur = true, Autres = FiltreUii },
        new("Kia", "Sportage III / IV", "1.7 CRDi", "L124", "Cartouche", [(new("i30 1.6 CRDi 128 (D4FB)", 1233, 34884), "L124")]) { MemeMoteur = true, Autres = FiltreUii },
        new("Hyundai", "Tucson / Santa Fe", "2.0 CRDi", "L136", "Cartouche", []) { MemeMoteur = true, Autres = FiltreR },
        new("Kia", "Sportage IV", "2.0 CRDi", "L136", "Cartouche", []) { MemeMoteur = true, Autres = FiltreR },
        new("Hyundai", "Tucson III (TL)", "1.6 GDi", "Z461", "Visse", [(new("Veloster 1.6 GDi (G4FD)", 1267, 35440), "Z461")]) { MemeMoteur = true },
        new("Hyundai", "Tucson III (TL)", "1.6 T-GDi", "Z461", "Visse", [(new("Veloster 1.6 T-GDi (G4FJ)", 1267, 35443), "Z461")]) { MemeMoteur = true },
        new("Hyundai", "i10 II", "1.2", "Z452", "Visse", [(new("Rio III 1.25 (G4LA)", 1517, 48693), "Z452")]) { MemeMoteur = true, Air = "P533", Page = new("i10 II 1.2 (G4LA)", 1230, 34786) },
        new("Hyundai", "Grand i10 / i10 III", "1.2", "Z452", "Visse", [(new("Rio III 1.25 (G4LA)", 1517, 48693), "Z452")]) { MemeMoteur = true },
        new("Hyundai", "i20 III / Bayon", "1.2", "Z452", "Visse", [(new("Rio III 1.25 (G4LA)", 1517, 48693), "Z452")]) { MemeMoteur = true },
        new("Kia", "Picanto III (JA)", "1.2 MPI", "Z452", "Visse", [(new("Rio III 1.25 (G4LA)", 1517, 48693), "Z452")]) { MemeMoteur = true },
        new("Kia", "Rio IV", "1.2", "Z452", "Visse", [(new("Rio III 1.25 (G4LA)", 1517, 48693), "Z452")]) { MemeMoteur = true },
        new("Kia", "Stonic", "1.2", "Z452", "Visse", [(new("Rio III 1.25 (G4LA)", 1517, 48693), "Z452")]) { MemeMoteur = true },
        new("Kia", "Picanto III (JA)", "1.0 MPI", "Z452", "Visse", []) { Autres = FiltreKappa },
        new("Kia", "Stonic", "1.0 T-GDi", "Z452", "Visse", []) { Autres = FiltreStonic },
        new("Kia", "Rio IV", "1.0 T-GDi", "Z452", "Visse", []) { Autres = FiltreStonic },
        new("Hyundai", "Kona", "1.0 T-GDi", "Z452", "Visse", []) { Autres = FiltreStonic },
        new("Kia", "Ceed III (CD)", "1.6 CRDi", "L221", "Cartouche", []) { MemeMoteur = true, Autres = FiltreD16 },
        new("Toyota", "Yaris III", "1.0", "Z263", "Visse", [(new("Yaris 1.0 (1KR-FE)", 3066, 104607), "Z263")]) { Air = "P175 (avant 07/2014) ou P542", Habitacle = "HB198", Page = new("Yaris 1.0 (1KR-FE)", 3066, 104607), PageHabitacle = new("Yaris III", 3066, 104605) },
        new("Toyota", "Yaris III", "1.33", "L133", "Cartouche", [(new("Yaris 1.33 (1NR-FE)", 3066, 104611), "L133")]) { Air = "P176", Habitacle = "HB198", Page = new("Yaris 1.33 (1NR-FE)", 3066, 104611), PageHabitacle = new("Yaris III", 3066, 104605) },
        new("Toyota", "Yaris / Corolla", "1.4 D-4D", "L127 (Yaris dès 07/2011)", "Cartouche", [(new("Yaris 1.4 D-4D (1ND-TV)", 3066, 104614), "L127 (dès 07/2011)")]) { Air = "P592 (Yaris dès 07/2011)", Carburant = "F159 (Yaris dès 07/2011)", Note = "Avant 2011, le filtre peut être différent : comparez avec l'ancien.", Page = new("Yaris 1.4 D-4D (1ND-TV)", 3066, 104614) },
        new("Toyota", "Corolla", "1.6", "L174", "Cartouche", [(new("Auris 1.6 (1ZR-FAE)", 2984, 103141), "L174")]) { MemeMoteur = true },
        new("Toyota", "Auris / Corolla hybride", "1.8 hybride", "L174", "Cartouche", [(new("Auris 1.8 hybride (2ZR-FXE)", 2984, 103147), "L174")]) { Air = "P478 (Auris)", Page = new("Auris 1.8 hybride (2ZR-FXE)", 2984, 103147) },
        new("Suzuki", "Jimny", "1.3", "Z651", "Visse", [(new("Jimny 1.3 (M13A)", 2897, 102061), "Z651")]) { Air = "P496 (dès 08/2005)", Carburant = "E149 (dès 08/2005)", Page = new("Jimny 1.3 (M13A)", 2897, 102061) },
        new("Suzuki", "Vitara", "1.6", "Z651", "Visse", [(new("Swift 1.6 (M16A)", 2907, 102228), "Z651")]) { MemeMoteur = true },
        new("Suzuki", "Baleno", "1.2", "Z707", "Visse", []) { Autres = FiltreK12c },
    ];

    public static string InsertionFiltresMisfat()
    {
        var sql = new StringBuilder();
        foreach (var f in RelevesMisfat)
        {
            var cle = Cle(f.Marque, f.Modele, f.Moteur);
            if (f.Huile is not null)
                // L'ancienne note disait « X ou Y selon le moteur » : la référence la remplace.
                sql.AppendLine($"""
                    UPDATE "FichesMoteur" SET "Valeurs_FiltreHuile" = {T(f.Huile)}, "Valeurs_TypeFiltre" = {T(f.Type)},
                        "Valeurs_Attention" = nullif(trim(regexp_replace("Valeurs_Attention", '(Filtre MISFAT : |La génération d''avant prend MISFAT )[^.]*\.', '')), '')
                    WHERE {cle} AND "VerifieeLe" IS NULL AND "Valeurs_FiltreHuile" IS NULL;
                    """);
            sql.AppendLine($"""
                UPDATE "FichesMoteur" SET "Valeurs_FiltreAir" = coalesce("Valeurs_FiltreAir", {T(f.Air)}),
                    "Valeurs_FiltreHabitacle" = coalesce("Valeurs_FiltreHabitacle", {T(f.Habitacle)}), "Valeurs_FiltreCarburant" = coalesce("Valeurs_FiltreCarburant", {T(f.Carburant)}),
                    "Valeurs_Attention" = nullif(concat_ws(' ', {T(f.Note)}, "Valeurs_Attention"), '')
                WHERE {cle} AND "VerifieeLe" IS NULL;
                """);
            var niveau = f.MemeMoteur ? NiveauSource.MemeMoteur : NiveauSource.Constructeur;
            List<Lue> lues = [.. f.PagesHuile.Select(p => new Lue(DonneeFiche.FiltreHuile, p.Lu, p.Page.Doc, niveau)), .. f.Autres];
            if (f.Page is { } page)
            {
                if (f.Air is not null) lues.Add(new(DonneeFiche.FiltreAir, f.Air, page.Doc, NiveauSource.Constructeur));
                if (f.Carburant is not null) lues.Add(new(DonneeFiche.FiltreCarburant, f.Carburant, page.Doc, NiveauSource.Constructeur));
            }
            if (f.Habitacle is not null && f.PageHabitacle is { } habitacle)
                lues.Add(new(DonneeFiche.FiltreHabitacle, f.Habitacle, habitacle.Doc, NiveauSource.Constructeur));
            Sources(sql, f.Marque, f.Modele, f.Moteur, [.. lues]);
        }
        // Les références en L sont des filtres en papier sous couvercle : le type manquait sur une fiche.
        sql.AppendLine("""UPDATE "FichesMoteur" SET "Valeurs_TypeFiltre" = 'Cartouche' WHERE "Valeurs_FiltreHuile" = 'L158' AND "Valeurs_TypeFiltre" = 'Inconnu' AND "VerifieeLe" IS NULL;""");
        return sql.ToString();
    }
}
