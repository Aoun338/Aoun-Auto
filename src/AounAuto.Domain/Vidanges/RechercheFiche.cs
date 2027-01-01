using System.Globalization;
using System.Text.RegularExpressions;
using AounAuto.Domain.Travail;

namespace AounAuto.Domain.Vidanges;

public enum EtatRecherche
{
    EnCours = 1,
    Trouvee = 2,
    /// <summary>Aucune valeur sûre : pas de fiche créée.</summary>
    RienTrouve = 3,
    Echec = 4,
}

/// <summary>La voiture dont le technicien ne trouve pas la fiche.</summary>
public sealed record VoitureRecherchee(string Marque, string Modele, string Moteur, TypeCarburant Carburant, int? Annee)
{
    public static VoitureRecherchee Creer(string? marque, string? modele, string? moteur, TypeCarburant? carburant, int? annee)
    {
        if (carburant is not { } c || !Enum.IsDefined(c))
            throw new ArgumentException("Choisissez essence ou diesel.");
        if (annee is < 1980 or > 2100)
            throw new ArgumentException("Vérifiez l'année.");
        return new(Textes.Obligatoire(marque, 60, "Indiquez la marque"), Textes.Obligatoire(modele, 80, "Indiquez le modèle"),
            Textes.Obligatoire(moteur, 80, "Indiquez le moteur (« 1.6 HDi 90 »)"), c, annee);
    }

    public string Nom => FicheMoteur.NomComplet(Marque, Modele, Moteur);
}

/// <summary>Une recherche automatique : qui l'a demandée, quand, et la fiche qu'elle a donnée. Chaque recherche coûte un peu d'argent.</summary>
public class RechercheFiche
{
    /// <summary>Au-delà, la recherche a été coupée (redémarrage du serveur).</summary>
    public static readonly TimeSpan DureeMaximum = TimeSpan.FromMinutes(5);

    public int Id { get; private set; }
    public string Marque { get; private set; } = "";
    public string Modele { get; private set; } = "";
    public string Moteur { get; private set; } = "";
    public TypeCarburant Carburant { get; private set; }
    public int? Annee { get; private set; }
    public DateTimeOffset Le { get; private set; }
    public string? Par { get; private set; }
    public EtatRecherche Etat { get; private set; } = EtatRecherche.EnCours;
    public int? FicheMoteurId { get; private set; }

    private RechercheFiche() { }

    public static RechercheFiche Demarrer(VoitureRecherchee v, string? par, DateTimeOffset le) => new()
    {
        Marque = v.Marque, Modele = v.Modele, Moteur = v.Moteur, Carburant = v.Carburant, Annee = v.Annee, Par = Textes.Nom(par), Le = le,
    };

    public VoitureRecherchee Voiture => new(Marque, Modele, Moteur, Carburant, Annee);

    public EtatRecherche EtatA(DateTimeOffset maintenant) =>
        Etat == EtatRecherche.EnCours && maintenant - Le > DureeMaximum ? EtatRecherche.Echec : Etat;

    public void Finir(FicheMoteur? fiche) => (Etat, FicheMoteurId) = (fiche is null ? EtatRecherche.RienTrouve : EtatRecherche.Trouvee, fiche?.Id);

    public void Echouer() => Etat = EtatRecherche.Echec;
}

/// <summary>Une valeur que l'IA a lue sur une page : <paramref name="MemeVoiture"/> = la page parle bien de ce modèle et de ce moteur.</summary>
public sealed record ReleveFiche(DonneeFiche Donnee, string Valeur, string Lien, bool MemeVoiture);

/// <summary>
/// Décide ce qui entre dans la fiche à partir de ce qui a été lu. L'IA lit, ces règles tranchent :
/// un document du constructeur passe avant tout ; sans lui, il faut deux sites d'accord ; un désaccord laisse la valeur vide.
/// </summary>
public static partial class AssemblageFiche
{
    /// <summary>Écart accepté entre deux documents du constructeur, puis entre deux autres sites (arrondis).</summary>
    public const decimal EcartOfficiel = 0.15m, EcartNonOfficiel = 0.3m;

    /// <summary>Sites des constructeurs, lus par le nom de domaine : ce n'est pas l'IA qui dit si une source est officielle.</summary>
    private static readonly string[] SitesConstructeurs =
    [
        "renault.com", "renault.fr", "dacia.com", "dacia.fr", "peugeot.com", "peugeot.fr", "citroen.com", "citroen.fr", "stellantis.com", "opel.com", "opel.fr", "vauxhall.co.uk",
        "fiat.com", "fiat.it", "fiat.fr", "volkswagen.com", "volkswagen.fr", "volkswagen.de", "volkswagen.co.uk", "vwgroup-datahub.com", "audi.com", "skoda-auto.com", "skoda.fr", "seat.com", "seat.fr",
        "bmw.com", "bmw.fr", "bmwgroup.com", "mercedes-benz.com", "mbusa.com", "hyundai.com", "kia.com", "toyota.com", "toyota-europe.com", "toyota.fr", "suzuki.com", "suzuki.nl", "suzuki.fr",
        "nissan.com", "nissan-europe.com", "nissan.fr", "ford.com", "ford.fr", "ford.co.uk", "isuzu.com", "isuzu.co.uk", "mitsubishi-motors.com", "honda.com", "mazda.com", "mgmotor.co.uk", "mg.co.uk",
        "chery.com", "cheryinternational.com", "mahindra.com",
    ];

    public static bool EstConstructeur(string lien) => Uri.TryCreate(lien, UriKind.Absolute, out var u)
        && SitesConstructeurs.Any(s => u.Host.Equals(s, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + s, StringComparison.OrdinalIgnoreCase));

    /// <summary>La fiche « à vérifier », ou null si rien d'utile n'a été lu.</summary>
    public static FicheMoteur? Assembler(VoitureRecherchee voiture, IEnumerable<ReleveFiche> releves)
    {
        var lus = releves.Where(r => !string.IsNullOrWhiteSpace(r.Valeur) && r.Valeur.Length <= 120 && r.Lien.Length <= 600
                && Uri.TryCreate(r.Lien, UriKind.Absolute, out var u) && u.Scheme is "https" or "http")
            // Un site qui répète la même valeur sur dix pages ne compte qu'une fois.
            .Select(r => new Lu(r.Donnee, r.Donnee == DonneeFiche.Litres ? null : Propre(r), r.Donnee == DonneeFiche.Litres ? Litres(r.Valeur) : null, r.Lien, new Uri(r.Lien).Host,
                !EstConstructeur(r.Lien) ? NiveauSource.NonOfficiel : r.MemeVoiture ? NiveauSource.Constructeur : NiveauSource.MemeMoteur))
            .Where(l => l.Texte is not null || l.Nombre is not null)
            .GroupBy(l => (l.Donnee, l.Site, l.Texte, l.Nombre)).Select(g => g.First()).ToList();
        if (lus.Count == 0)
            return null;

        var (litres, niveau, note) = ChoisirLitres(lus.Where(l => l.Donnee == DonneeFiche.Litres).ToList());
        string? Texte(DonneeFiche d, int sitesMinimum) => ChoisirTexte(lus.Where(l => l.Donnee == d).ToList(), sitesMinimum);
        var valeurs = ValeursVidange.Creer(Texte(DonneeFiche.Viscosite, 2), Texte(DonneeFiche.Norme, 2), litres, note, Texte(DonneeFiche.FiltreHuile, 1), null, null, null,
            TypeFiltreHuile.Inconnu, null, null, null, null, null, null,
            "Fiche préparée par la recherche automatique : comparez chaque valeur au carnet et à l'ancien filtre.", niveau);
        var fiche = FicheMoteur.Creer(voiture.Marque, voiture.Modele, voiture.Moteur, null, voiture.Carburant, voiture.Annee, voiture.Annee, valeurs, "Recherche automatique sur internet");
        fiche.RemplacerSources(lus.OrderBy(l => l.Donnee).ThenBy(l => l.Niveau).Take(40)
            .Select(l => SourceFiche.Creer(l.Donnee, l.Nombre is { } n ? $"{VidangePassage.Nombre(n)} L" : l.Texte, l.Site, l.Lien, l.Niveau)));
        return fiche;
    }

    private sealed record Lu(DonneeFiche Donnee, string? Texte, decimal? Nombre, string Lien, string Site, NiveauSource Niveau);

    private static (decimal?, NiveauSource?, string?) ChoisirLitres(List<Lu> lus)
    {
        foreach (var niveau in new[] { NiveauSource.Constructeur, NiveauSource.MemeMoteur })
        {
            var officiels = lus.Where(l => l.Niveau == niveau).Select(l => l.Nombre!.Value).ToList();
            if (officiels.Count == 0)
                continue;
            return officiels.Max() - officiels.Min() <= EcartOfficiel
                ? (officiels.Min(), niveau, null)
                : (null, null, Desaccord("Les documents du constructeur donnent", officiels));
        }
        if (lus.Count == 0)
            return (null, null, "Quantité introuvable : lisez le carnet et remplissez à la jauge.");
        var tous = lus.Select(l => l.Nombre!.Value).ToList();
        if (lus.Select(l => l.Site).Distinct().Count() < 2)
            return (null, null, $"Un seul site non officiel donne {VidangePassage.Nombre(tous[0])} L : pas assez sûr. Lisez le carnet et remplissez à la jauge.");
        // La plus petite : il est facile d'ajouter de l'huile, pas d'en enlever.
        return tous.Max() - tous.Min() <= EcartNonOfficiel
            ? (tous.Min(), NiveauSource.NonOfficiel, "Aucun document du constructeur trouvé : complétez à la jauge.")
            : (null, null, Desaccord("Les sites donnent", tous));
    }

    private static string Desaccord(string debut, List<decimal> valeurs) =>
        $"{debut} de {VidangePassage.Nombre(valeurs.Min())} à {VidangePassage.Nombre(valeurs.Max())} L. Lisez le carnet et remplissez à la jauge.";

    private static string? ChoisirTexte(List<Lu> lus, int sitesMinimum)
    {
        var officiels = lus.Where(l => l.Niveau != NiveauSource.NonOfficiel).ToList();
        var retenus = officiels.Count > 0 ? officiels : lus;
        if (retenus.Select(l => Cle(l.Texte!)).Distinct().Count() != 1)
            return null;
        return officiels.Count > 0 || retenus.Select(l => l.Site).Distinct().Count() >= sitesMinimum ? retenus[0].Texte : null;
    }

    private static string Cle(string texte) => Ponctuation().Replace(texte, "").ToUpperInvariant();

    private static string? Propre(ReleveFiche r)
    {
        var texte = r.Valeur.Trim();
        return r.Donnee switch
        {
            DonneeFiche.Viscosite => Viscosite().Match(texte) is { Success: true } m ? $"{m.Groups[1].Value}W-{m.Groups[2].Value}" : null,
            DonneeFiche.FiltreHuile => texte.Replace("MISFAT", "", StringComparison.OrdinalIgnoreCase).Trim() is { Length: > 1 and <= ValeursVidange.CourtMaximum } f ? f : null,
            _ => texte,
        };
    }

    private static decimal? Litres(string valeur) => NombreLu().Match(valeur) is { Success: true } m
        && decimal.TryParse(m.Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var l) && l is >= 1.5m and <= ValeursVidange.LitresMaximum ? l : null;

    [GeneratedRegex(@"\d+(?:[.,]\d+)?")]
    private static partial Regex NombreLu();
    [GeneratedRegex(@"\b(0|5|10|15|20)\s?W\s?-?\s?(16|20|30|40|50|60)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Viscosite();
    [GeneratedRegex(@"[\s\-_./]")]
    private static partial Regex Ponctuation();
}
