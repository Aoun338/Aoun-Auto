namespace AounAuto.UI.Services;

// Contrats JSON du module Diagnostic IA. Les énumérations arrivent en texte (ex. « CodeDefaut », « Confirme »).

public sealed record ValeurChampDiag(Guid Id, string Valeur, string Source, string Confiance, bool Confirme, string? ConfirmePar, DateTimeOffset RecueLe);

public sealed record ChampDiag(string Nom, string Libelle, string? ValeurRetenue, bool Confirme, bool Conflit, List<ValeurChampDiag> Valeurs);

public sealed record FicheVehiculeDiag(Guid Id, string Immatriculation, int? Serie, Guid? VehiculeAtelierId, List<ChampDiag> Champs, List<string> Manquants);

public sealed record LectureCarteGriseDiag(bool Lisible, string? Remarque, int ChampsProposes, FicheVehiculeDiag Fiche);

public sealed record ObservationDiag(Guid Id, string Type, string Texte, string? Valeur, string? Unite, string Source, string Moment, string Auteur, DateTimeOffset CreeLe);

public sealed record HypotheseDiag(int Rang, string Composant, string Explication, List<string> PreuvesPour, List<string> PreuvesContre, string Niveau,
    string? Test, string? CommentFaire, string ValeurAttendue, bool ValeurSourcee, string? SourceValeur, List<string> PiecesPossibles,
    string? Securite, string Statut);

public sealed record ResultatAnalyseDiag(string Resume, List<string> InformationsManquantes, List<HypotheseDiag> Hypotheses,
    List<string> AvertissementsSecurite, bool ConclusionPossible, string? Conclusion, List<string> Controles);

public sealed record AnalyseDiag(Guid Id, int Numero, string Fournisseur, string Modele, bool Comparaison, int? Note, DateTimeOffset CreeLe, ResultatAnalyseDiag Resultat);

public sealed record DossierDiag(Guid Id, string Etat, string Plainte, int? Kilometrage, Guid? PassageAtelierId, string OuvertPar, DateTimeOffset OuvertLe,
    FicheVehiculeDiag Vehicule, List<ObservationDiag> Observations, AnalyseDiag? DerniereAnalyse, List<AnalyseDiag> Comparaisons,
    string? CauseConfirmee, string? TravauxRealises, string? PiecesRemplacees, string? EssaiRoutier, bool? SymptomeDisparu,
    string? CloturePar, DateTimeOffset? ClotureLe);

public sealed record DossierResumeDiag(Guid Id, string Etat, string Immatriculation, string? Vehicule, string Plainte, int Codes, DateTimeOffset OuvertLe, string OuvertPar);

public sealed record SaisieClotureDiag(string? CauseConfirmee, string? TravauxRealises, string? PiecesRemplacees, string? EssaiRoutier, bool SymptomeDisparu);

public sealed record ResultatComparaisonDiag(int Ajoutees, DossierDiag Dossier);

public sealed record ConnaissanceDiag(Guid Id, bool Commune, string Type, string? CodeDefaut, string Titre, string Contenu, string? Marque, string? Modele,
    string? Motorisation, string Source, int NiveauSource, string Niveau, bool Invalidee, Guid? DossierId, string? AjouteePar, DateTimeOffset CreeLe);

public sealed record SaisieConnaissanceDiag(string? Titre, string? Contenu, string? Source, int Niveau, string? Code, string? Marque, string? Modele, string? Motorisation);

public sealed record VerificationOllamaDiag(string Url, bool Joignable, List<string> ModelesInstalles, List<string> ModelesManquants);

public sealed record EtatDiag(string Fournisseur, bool Payant, bool ComparaisonActive, decimal BudgetMensuelUsd, decimal DepenseDuMoisUsd,
    string? Modele = null, VerificationOllamaDiag? Ollama = null);

/// <summary>Libellés français des valeurs du module.</summary>
public static class NomsDiagnostic
{
    public static string Observation(string type) => type switch
    {
        "CodeDefaut" => "Code défaut",
        "Symptome" => "Symptôme",
        "Mesure" => "Mesure",
        "ResultatTest" => "Résultat de test",
        "Note" => "Note",
        _ => type,
    };

    public static string Etat(string etat) => etat switch
    {
        "Ouvert" => "En cours",
        "Confirme" => "Panne confirmée",
        "ClosSansConfirmation" => "Clos sans confirmation",
        _ => etat,
    };

    public static string Source(string source) => source switch
    {
        "Saisie" => "saisi",
        "CarteGriseLue" => "lu sur la carte grise",
        "Vin" => "déduit du VIN",
        "Valise" => "valise",
        "ServiceExterne" => "service externe",
        _ => source,
    };

    public static string Fournisseur(string fournisseur) => fournisseur switch
    {
        "simulation" => "Simulation (aucune IA)",
        "ollama" => "IA locale gratuite (Ollama)",
        "claude" => "Claude",
        _ => fournisseur,
    };
}
