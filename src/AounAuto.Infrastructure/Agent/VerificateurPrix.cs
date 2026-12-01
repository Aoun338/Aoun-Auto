using System.Globalization;
using System.Text.RegularExpressions;
using AounAuto.Domain.Commun;

namespace AounAuto.Infrastructure.Agent;

/// <summary>Service ou option du catalogue ; prix nul = sur devis.</summary>
public sealed record ArticleConnu(string Nom, decimal? Prix, int? DureeMinutes);

/// <summary>
/// Vérifie les prix et les durées d'une réponse avant de l'envoyer au client. Un montant doit :
/// 1) venir d'un outil consulté pendant cette réponse (catalogue ou ma_voiture) ;
/// 2) être celui de l'article cité juste avant lui (ou juste après s'il n'y en a pas avant) sur la même ligne.
/// Être le prix d'un autre article ne suffit pas.
/// </summary>
public static partial class VerificateurPrix
{
    /// <returns>Le premier montant ou la première durée qui pose problème, sinon null.</returns>
    public static string? PremierProbleme(string reponse, IReadOnlyCollection<ArticleConnu> articles,
        IReadOnlyCollection<decimal> montantsClient, bool catalogueConsulte, bool voitureConsultee)
    {
        foreach (var ligne in reponse.Split('\n'))
        {
            var cites = ArticlesCites(ligne, articles);

            foreach (Match montant in Montants().Matches(ligne))
            {
                var texte = (montant.Groups["avant"].Success ? montant.Groups["avant"] : montant.Groups["apres"]).Value.Replace(',', '.');
                if (!decimal.TryParse(texte, NumberStyles.Number, CultureInfo.InvariantCulture, out var valeur))
                    return montant.Value.Trim();
                var candidats = Cite(cites, montant.Index) ?? articles;
                var permis = (catalogueConsulte && candidats.Any(a => a.Prix == valeur))
                             || (voitureConsultee && montantsClient.Contains(valeur));
                if (!permis)
                    return montant.Value.Trim();
            }

            // Une durée n'est vérifiée que si un article est cité (« je reviens dans 5 minutes » reste permis).
            foreach (Match duree in Durees().Matches(ligne))
                if (Cite(cites, duree.Index) is { } candidats
                    && !(catalogueConsulte && int.TryParse(duree.Groups["valeur"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)
                                           && candidats.Any(a => a.DureeMinutes == minutes)))
                    return duree.Value.Trim();
        }
        return null;
    }

    private sealed record Citation(int Debut, int Fin, IReadOnlyCollection<ArticleConnu> Articles);

    /// <summary>Articles cités dans la ligne, par nom complet ou par nom sans la parenthèse finale.</summary>
    private static List<Citation> ArticlesCites(string ligne, IReadOnlyCollection<ArticleConnu> articles)
    {
        var texte = TexteSimple.Simplifier(ligne);
        var noms = articles
            .SelectMany(a => new[] { a.Nom, a.Nom.Split('(')[0] }.Select(n => (Nom: TexteSimple.Simplifier(n.Trim()), Article: a)))
            .Where(n => n.Nom.Length > 0)
            .GroupBy(n => n.Nom, n => n.Article)
            .OrderByDescending(g => g.Key.Length); // le nom le plus long l'emporte

        var cites = new List<Citation>();
        foreach (var nom in noms)
            for (var i = texte.IndexOf(nom.Key, StringComparison.Ordinal); i >= 0; i = texte.IndexOf(nom.Key, i + 1, StringComparison.Ordinal))
            {
                var fin = i + nom.Key.Length;
                if (!cites.Any(c => c.Debut < fin && c.Fin > i))
                    cites.Add(new Citation(i, fin, nom.Distinct().ToList()));
            }
        return cites;
    }

    private static IReadOnlyCollection<ArticleConnu>? Cite(List<Citation> cites, int position) =>
        (cites.Where(c => c.Debut < position).MaxBy(c => c.Debut) ?? cites.MinBy(c => c.Debut))?.Articles;

    // Montant avant l'unité : « 35 DT », « 35dt », « 35 D.T », « 35,000 dinars », « 20.000 TND », « 35 دينار », « 35د.ت »
    // ou après : « DT 35 », « TND 20.000 ». Les chiffres arabes (٣٥) échouent à la lecture et sont donc bloqués.
    [GeneratedRegex(@"(?<avant>\d+(?:[.,]\d{1,3})?)\s*(?:D\.?\s?T\.?|TND|dinars?|دينار|دنانير|د\.?ت)|(?:\bD\.?\s?T\.?|\bTND)\s*(?<apres>\d+(?:[.,]\d{1,3})?)", RegexOptions.IgnoreCase)]
    private static partial Regex Montants();

    [GeneratedRegex(@"(?<valeur>\d+)\s*(?:minutes?|mins?|mn|دقيقة|دقائق)(?!\w)", RegexOptions.IgnoreCase)]
    private static partial Regex Durees();
}
