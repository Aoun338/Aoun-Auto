using System.Text.Json;

namespace AounAuto.Diagnostic.IA;

/// <summary>
/// Mode simulation (défaut) : aucune IA n'est appelée. Propose une démarche générique à partir des définitions de codes
/// de la base locale, pour tester l'appli de bout en bout sans clé ni modèle installé.
/// </summary>
public sealed class ModeleSimulation : IModeleDiagnostic
{
    public string Fournisseur => "simulation";
    public bool Payant => false;

    public Task<SortieModele> AnalyserAsync(DossierPreuves dossier, CancellationToken ct)
    {
        var codes = dossier.Faits.Where(f => f.Type == "CodeDefaut").Select(f => f.Texte).ToList();
        var mesures = dossier.Faits.Any(f => f.Type is "Mesure" or "ResultatTest");
        var hypotheses = new List<HypotheseModele>();
        foreach (var code in codes.Take(3))
        {
            var definition = dossier.Connaissances.FirstOrDefault(c => c.Titre.StartsWith(code.Split(' ')[0], StringComparison.OrdinalIgnoreCase));
            hypotheses.Add(new()
            {
                Composant = $"Circuit ou composant surveillé par le code {code.Split(' ')[0]}",
                Explication = definition is null
                    ? "Le code est présent, mais sa définition n'est pas dans la base locale."
                    : $"Définition du code : {definition.Contenu}",
                PreuvesPour = [$"Code {code} lu sur le véhicule"],
                PreuvesContre = [],
                Niveau = "moyenne",
                Test = new()
                {
                    Description = "Contrôle visuel du faisceau et des connecteurs, puis alimentation, masse et signal du composant",
                    Comment = "Moteur coupé pour le visuel ; multimètre pour l'alimentation et la masse ; données en direct à la valise pour le signal.",
                },
                PiecesPossibles = [],
            });
        }
        if (hypotheses.Count == 0)
            hypotheses.Add(new()
            {
                Composant = "Origine à préciser",
                Explication = "Aucun code défaut saisi : la démarche commence par la lecture des codes de tous les calculateurs.",
                PreuvesPour = string.IsNullOrWhiteSpace(dossier.Plainte) ? [] : [$"Plainte du client : {dossier.Plainte}"],
                Niveau = "faible",
                Test = new() { Description = "Lecture des codes défaut de tous les calculateurs à la valise", Comment = "Noter les codes et leur état (présent, intermittent)." },
            });

        var reponse = new ReponseModele
        {
            Resume = "Mode simulation : aucune IA n'a été appelée. Démarche générique proposée à partir des codes saisis.",
            InformationsManquantes = dossier.Kilometrage is null ? ["Kilométrage"] : [],
            Hypotheses = hypotheses,
            AvertissementsSecurite = [],
            ConclusionPossible = false,
        };
        return Task.FromResult(new SortieModele(JsonSerializer.Serialize(reponse), Fournisseur, "regles-locales", 0, 0, 0m));
    }

    public Task<SortieModele> LireCarteGriseAsync(byte[] image, string typeMime, CancellationToken ct)
    {
        var lecture = new LectureCarteGrise
        {
            Lisible = false,
            Champs = [],
            Remarque = "Mode simulation : la photo n'a pas été lue (ni gardée). Saisissez les champs à la main.",
        };
        return Task.FromResult(new SortieModele(JsonSerializer.Serialize(lecture), Fournisseur, "regles-locales", 0, 0, 0m));
    }
}
