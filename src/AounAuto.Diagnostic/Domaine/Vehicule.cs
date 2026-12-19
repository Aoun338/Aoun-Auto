using System.Text;
using System.Text.RegularExpressions;

namespace AounAuto.Diagnostic.Domaine;

/// <summary>Noms des informations d'identité du véhicule (une ligne <see cref="ChampIdentite"/> par information et par source).</summary>
public static class ChampsVehicule
{
    public const string Marque = "marque";
    public const string Modele = "modele";
    public const string Motorisation = "motorisation";
    public const string CodeMoteur = "code-moteur";
    public const string Cylindree = "cylindree";
    public const string Energie = "energie";
    public const string PuissanceFiscale = "puissance-fiscale";
    public const string PremiereCirculation = "premiere-circulation";
    public const string Boite = "boite";
    public const string Vin = "vin";

    public static readonly IReadOnlyList<(string Cle, string Libelle)> Tous =
    [
        (Marque, "Marque"), (Modele, "Modèle"), (Motorisation, "Motorisation"), (CodeMoteur, "Code moteur"),
        (Cylindree, "Cylindrée"), (Energie, "Énergie"), (PuissanceFiscale, "Puissance fiscale"),
        (PremiereCirculation, "1re mise en circulation"), (Boite, "Boîte de vitesses"), (Vin, "VIN (n° de châssis)"),
    ];

    public static bool Existe(string? cle) => Tous.Any(c => c.Cle == cle);

    public static string Libelle(string cle) => Tous.FirstOrDefault(c => c.Cle == cle).Libelle ?? cle;
}

/// <summary>Plaques tunisiennes : « 245 TU 1234 », « 245 تونس 1234 », « RS 12345 »…</summary>
public static partial class Plaque
{
    /// <summary>Forme de recherche : majuscules, sans espaces ni tirets, « تونس » écrit « TU ». Null si vide ou trop long.</summary>
    public static string? Normaliser(string? saisie)
    {
        if (string.IsNullOrWhiteSpace(saisie))
            return null;
        var texte = saisie.Replace("تونس", "TU").ToUpperInvariant();
        var propre = new StringBuilder();
        foreach (var c in texte)
            if (char.IsLetterOrDigit(c))
                propre.Append(c);
        return propre.Length is >= 2 and <= 15 ? propre.ToString() : null;
    }

    /// <summary>
    /// Numéro de série d'une plaque de série normale (« 245 » dans « 245TU1234 »). La série augmente avec le temps :
    /// c'est un indice de période d'immatriculation en Tunisie, jamais une date (la table série → période se construit
    /// avec les cartes grises lues à l'atelier).
    /// </summary>
    public static int? Serie(string? normalisee)
    {
        if (normalisee is null)
            return null;
        var m = SerieTu().Match(normalisee);
        return m.Success && int.TryParse(m.Groups[1].Value, out var serie) ? serie : null;
    }

    [GeneratedRegex("^([0-9]{1,3})TU[0-9]{1,4}$")]
    private static partial Regex SerieTu();
}

/// <summary>Résultat de la lecture d'un VIN.</summary>
public sealed record LectureVin(
    string Vin,
    bool FormatValide,
    string? Erreur,
    string? CodeConstructeur,
    string? Constructeur,
    string? PaysOuRegion,
    bool? ChiffreControleValide);

/// <summary>
/// VIN (norme ISO 3779) : 17 caractères, sans I, O ni Q. Les 3 premiers (WMI) désignent le constructeur. L'année (10e caractère)
/// et le chiffre de contrôle (9e) ne sont obligatoires que pour le marché nord-américain : on ne s'en sert pas comme d'un fait.
/// </summary>
public static class Vin
{
    private const string Autorises = "ABCDEFGHJKLMNPRSTUVWXYZ0123456789";

    // Codes constructeurs (WMI) des marques les plus vues à l'atelier. Liste volontairement courte : un code absent reste « inconnu ».
    private static readonly Dictionary<string, string> Constructeurs = new()
    {
        ["WVW"] = "Volkswagen", ["WV1"] = "Volkswagen (utilitaire)", ["WV2"] = "Volkswagen (minibus, utilitaire)", ["WVG"] = "Volkswagen (SUV)",
        ["WAU"] = "Audi", ["VSS"] = "Seat", ["TMB"] = "Škoda",
        ["WDB"] = "Mercedes-Benz", ["WDD"] = "Mercedes-Benz", ["WDC"] = "Mercedes-Benz (SUV)", ["W1K"] = "Mercedes-Benz", ["W1N"] = "Mercedes-Benz (SUV)",
        ["VF3"] = "Peugeot", ["VF7"] = "Citroën", ["VF1"] = "Renault", ["UU1"] = "Dacia",
        ["WBA"] = "BMW", ["ZFA"] = "Fiat", ["WF0"] = "Ford (Europe)",
        ["KNA"] = "Kia", ["KMH"] = "Hyundai",
    };

    public static LectureVin Lire(string? saisie)
    {
        var vin = new string((saisie ?? "").ToUpperInvariant().Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());
        if (vin.Length != 17)
            return new(vin, false, $"Un VIN a 17 caractères (ici {vin.Length}).", null, null, null, null);
        if (vin.Any(c => !Autorises.Contains(c)))
            return new(vin, false, "Un VIN ne contient que des chiffres et des lettres, sans I, O ni Q.", null, null, null, null);
        var wmi = vin[..3];
        return new(vin, true, null, wmi, Constructeurs.GetValueOrDefault(wmi), Region(vin[0]), ChiffreControle(vin));
    }

    private static string? Region(char c) => c switch
    {
        >= 'A' and <= 'H' => "Afrique",
        >= 'J' and <= 'R' => "Asie",
        >= 'S' and <= 'Z' => "Europe",
        >= '1' and <= '5' => "Amérique du Nord",
        '6' or '7' => "Océanie",
        '8' or '9' or '0' => "Amérique du Sud",
        _ => null,
    };

    /// <summary>Chiffre de contrôle nord-américain. Faux sur beaucoup de VIN européens : simple indice.</summary>
    private static bool ChiffreControle(string vin)
    {
        int[] poids = [8, 7, 6, 5, 4, 3, 2, 10, 0, 9, 8, 7, 6, 5, 4, 3, 2];
        var somme = 0;
        for (var i = 0; i < 17; i++)
            somme += Valeur(vin[i]) * poids[i];
        var reste = somme % 11;
        var attendu = reste == 10 ? 'X' : (char)('0' + reste);
        return vin[8] == attendu;
    }

    private static int Valeur(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        'A' or 'J' => 1,
        'B' or 'K' or 'S' => 2,
        'C' or 'L' or 'T' => 3,
        'D' or 'M' or 'U' => 4,
        'E' or 'N' or 'V' => 5,
        'F' or 'W' => 6,
        'G' or 'P' or 'X' => 7,
        'H' or 'Y' => 8,
        'R' or 'Z' => 9,
        _ => 0,
    };
}

/// <summary>
/// Retire ce qui identifie le client avant d'envoyer un dossier à un autre fournisseur d'IA (banc de comparaison) :
/// plaque, VIN complet, téléphones, adresses e-mail.
/// </summary>
public static partial class Anonymiseur
{
    public static string Nettoyer(string texte, IEnumerable<string?> aRetirer)
    {
        var resultat = texte;
        foreach (var valeur in aRetirer.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim()).Distinct())
            resultat = resultat.Replace(valeur, "[retiré]", StringComparison.OrdinalIgnoreCase);
        resultat = VinComplet().Replace(resultat, m => m.Value[..11] + "******");
        resultat = Telephone().Replace(resultat, "[téléphone]");
        resultat = Courriel().Replace(resultat, "[e-mail]");
        return resultat;
    }

    [GeneratedRegex(@"\b[A-HJ-NPR-Z0-9]{17}\b")]
    private static partial Regex VinComplet();

    [GeneratedRegex(@"(\+?216[\s.-]?)?\b[2-9][0-9][\s.-]?[0-9]{3}[\s.-]?[0-9]{3}\b")]
    private static partial Regex Telephone();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+\.[\w.]+")]
    private static partial Regex Courriel();
}
