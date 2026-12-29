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
        simple = MotsLatins().Replace(simple, m => Derja.Contains(m.Value) ? " " : m.Value);
        return simple.Any(c => char.GetUnicodeCategory(c) is UnicodeCategory.DecimalDigitNumber or UnicodeCategory.OtherNumber
            or UnicodeCategory.LetterNumber or UnicodeCategory.CurrencySymbol)
            ? Chiffres().Match(simple) is { Success: true } nombre ? nombre.Value : "chiffre ou symbole"
            : null;
    }

    /// <summary>
    /// La derja en lettres latines écrit des sons avec des chiffres (« t7eb », « n3awnek »). Liste fermée de mots courants
    /// sans rapport avec un prix, une heure ou un rendez-vous : tout autre mot contenant un chiffre reste refusé.
    /// </summary>
    private static readonly HashSet<string> Derja =
    [
        "3la", "3lik", "3likom", "3lina", "3lech", "3leh", "3al", "3an", "3and", "3andi", "3andek", "3andkom", "3andna", "3andou",
        "3aslema", "3asslema", "3ayech", "3aychek", "3aychkom", "3ayechkom", "a3tini", "a3tina", "a3tih", "ta3ti", "ta3tini", "ta3tina", "ta3tih",
        "ta3mel", "ta3mlou", "ta3mlelha", "na3mel", "na3mlou", "na3mlelek", "ya3mel", "3mel", "3melt", "na3ref", "ta3ref", "ta3rfou", "na3rfou",
        "m3a", "m3ak", "m3akom", "m3ana", "m3aya", "ma3a", "ma3ak", "ma3na", "n3awnek", "n3awnouk", "n3awnkom", "n3awnoukom", "naw3", "nou3",
        "mta3", "mta3ek", "mta3kom", "mta3na", "mte3", "mte3ek", "mte3kom", "ba3d", "ba3ed", "t3ayech",
        "7aja", "7ajtek", "7ajtkom", "7keya", "7ata", "7atta", "7asb", "7keyet", "t7eb", "t7ebb", "t7ebou", "t7ebbou", "t7eb'ch", "n7eb", "n7ebou", "y7eb",
        "mar7be", "mar7ba", "mar7bee", "ra7ba", "sa7a", "sa7bi", "sa7it", "sa7a7", "wa7da", "wa7ed", "nas7ek", "nas7ouk", "bel7a9",
        "9olli", "9olna", "9oli", "9olou", "t9oli", "t9olli", "t9olna", "t9oul", "n9oul", "n9oullek", "n9olek", "9bal", "9abel", "ta9rib",
        "5ater", "5atr", "5ouya", "5oya", "o5ti", "5ir", "5edma", "5dma", "5edmet", "o5ra", "o5rin", "bel5ir", "ta5tar", "te5tar", "t5ayer",
    ];

    [GeneratedRegex(@"[a-z0-9']+")]
    private static partial Regex MotsLatins();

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
