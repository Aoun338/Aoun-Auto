using System.Globalization;

namespace AounAuto.Domain.Garage;

/// <summary>Une image du garage que l'admin peut remplacer : logo, icône ou photo d'un écran.</summary>
public sealed record EmplacementImage(string Cle, string Nom, string Description, string Groupe, bool Transparente);

/// <summary>Image envoyée par l'admin pour un emplacement. Pas de ligne = image de départ.</summary>
public class ImageGarage
{
    /// <summary>Clé de l'emplacement, voir <see cref="IdentiteGarage.Images"/>.</summary>
    public string Cle { get; set; } = "";
    public string Fichier { get; set; } = "";
    public string TypeContenu { get; set; } = "";
    public DateTimeOffset ModifieeLe { get; set; }
}

/// <summary>Nom, logo, couleurs et photos propres à chaque garage (page « Identité du garage »).</summary>
public static class IdentiteGarage
{
    public const string Logo = "logo";
    public const string LogoClair = "logo-clair";
    public const string Icone = "icone";

    private const string GroupeLogo = "Logo";
    private const string GroupeGestion = "Photos de l'appli de gestion";
    private const string GroupeSite = "Photos du site client";

    public static readonly IReadOnlyList<EmplacementImage> Images =
    [
        new(Logo, "Logo", "En haut des écrans, sur fond sombre. PNG à fond transparent, écriture claire.", GroupeLogo, true),
        new(LogoClair, "Logo pour l'impression", "Sur fond blanc, pour l'affiche du QR code. PNG à fond transparent, écriture foncée.", GroupeLogo, true),
        new(Icone, "Icône", "Image carrée : onglet du navigateur, écran d'accueil du téléphone et notifications.", GroupeLogo, true),
        new("gestion-accueil", "Accueil de l'admin", "Bandeau de la page « Le garage en chiffres ».", GroupeGestion, false),
        new("gestion-connexion", "Connexion de l'équipe", "Bandeau de la page de connexion.", GroupeGestion, false),
        new("client-accueil", "Accueil du site client", "Grande photo de l'accueil et de la connexion des clients.", GroupeSite, false),
        new("client-reservation", "Réservation en ligne", "Photo de fond de la réservation.", GroupeSite, false),
    ];

    public static EmplacementImage? Trouver(string cle) => Images.FirstOrDefault(i => i.Cle == cle);

    /// <summary>
    /// Le logo et la photo du studio fournis avec l'appli sont ceux d'Aoun Auto : ils ne s'affichent jamais sous un autre nom.
    /// </summary>
    public static bool EstAounAuto(string nom) => nom.Trim().Equals("Aoun Auto", StringComparison.OrdinalIgnoreCase);

    /// <summary>Initiales du garage, devant le numéro de membre (« AA 000 042 ») et dans l'icône de secours.</summary>
    public static string Initiales(string nom)
    {
        var mots = nom.Split([' ', '-', '\'', '’'], StringSplitOptions.RemoveEmptyEntries).Where(m => char.IsLetterOrDigit(m[0])).Take(2).ToArray();
        return mots.Length == 0 ? "G" : string.Concat(mots.Select(m => char.ToUpperInvariant(m[0])));
    }
}

/// <summary>
/// Teintes calculées à partir des deux couleurs du garage, pour que les textes restent lisibles (contraste 4,5 au moins, WCAG AA).
/// Null = couleur de départ de l'appli.
/// </summary>
/// <param name="Barre">Barre du haut et bandeaux sombres.</param>
/// <param name="BarreClaire">Boutons sombres.</param>
/// <param name="Action">Bouton principal.</param>
/// <param name="ActionFonce">Survol du bouton et liens sur fond clair.</param>
/// <param name="ActionTexte">Texte posé sur le bouton : blanc ou noir.</param>
/// <param name="ActionClair">Liens et repères sur fond sombre.</param>
public sealed record CouleursGarage(string? Barre, string? BarreClaire, string? Action, string? ActionFonce, string? ActionTexte, string? ActionClair)
{
    private const double ContrasteMinimum = 4.5;
    private const string FondSombre = "#0B0C0E";

    public static CouleursGarage? Calculer(string? barre, string? action)
    {
        if (barre is null && action is null)
            return null;
        return new CouleursGarage(
            barre, barre is null ? null : BarreEclaircie(barre),
            action, action is null ? null : Rapprocher(Melanger(action, "#000000", .15), "#000000", "#FFFFFF"),
            action is null ? null : Contraste(action, "#FFFFFF") >= Contraste(action, "#0F172A") ? "#FFFFFF" : "#0F172A",
            action is null ? null : Rapprocher(action, "#FFFFFF", FondSombre));
    }

    /// <summary>« #1a2b3c » ou « 1A2B3C » → « #1A2B3C » ; null si ce n'est pas une couleur.</summary>
    public static string? Lire(string? texte)
    {
        var hex = texte?.Trim().TrimStart('#') ?? "";
        return hex.Length == 6 && hex.All(char.IsAsciiHexDigit) ? "#" + hex.ToUpperInvariant() : null;
    }

    /// <summary>Le logo et les textes de la barre sont clairs : elle doit rester sombre.</summary>
    public static bool AssezSombre(string couleur) => Contraste(couleur, "#FFFFFF") >= ContrasteMinimum;

    public static double Contraste(string a, string b)
    {
        var (la, lb) = (Luminance(a), Luminance(b));
        return (Math.Max(la, lb) + .05) / (Math.Min(la, lb) + .05);
    }

    private static string BarreEclaircie(string barre)
    {
        var claire = Melanger(barre, "#FFFFFF", .1);
        return AssezSombre(claire) ? claire : barre;
    }

    /// <summary>Tire la couleur vers le blanc ou le noir jusqu'à ce qu'elle se lise sur ce fond.</summary>
    private static string Rapprocher(string couleur, string vers, string fond)
    {
        var resultat = couleur;
        for (var part = .1; part < 1 && Contraste(resultat, fond) < ContrasteMinimum; part += .1)
            resultat = Melanger(couleur, vers, part);
        return resultat;
    }

    private static string Melanger(string a, string b, double part)
    {
        var (ca, cb) = (Composantes(a), Composantes(b));
        return "#" + string.Concat(ca.Zip(cb, (x, y) => ((int)Math.Round(x + (y - x) * part)).ToString("X2", CultureInfo.InvariantCulture)));
    }

    private static double Luminance(string couleur)
    {
        var c = Composantes(couleur).Select(v => v / 255d).Select(v => v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4)).ToArray();
        return .2126 * c[0] + .7152 * c[1] + .0722 * c[2];
    }

    private static int[] Composantes(string couleur) =>
        [.. new[] { 1, 3, 5 }.Select(i => int.Parse(couleur.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))];
}
