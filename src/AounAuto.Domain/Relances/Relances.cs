namespace AounAuto.Domain.Relances;

/// <summary>Au bout de combien de mois rappeler une prestation, quand le compte rendu ne donne pas de prochaine échéance.</summary>
public class RythmeEntretien
{
    public const int MoisMaximum = 60;

    public int ServiceId { get; set; }
    public int Mois { get; set; }
}

public enum EtatRelance
{
    /// <summary>Message envoyé (ou tenté : voir <see cref="RelanceEntretien.Resultat"/>).</summary>
    Envoyee = 1,
    /// <summary>Le garage a appelé le client lui-même.</summary>
    Appelee = 2,
    /// <summary>Pas de rappel pour cette échéance.</summary>
    Ignoree = 3,
}

/// <summary>Ce qui a été fait pour une échéance. Une seule ligne par passage d'origine : le client n'est jamais relancé deux fois pour la même.</summary>
public class RelanceEntretien
{
    public const string EnCours = "en cours";
    public const int ResultatMaximum = 300;

    /// <summary>Au-delà, un envoi « en cours » est considéré comme interrompu (arrêt du serveur) : il peut être refait.</summary>
    public static readonly TimeSpan Interrompu = TimeSpan.FromMinutes(10);

    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Le passage qui a donné l'échéance (la dernière vidange, par exemple).</summary>
    public Guid PassageId { get; set; }
    public Guid ClientId { get; set; }
    public Guid VehiculeId { get; set; }
    public int? ServiceId { get; set; }
    public DateOnly? Echeance { get; set; }
    public EtatRelance Etat { get; set; }
    public DateTimeOffset Le { get; set; }

    /// <summary>Qui a envoyé ou classé ; null = envoi automatique du matin.</summary>
    public string? Par { get; set; }
    public string? Resultat { get; set; }

    /// <summary>Créneau proposé au client. Il n'est pas réservé tant que le client n'a pas répondu.</summary>
    public DateTimeOffset? CreneauPropose { get; set; }

    public bool Echouee(DateTimeOffset maintenant) => EnvoiEchoue(Etat, Resultat, Le, maintenant);

    internal static bool EnvoiEchoue(EtatRelance etat, string? resultat, DateTimeOffset le, DateTimeOffset maintenant) => etat == EtatRelance.Envoyee
        && (resultat?.StartsWith("échec", StringComparison.Ordinal) == true || (resultat == EnCours && le < maintenant - Interrompu));
}

public enum SourceEcheance
{
    /// <summary>Date notée par le mécanicien.</summary>
    DateNotee = 1,
    /// <summary>Kilométrage noté par le mécanicien, converti en date d'après les relevés de la voiture.</summary>
    Kilometrage = 2,
    /// <summary>Rythme de la prestation réglé par l'admin.</summary>
    Rythme = 3,
}

/// <summary>Kilométrage lu au compteur un jour donné (état des lieux ou compte rendu).</summary>
public readonly record struct Releve(DateOnly Le, int Kilometrage);

public sealed record Echeance(DateOnly? Date, SourceEcheance Source);

public static class CalculEcheance
{
    /// <summary>Deux relevés trop proches donneraient une moyenne fausse.</summary>
    public const int JoursMinimumEntreReleves = 30;

    /// <summary>
    /// Prochaine échéance d'un passage : la première de la date notée et du kilométrage noté ; sinon le rythme de la prestation.
    /// Null si rien n'est prévu. Date null : un kilométrage est noté, mais rien ne permet de savoir quand il sera atteint.
    /// </summary>
    public static Echeance? Pour(DateOnly fait, DateOnly? prochaineDate, int? prochainKilometrage, IReadOnlyCollection<Releve> releves, int? rythmeMois)
    {
        var parKilometrage = prochainKilometrage is { } km ? DateDuKilometrage(km, releves) : null;
        if (prochaineDate is { } date)
            return parKilometrage < date ? new Echeance(parKilometrage, SourceEcheance.Kilometrage) : new Echeance(date, SourceEcheance.DateNotee);
        if (parKilometrage is not null)
            return new Echeance(parKilometrage, SourceEcheance.Kilometrage);
        if (rythmeMois is { } mois)
            return new Echeance(fait.AddMonths(mois), SourceEcheance.Rythme);
        return prochainKilometrage is null ? null : new Echeance(null, SourceEcheance.Kilometrage);
    }

    /// <summary>Jour où la voiture atteindra ce kilométrage si elle roule comme jusqu'ici ; null si les relevés ne suffisent pas.</summary>
    public static DateOnly? DateDuKilometrage(int cible, IReadOnlyCollection<Releve> releves)
    {
        if (releves.Count < 2)
            return null;
        var premier = releves.OrderBy(r => r.Le).ThenBy(r => r.Kilometrage).First();
        var dernier = releves.OrderBy(r => r.Le).ThenBy(r => r.Kilometrage).Last();
        if (cible <= dernier.Kilometrage)
            return dernier.Le;
        var jours = dernier.Le.DayNumber - premier.Le.DayNumber;
        var parcourus = dernier.Kilometrage - premier.Kilometrage;
        if (jours < JoursMinimumEntreReleves || parcourus <= 0)
            return null;
        var reste = (double)(cible - dernier.Kilometrage) * jours / parcourus;
        return reste > 3650 ? null : dernier.Le.AddDays((int)Math.Round(reste));
    }

    /// <summary>« Vidange + filtres (main d'œuvre, hors pièces) » devient « Vidange + filtres » dans un message au client.</summary>
    public static string NomCourt(string? service)
    {
        if (string.IsNullOrWhiteSpace(service))
            return "Entretien";
        var parenthese = service.IndexOf('(');
        return (parenthese > 0 ? service[..parenthese] : service).Trim();
    }
}
