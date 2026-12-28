using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;

namespace AounAuto.Domain.Atelier;

/// <summary>Voiture d'un client, reconnue par son immatriculation.</summary>
public class Vehicule
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public string Immatriculation { get; set; } = "";
    public string? Modele { get; set; }

    /// <summary>Taille de carrosserie : le prix des prestations en dépend. Null = pas encore renseignée.</summary>
    public int? CategorieVehiculeId { get; set; }
    public Catalogue.CategorieVehicule? Categorie { get; set; }

    /// <summary>Modèle de référence reconnu (photo d'illustration), facultatif.</summary>
    public int? ModeleVehiculeId { get; set; }
    public Catalogue.ModeleVehicule? ModeleReference { get; set; }

    /// <summary>Couleur de carrosserie, une clé de <see cref="CouleursVehicule"/> ; null = pas encore notée.</summary>
    public string? Couleur { get; set; }
}

/// <summary>Couleurs proposées à la réception (la vue 3D de l'inspection prend cette teinte).</summary>
public static class CouleursVehicule
{
    public static readonly IReadOnlyList<(string Cle, string Nom, string Hex)> Toutes =
    [
        ("blanc", "Blanc", "#F4F5F7"), ("noir", "Noir", "#16181D"), ("gris", "Gris", "#6B7280"), ("argent", "Argent", "#C0C4CA"),
        ("bleu", "Bleu", "#1D4ED8"), ("rouge", "Rouge", "#B91C1C"), ("vert", "Vert", "#166534"), ("beige", "Beige", "#D6C7A1"),
        ("marron", "Marron", "#6B4226"), ("jaune", "Jaune", "#EAB308"), ("orange", "Orange", "#EA580C"),
    ];

    public static bool Existe(string? cle) => cle is null || Toutes.Any(c => c.Cle == cle);
}

public enum EtapePassage
{
    Recue = 1,
    EnCours = 2,
    Prete = 3,
    Payee = 4,
}

/// <summary>Une visite d'une voiture au garage, de la réception au paiement.</summary>
public class Passage
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public Guid VehiculeId { get; set; }
    public Vehicule Vehicule { get; set; } = null!;
    public string Travaux { get; set; } = "";

    /// <summary>Service du catalogue choisi à l'arrivée (null = travaux écrits à la main).</summary>
    public int? ServiceId { get; set; }
    public EtapePassage Etape { get; set; } = EtapePassage.Recue;
    public decimal? MontantTtc { get; set; }

    /// <summary>Poste occupé tant que la voiture est reçue ou en cours.</summary>
    public TypePoste Poste { get; set; } = TypePoste.Lavage;

    public DateTimeOffset RecueLe { get; set; }

    /// <summary>Fin estimée par le gérant : le poste est occupé jusque-là.</summary>
    public DateTimeOffset FinPrevueLe { get; set; }
    public DateTimeOffset? PreteLe { get; set; }
    public DateTimeOffset? PayeeLe { get; set; }

    /// <summary>Montant avant l'avantage utilisé (null si aucun avantage).</summary>
    public decimal? MontantAvantRemise { get; set; }

    /// <summary>Bon utilisé sur ce passage (un seul avantage par passage).</summary>
    public Guid? BonId { get; set; }

    /// <summary>Rendez-vous validé pour lequel la voiture est arrivée : il n'occupe plus le poste, la voiture l'occupe à sa place.</summary>
    public Guid? RendezVousId { get; set; }

    /// <summary>Les produits de la fiche de consommation n'ont pas pu sortir du stock : à faire à la main (bouton « Produits »).</summary>
    public bool StockNonSorti { get; set; }
}

public static class EtapesFrancais
{
    public static string Nom(EtapePassage etape) => etape switch
    {
        EtapePassage.Recue => "reçue",
        EtapePassage.EnCours => "en cours",
        EtapePassage.Prete => "prête",
        EtapePassage.Payee => "payée",
        _ => etape.ToString(),
    };
}
