namespace AounAuto.Diagnostic.Domaine;

/// <summary>Une ligne qui appartient à un garage (le module servira plus tard plusieurs garages).</summary>
public interface IAppartientAuGarage
{
    Guid GarageId { get; set; }
}

/// <summary>D'où vient une information sur le véhicule.</summary>
public enum SourceInfo
{
    /// <summary>Tapée par quelqu'un de l'atelier.</summary>
    Saisie = 1,
    /// <summary>Lue par l'IA sur la photo de la carte grise.</summary>
    CarteGriseLue = 2,
    /// <summary>Déduite du VIN (code constructeur).</summary>
    Vin = 3,
    /// <summary>Lue sur l'écran ou le rapport de la valise de diagnostic.</summary>
    Valise = 4,
    /// <summary>Service externe (API de plaque, base VIN), jamais confirmé automatiquement.</summary>
    ServiceExterne = 5,
}

public enum Confiance
{
    Basse = 1,
    Moyenne = 2,
    Haute = 3,
}

/// <summary>
/// Le registre plaque → véhicule du garage. Aucune API officielle n'existe pour les plaques tunisiennes :
/// la fiche se remplit avec la carte grise, le VIN et la valise, et la plaque sert de clé pour la retrouver.
/// </summary>
public class FicheVehicule : IAppartientAuGarage
{
    public Guid Id { get; set; }
    public Guid GarageId { get; set; }

    /// <summary>Plaque normalisée (voir <see cref="Plaque.Normaliser"/>).</summary>
    public string Immatriculation { get; set; } = "";

    /// <summary>Véhicule correspondant dans la gestion d'atelier, s'il existe (pas de clé étrangère : module détachable).</summary>
    public Guid? VehiculeAtelierId { get; set; }

    public DateTimeOffset CreeLe { get; set; }
    public List<ChampIdentite> Champs { get; set; } = [];
}

/// <summary>Une information sur le véhicule, avec sa provenance. Deux valeurs différentes pour un même champ = conflit visible.</summary>
public class ChampIdentite
{
    public Guid Id { get; set; }
    public Guid FicheVehiculeId { get; set; }
    public string Nom { get; set; } = "";
    public string Valeur { get; set; } = "";
    public SourceInfo Source { get; set; }
    public Confiance Confiance { get; set; }
    public bool Confirme { get; set; }
    public string? ConfirmePar { get; set; }
    public DateTimeOffset RecueLe { get; set; }
    public DateTimeOffset? ConfirmeLe { get; set; }
}

public enum EtatDossier
{
    Ouvert = 1,
    /// <summary>Réparé et validé par le mécanicien : alimente la base de connaissances.</summary>
    Confirme = 2,
    /// <summary>Fermé sans cause confirmée (le client a refusé, symptôme toujours là…).</summary>
    ClosSansConfirmation = 3,
}

/// <summary>Un diagnostic, du symptôme à la réparation validée.</summary>
public class DossierDiagnostic : IAppartientAuGarage
{
    public Guid Id { get; set; }
    public Guid GarageId { get; set; }
    public Guid FicheVehiculeId { get; set; }
    public FicheVehicule FicheVehicule { get; set; } = null!;

    /// <summary>Passage atelier lié, s'il existe (pas de clé étrangère : module détachable).</summary>
    public Guid? PassageAtelierId { get; set; }

    public EtatDossier Etat { get; set; } = EtatDossier.Ouvert;
    public string Plainte { get; set; } = "";
    public int? Kilometrage { get; set; }
    public string OuvertPar { get; set; } = "";
    public DateTimeOffset OuvertLe { get; set; }

    // Clôture
    public string? CauseConfirmee { get; set; }
    public string? TravauxRealises { get; set; }
    public string? PiecesRemplacees { get; set; }
    public string? EssaiRoutier { get; set; }
    public bool? SymptomeDisparu { get; set; }
    public string? CloturePar { get; set; }
    public DateTimeOffset? ClotureLe { get; set; }

    public List<Observation> Observations { get; set; } = [];
    public List<Analyse> Analyses { get; set; } = [];
}

public enum TypeObservation
{
    CodeDefaut = 1,
    Symptome = 2,
    Mesure = 3,
    ResultatTest = 4,
    Note = 5,
}

public enum MomentObservation
{
    AvantReparation = 1,
    ApresReparation = 2,
}

/// <summary>Un fait saisi par l'atelier : code défaut, symptôme, mesure, résultat d'un test.</summary>
public class Observation
{
    public Guid Id { get; set; }
    public Guid DossierId { get; set; }
    public TypeObservation Type { get; set; }
    public string Texte { get; set; } = "";
    public string? Valeur { get; set; }
    public string? Unite { get; set; }
    public SourceInfo Source { get; set; } = SourceInfo.Saisie;
    public MomentObservation Moment { get; set; } = MomentObservation.AvantReparation;
    public string Auteur { get; set; } = "";
    public DateTimeOffset CreeLe { get; set; }
}

/// <summary>Une analyse d'un modèle d'IA (ou de la simulation), vérifiée par le code avant d'être montrée.</summary>
public class Analyse
{
    public Guid Id { get; set; }
    public Guid DossierId { get; set; }
    public int Numero { get; set; }
    public string Fournisseur { get; set; } = "";
    public string Modele { get; set; } = "";

    /// <summary>Analyse de comparaison (banc d'essai) : gardée à côté du dossier, jamais montrée comme réponse.</summary>
    public bool Comparaison { get; set; }

    /// <summary>Résultat vérifié (<see cref="IA.ResultatAnalyse"/> en JSON).</summary>
    public string ResultatJson { get; set; } = "";

    /// <summary>Réponse brute du modèle, pour l'audit.</summary>
    public string ReponseBrute { get; set; } = "";

    /// <summary>Note du mécanicien sur une analyse de comparaison, une fois la panne confirmée (1 à 5).</summary>
    public int? Note { get; set; }

    public DateTimeOffset CreeLe { get; set; }
}

/// <summary>Journal de chaque appel à un modèle : coût, jetons, durée. Sert au plafond mensuel et au suivi des coûts.</summary>
public class AppelIA : IAppartientAuGarage
{
    public Guid Id { get; set; }
    public Guid GarageId { get; set; }
    public Guid? DossierId { get; set; }
    public string Usage { get; set; } = "";
    public string Fournisseur { get; set; } = "";
    public string Modele { get; set; } = "";
    public int JetonsEntree { get; set; }
    public int JetonsSortie { get; set; }
    public decimal CoutUsd { get; set; }
    public int DureeMs { get; set; }
    public bool Reussi { get; set; }
    public string? Erreur { get; set; }
    public DateTimeOffset CreeLe { get; set; }
}

public enum TypeConnaissance
{
    /// <summary>Définition générique d'un code défaut (norme), sans cause ni valeur.</summary>
    DefinitionCode = 1,
    /// <summary>Panne confirmée par le mécanicien à la fin d'un dossier.</summary>
    CasConfirme = 2,
    /// <summary>Extrait de documentation ajouté par l'atelier, avec sa source.</summary>
    Documentation = 3,
}

/// <summary>
/// Une connaissance de la base locale. Une hypothèse de l'IA n'y entre jamais : seulement des définitions de norme,
/// des extraits sourcés et des cas confirmés par le mécanicien. Une fiche fausse est invalidée, jamais effacée.
/// </summary>
public class FicheConnaissance
{
    public Guid Id { get; set; }

    /// <summary>Null = connaissance commune à tous les garages (définitions de codes).</summary>
    public Guid? GarageId { get; set; }

    public TypeConnaissance Type { get; set; }
    public string? CodeDefaut { get; set; }
    public string Titre { get; set; } = "";
    public string Contenu { get; set; } = "";
    public string? Marque { get; set; }
    public string? Modele { get; set; }
    public string? Motorisation { get; set; }
    public string Source { get; set; } = "";

    /// <summary>1 constructeur … 7 web non vérifié (voir <see cref="NiveauxSource"/>).</summary>
    public int NiveauSource { get; set; }

    public bool Invalidee { get; set; }

    /// <summary>Colonne calculée par PostgreSQL pour la recherche plein texte.</summary>
    public NpgsqlTypes.NpgsqlTsVector Recherche { get; set; } = null!;

    public string? InvalideePar { get; set; }
    public Guid? DossierId { get; set; }
    public string AjouteePar { get; set; } = "";
    public DateTimeOffset CreeLe { get; set; }
}

public static class NiveauxSource
{
    public const int Constructeur = 1;
    public const int FournisseurOfficiel = 2;
    public const int BaseProfessionnelle = 3;
    public const int DocumentationVerifiee = 4;
    public const int CasConfirme = 5;
    public const int PublicationTechnique = 6;
    public const int WebNonVerifie = 7;

    public static string Libelle(int niveau) => niveau switch
    {
        Constructeur => "Constructeur",
        FournisseurOfficiel => "Norme ou fournisseur officiel",
        BaseProfessionnelle => "Base professionnelle",
        DocumentationVerifiee => "Documentation vérifiée",
        CasConfirme => "Cas confirmé à l'atelier",
        PublicationTechnique => "Publication technique",
        _ => "Web non vérifié",
    };
}
