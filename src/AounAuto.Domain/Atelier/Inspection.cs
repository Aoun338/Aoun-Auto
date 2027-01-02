using AounAuto.Domain.Qualite;

namespace AounAuto.Domain.Atelier;

public enum NiveauCarburant
{
    Vide = 0,
    Quart = 1,
    Moitie = 2,
    TroisQuarts = 3,
    Plein = 4,
}

public enum ZoneVehicule
{
    Avant = 1,
    Arriere = 2,
    CoteGauche = 3,
    CoteDroit = 4,
    Toit = 5,
    Jantes = 6,
    Vitres = 7,
    Interieur = 8,
}

public enum TypeDegat
{
    Rayure = 1,
    Bosse = 2,
    Eclat = 3,
    Fissure = 4,
    Autre = 5,
}

/// <summary>
/// État des lieux d'une voiture à sa réception : la trace qu'on montre si un client conteste un dégât.
/// Une par passage, figée dès que la voiture est prête.
/// </summary>
public class Inspection
{
    public const int MaxPhotos = 12;
    public const int MaxDegats = 30;
    public const int KilometrageMaximum = 2_000_000;

    public Guid Id { get; set; }
    public Guid PassageId { get; set; }
    public Passage Passage { get; set; } = null!;
    public int? Kilometrage { get; set; }
    public NiveauCarburant? Carburant { get; set; }
    public string? ObjetsLaisses { get; set; }
    public string? Remarque { get; set; }
    public DateTimeOffset FaiteLe { get; set; }

    /// <summary>Nom du compte qui a fait l'inspection.</summary>
    public string? FaitePar { get; set; }

    public List<Degat> Degats { get; set; } = [];
    public List<PhotoInspection> Photos { get; set; } = [];

    /// <summary>Réponses aux points à vérifier à l'arrivée (extérieur, intérieur, client), surtout avant un detailing.</summary>
    public List<ReponseControle> Points { get; set; } = [];

    /// <summary>Modifiable tant que la voiture n'est pas annoncée prête : après, c'est une preuve, on n'y touche plus.</summary>
    public static bool Modifiable(EtapePassage etape) => etape is EtapePassage.Recue or EtapePassage.EnCours;
}

/// <summary>Dégât constaté à la réception.</summary>
public class Degat
{
    public ZoneVehicule Zone { get; set; }
    public TypeDegat Type { get; set; }
    public string? Note { get; set; }

    /// <summary>Point touché sur la vue 3D (repère de la voiture : x = largeur, y = hauteur, z = longueur, avant vers +z) ; null = placé sans la 3D.</summary>
    public double? X { get; set; }
    public double? Y { get; set; }
    public double? Z { get; set; }
}

/// <summary>Photo prise à la réception ; le fichier est sur le disque du serveur, sous un nom généré.</summary>
public class PhotoInspection
{
    public Guid Id { get; set; }
    public Guid InspectionId { get; set; }
    public string Fichier { get; set; } = "";
    public string TypeContenu { get; set; } = "image/jpeg";
    public long Octets { get; set; }
    public DateTimeOffset AjouteeLe { get; set; }
}
