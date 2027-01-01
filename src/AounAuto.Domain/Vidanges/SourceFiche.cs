using AounAuto.Domain.Travail;

namespace AounAuto.Domain.Vidanges;

public enum DonneeFiche
{
    Litres = 1,
    Viscosite = 2,
    Norme = 3,
    FiltreHuile = 4,
    CoupleBouchon = 5,
    CoupleFiltre = 6,
    FiltreAir = 7,
    FiltreHabitacle = 8,
    FiltreCarburant = 9,
}

/// <summary>D'où vient une valeur : c'est ce qui dit si on peut s'y fier.</summary>
public enum NiveauSource
{
    /// <summary>Notice ou document du constructeur, pour cette voiture. Pour un filtre : catalogue du fabricant du filtre.</summary>
    Constructeur = 1,
    /// <summary>Document du constructeur, même moteur mais dans une autre voiture : le carter peut être différent.</summary>
    MemeMoteur = 2,
    /// <summary>Vendeur de pièces, blog, forum.</summary>
    NonOfficiel = 3,
}

/// <summary>Une valeur lue quelque part : ce que la source dit, et le lien pour aller relire.</summary>
public class SourceFiche
{
    public int Id { get; private set; }
    public int FicheMoteurId { get; private set; }
    public DonneeFiche Donnee { get; private set; }
    /// <summary>La valeur telle que la source la donne (« 3,75 L »).</summary>
    public string Valeur { get; private set; } = "";
    /// <summary>« Notice Peugeot 208 (2016) ».</summary>
    public string Nom { get; private set; } = "";
    public string? Lien { get; private set; }
    public NiveauSource Niveau { get; private set; }

    private SourceFiche() { }

    public static SourceFiche Creer(DonneeFiche donnee, string? valeur, string? nom, string? lien, NiveauSource niveau)
    {
        if (!Enum.IsDefined(donnee) || !Enum.IsDefined(niveau))
            throw new ArgumentException("Source inconnue.");
        // Le lien est cliquable dans l'appli : seulement une adresse web.
        if (lien is not null && !(Uri.TryCreate(lien, UriKind.Absolute, out var u) && u.Scheme is "https" or "http"))
            throw new ArgumentException("Le lien d'une source doit être une adresse web.");
        return new SourceFiche
        {
            Donnee = donnee,
            Valeur = Textes.Obligatoire(valeur, 120, "Indiquez la valeur lue"),
            Nom = Textes.Obligatoire(nom, 160, "Indiquez le nom de la source"),
            Lien = Textes.Facultatif(lien, 600, "Le lien"),
            Niveau = niveau,
        };
    }
}
