namespace AounAuto.Domain.Catalogue;

/// <summary>Un service ou forfait du catalogue, modifiable par le gérant.</summary>
public class Service
{
    public int Id { get; set; }
    public Categorie Categorie { get; set; }
    public string Nom { get; set; } = "";

    /// <summary>Durée en minutes ; null si elle n'est pas encore connue.</summary>
    public int? DureeMinutes { get; set; }

    /// <summary>Prix en dinars TTC (3 décimales) ; null = sur devis.</summary>
    public decimal? PrixTtc { get; set; }

    public bool EstForfait { get; set; }
    public bool Actif { get; set; } = true;

    /// <summary>Ordre d'affichage dans sa catégorie.</summary>
    public int Ordre { get; set; }

    /// <summary>Prestation de l'appli à laquelle ce service appartient (<see cref="Prestations"/>) ; null = non réservable en ligne.</summary>
    public string? PrestationCle { get; set; }

    /// <summary>
    /// Vidange : la réception choisit le moteur, le technicien est guidé par sa fiche technique et un autre technicien contrôle.
    /// </summary>
    public bool Vidange { get; set; }

    public bool EstSurDevis => PrixTtc is null;
}
