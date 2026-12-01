using System.Globalization;
using System.Text.RegularExpressions;
using AounAuto.Domain.Commun;

namespace AounAuto.Infrastructure.Agent;

/// <summary>
/// Filtre le texte écrit par le modèle. Les faits (prix, durées, horaires, voiture, rendez-vous) sont toujours
/// écrits par le code dans des fiches (voir OutilsAgent). Le modèle, lui, ne peut que saluer,
/// poser une question ou dire qu'il ne sait pas : aucun chiffre, aucun mot de prix, aucun engagement.
/// On refuse trop plutôt que pas assez : un texte refusé part au gérant, un faux prix partirait au client.
/// </summary>
public static partial class FiltreTexteLibre
{
    /// <returns>Le premier passage interdit, sinon null.</returns>
    public static string? PremierProbleme(string texte, IEnumerable<string> nomsArticles)
    {
        var simple = TexteSimple.Simplifier(SansVoyellesArabes().Replace(texte, ""));

        // Les noms du catalogue peuvent contenir des chiffres (« Polissage 1 étape ») : on les retire d'abord.
        var noms = nomsArticles.SelectMany(n => new[] { n, n.Split('(')[0] })
            .Select(n => TexteSimple.Simplifier(n.Trim())).Where(n => n.Length > 0)
            .Distinct().OrderByDescending(n => n.Length);
        foreach (var nom in noms)
            simple = simple.Replace(nom, " ", StringComparison.Ordinal);

        var interdit = Interdits().Match(simple);
        if (interdit.Success)
            return interdit.Value;
        return simple.Any(c => char.GetUnicodeCategory(c) is UnicodeCategory.DecimalDigitNumber or UnicodeCategory.OtherNumber
            or UnicodeCategory.LetterNumber or UnicodeCategory.CurrencySymbol)
            ? Chiffres().Match(simple) is { Success: true } nombre ? nombre.Value : "chiffre ou symbole"
            : null;
    }

    [GeneratedRegex(@"[ً-ْـ]")]
    private static partial Regex SansVoyellesArabes();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Chiffres();

    // Appliqué au texte sans accents. Prix et promotions | horaires | engagements sur un rendez-vous | derja | arabe.
    [GeneratedRegex(@"\d+\s*(?:dt|tnd|dinars?)\b"
        + @"|\bdinars?\b|\bmillimes?\b|\beuros?\b|\bdt\b|\btnd\b|\bcout(?:e|ent|era|eront)\b|\bgratuit|\boffert|\bpromo|\bremise|\breduction|\brabais"
        + @"|\bouverts?\b|\bouvertes?\b|\bouvrons\b|\bfermes?\b|\bfermons\b|\bheures?\b|\bminutes?\b"
        + @"|\bt?confirm|\breserv|\bvalide|\benregistre|\bc'est (?:note|bon|fait|ok)\b|\bbien (?:pris|note|fixe)\b|\best (?:pris|fixe|note)\b"
        + @"|\bvous attend|\ba demain\b|\bmet2aked|\bt7ajez|\bma7jouz|\bmahjouz"
        + @"|دينار|دنانير|(?<!\p{L})د\.?ت(?!\p{L})|مليم|مجان|تخفيض|مفتوح|مغلق|تأكيد|تاكيد|مؤكد|أكد|محجوز|حجز|في انتظارك|غدا نراك", RegexOptions.IgnoreCase)]
    private static partial Regex Interdits();
}
