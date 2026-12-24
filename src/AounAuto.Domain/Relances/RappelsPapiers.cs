namespace AounAuto.Domain.Relances;

public enum TypePapier
{
    ControleTechnique = 1,
    Assurance = 2,
}

/// <summary>Rappel d'un papier de la voiture. Une ligne par voiture, papier et date : le client n'est prévenu qu'une fois par échéance.</summary>
public class RappelPapier
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VehiculeId { get; set; }
    public TypePapier Type { get; set; }
    public DateOnly Echeance { get; set; }
    public EtatRelance Etat { get; set; }
    public DateTimeOffset Le { get; set; }

    /// <summary>Qui a envoyé ou classé ; null = envoi automatique du matin.</summary>
    public string? Par { get; set; }
    public string? Resultat { get; set; }

    public bool Echoue(DateTimeOffset maintenant) => RelanceEntretien.EnvoiEchoue(Etat, Resultat, Le, maintenant);
}

public static class Papiers
{
    /// <summary>Au-delà, c'est une faute de frappe sur l'année.</summary>
    public const int AnneesMaximum = 5;

    /// <summary>Une date passée ne sert à rien : on demande la prochaine.</summary>
    public static bool DateValide(DateOnly? date, DateOnly aujourdhui) => date is not { } d || (d >= aujourdhui && d <= aujourdhui.AddYears(AnneesMaximum));

    public static string Nom(TypePapier type) => type == TypePapier.Assurance ? "assurance" : "contrôle technique";
}
