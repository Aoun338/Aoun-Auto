using System.Text.Json;
using System.Text.RegularExpressions;
using AounAuto.Diagnostic.Domaine;

namespace AounAuto.Diagnostic.IA;

/// <summary>
/// Vérifie une réponse de modèle avec des règles de code, pas avec une autre IA : pas de valeur attendue sans source,
/// pas de conclusion sans mesure, avertissements de sécurité obligatoires, au plus 5 hypothèses.
/// </summary>
public static class VerificationAnalyse
{
    public const string ValeurNonSourcee = "Valeur constructeur à consulter (aucune source fournie)";
    public const int HypothesesMaximum = 5;

    private static readonly JsonSerializerOptions Lecture = new() { PropertyNameCaseInsensitive = true };

    // Systèmes dangereux : un avertissement s'ajoute dès qu'ils apparaissent dans le dossier ou la réponse.
    // Chaque mot est cherché en début de mot (« frein » trouve « freinage ») ; « abs\b » est un mot entier (pas « absent »).
    private static readonly (string[] Mots, string Avertissement)[] Dangers =
    [
        (["haute tension", "hybride", "véhicule électrique", "vehicule electrique", "batterie de traction"],
            "Haute tension : intervention réservée à une personne habilitée, véhicule consigné, équipements isolants."),
        (["airbag", "prétensionneur", "pretensionneur", "coussin gonflable"],
            "Airbag et prétensionneurs : batterie débranchée et temps d'attente du constructeur avant toute intervention."),
        (["carburant", "injecteur", "rampe", "pompe à essence", "pompe a essence", "gasoil", "fuite d'essence"],
            "Circuit de carburant : risque d'incendie et de projection sous pression, pas de flamme ni d'étincelle."),
        (["frein", @"abs\b", "direction"],
            "Freinage ou direction : organe de sécurité, essai routier obligatoire après intervention."),
        (["levage", "pont élévateur", "pont elevateur", "cric", "chandelle"],
            "Levage : points de levage du constructeur, chandelles, jamais sous un véhicule tenu par un cric seul."),
    ];

    /// <summary>Lit le JSON du modèle (tolère du texte autour) ; null si illisible.</summary>
    public static ReponseModele? Lire(string texte)
    {
        var debut = texte.IndexOf('{');
        var fin = texte.LastIndexOf('}');
        if (debut < 0 || fin <= debut)
            return null;
        try
        {
            return JsonSerializer.Deserialize<ReponseModele>(texte[debut..(fin + 1)], Lecture);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static ResultatAnalyse Verifier(ReponseModele? reponse, IReadOnlyCollection<Observation> observations, string texteDossier)
    {
        var controles = new List<string>();
        if (reponse is null)
            return new("La réponse du modèle est illisible : aucune hypothèse n'est proposée.", [], [], Securite(texteDossier, []), false, null,
                ["Réponse illisible : relancer l'analyse ou passer en diagnostic manuel."]);

        var hypotheses = new List<HypotheseVerifiee>();
        foreach (var h in (reponse.Hypotheses ?? []).Where(h => !string.IsNullOrWhiteSpace(h.Composant)).Take(HypothesesMaximum))
        {
            var pour = Propres(h.PreuvesPour);
            var contre = Propres(h.PreuvesContre);
            var source = h.Test?.SourceValeur?.Trim();
            var valeur = h.Test?.ValeurAttendue?.Trim();
            var sourcee = !string.IsNullOrEmpty(valeur) && !string.IsNullOrEmpty(source);
            if (!string.IsNullOrEmpty(valeur) && !sourcee)
                controles.Add($"« {h.Composant!.Trim()} » : valeur attendue sans source, remplacée par « valeur constructeur à consulter ».");
            if (pour.Count == 0)
                controles.Add($"« {h.Composant!.Trim()} » : aucune preuve citée, hypothèse classée faible.");
            hypotheses.Add(new(
                hypotheses.Count + 1,
                h.Composant!.Trim(),
                h.Explication?.Trim() ?? "",
                pour,
                contre,
                pour.Count == 0 ? "faible" : Niveau(h.Niveau),
                h.Test?.Description?.Trim(),
                h.Test?.Comment?.Trim(),
                sourcee ? valeur! : ValeurNonSourcee,
                sourcee,
                sourcee ? source : null,
                Propres(h.PiecesPossibles),
                string.IsNullOrWhiteSpace(h.Securite) ? null : h.Securite.Trim(),
                "Hypothèse technique : à confirmer par un test avant tout remplacement de pièce."));
        }

        // Une conclusion n'est permise que si au moins une mesure ou un résultat de test a été saisi.
        var mesures = observations.Any(o => o.Type is TypeObservation.Mesure or TypeObservation.ResultatTest);
        var conclusionPossible = reponse.ConclusionPossible;
        if (conclusionPossible && !mesures)
        {
            conclusionPossible = false;
            controles.Add("Conclusion refusée : aucune mesure ni aucun résultat de test n'a encore été saisi.");
        }

        var texteReponse = string.Join(' ', hypotheses.Select(h => h.Composant + " " + h.Explication + " " + h.Test));
        return new(
            string.IsNullOrWhiteSpace(reponse.Resume) ? "Pas de résumé." : reponse.Resume.Trim(),
            Propres(reponse.InformationsManquantes),
            hypotheses,
            Securite(texteDossier + " " + texteReponse, Propres(reponse.AvertissementsSecurite)),
            conclusionPossible,
            conclusionPossible ? reponse.Conclusion?.Trim() : null,
            controles);
    }

    public static IReadOnlyList<string> Securite(string texte, IReadOnlyList<string> duModele)
    {
        var bas = texte.ToLowerInvariant();
        var liste = new List<string>(duModele);
        foreach (var (mots, avertissement) in Dangers)
            if (mots.Any(m => Regex.IsMatch(bas, @"\b" + m)) && !liste.Contains(avertissement))
                liste.Add(avertissement);
        return liste;
    }

    private static string Niveau(string? niveau) => niveau?.Trim().ToLowerInvariant() switch
    {
        "forte" or "fort" or "haute" or "élevée" => "forte",
        "moyenne" or "moyen" => "moyenne",
        _ => "faible",
    };

    private static List<string> Propres(List<string>? liste) =>
        (liste ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct().Take(10).ToList();
}
