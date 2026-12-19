using System.Text.Json.Serialization;

namespace AounAuto.Diagnostic.IA;

/// <summary>Ce que l'on envoie au modèle : un dossier de preuves, déjà vérifié et sans données personnelles inutiles.</summary>
public sealed record DossierPreuves(
    IReadOnlyList<ChampPreuve> Vehicule,
    string Plainte,
    int? Kilometrage,
    IReadOnlyList<FaitPreuve> Faits,
    IReadOnlyList<ExtraitConnaissance> Connaissances,
    IReadOnlyList<string> AnalysesPrecedentes);

public sealed record ChampPreuve(string Champ, string Valeur, string Source, bool Confirme, bool EnConflit);

public sealed record FaitPreuve(string Type, string Texte, string? Valeur, string? Unite, string Moment);

public sealed record ExtraitConnaissance(string Titre, string Contenu, string Source, int NiveauSource);

/// <summary>Réponse structurée exigée de chaque modèle (même format pour tous, pour pouvoir les comparer).</summary>
public sealed class ReponseModele
{
    [JsonPropertyName("resume")] public string? Resume { get; set; }
    [JsonPropertyName("informations_manquantes")] public List<string>? InformationsManquantes { get; set; }
    [JsonPropertyName("hypotheses")] public List<HypotheseModele>? Hypotheses { get; set; }
    [JsonPropertyName("avertissements_securite")] public List<string>? AvertissementsSecurite { get; set; }
    [JsonPropertyName("conclusion_possible")] public bool ConclusionPossible { get; set; }
    [JsonPropertyName("conclusion")] public string? Conclusion { get; set; }
}

public sealed class HypotheseModele
{
    [JsonPropertyName("composant")] public string? Composant { get; set; }
    [JsonPropertyName("explication")] public string? Explication { get; set; }
    [JsonPropertyName("preuves_pour")] public List<string>? PreuvesPour { get; set; }
    [JsonPropertyName("preuves_contre")] public List<string>? PreuvesContre { get; set; }
    [JsonPropertyName("niveau")] public string? Niveau { get; set; }
    [JsonPropertyName("test")] public TestModele? Test { get; set; }
    [JsonPropertyName("pieces_possibles")] public List<string>? PiecesPossibles { get; set; }
    [JsonPropertyName("securite")] public string? Securite { get; set; }
}

public sealed class TestModele
{
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("comment")] public string? Comment { get; set; }
    [JsonPropertyName("valeur_attendue")] public string? ValeurAttendue { get; set; }
    [JsonPropertyName("source_valeur")] public string? SourceValeur { get; set; }
}

/// <summary>Une analyse après vérification par le code : c'est ce que voit le mécanicien.</summary>
public sealed record ResultatAnalyse(
    string Resume,
    IReadOnlyList<string> InformationsManquantes,
    IReadOnlyList<HypotheseVerifiee> Hypotheses,
    IReadOnlyList<string> AvertissementsSecurite,
    bool ConclusionPossible,
    string? Conclusion,
    IReadOnlyList<string> Controles);

/// <summary>Une hypothèse classée. <see cref="Statut"/> dit toujours qu'il s'agit d'une hypothèse, pas d'un fait.</summary>
public sealed record HypotheseVerifiee(
    int Rang,
    string Composant,
    string Explication,
    IReadOnlyList<string> PreuvesPour,
    IReadOnlyList<string> PreuvesContre,
    string Niveau,
    string? Test,
    string? CommentFaire,
    string ValeurAttendue,
    bool ValeurSourcee,
    string? SourceValeur,
    IReadOnlyList<string> PiecesPossibles,
    string? Securite,
    string Statut);

/// <summary>Résultat d'un appel à un modèle, avec ce qu'il faut pour le journal des coûts.</summary>
public sealed record SortieModele(string Texte, string Fournisseur, string Modele, int JetonsEntree, int JetonsSortie, decimal CoutUsd);

/// <summary>Champs lus sur la photo d'une carte grise : des propositions, à confirmer une par une.</summary>
public sealed class LectureCarteGrise
{
    [JsonPropertyName("champs")] public List<ChampLu>? Champs { get; set; }
    [JsonPropertyName("lisible")] public bool Lisible { get; set; }
    [JsonPropertyName("remarque")] public string? Remarque { get; set; }
}

public sealed class ChampLu
{
    [JsonPropertyName("nom")] public string? Nom { get; set; }
    [JsonPropertyName("valeur")] public string? Valeur { get; set; }
    [JsonPropertyName("confiance")] public string? Confiance { get; set; }
}
