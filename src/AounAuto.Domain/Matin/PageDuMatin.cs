using System.Globalization;
using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Matin;

/// <summary>Ce qu'une décision du jour demande au gérant. L'ordre donne la priorité (la plus urgente d'abord).</summary>
public enum SorteDecision
{
    /// <summary>Un poste est bloqué et attend une réponse pour continuer.</summary>
    PosteBloque = 0,
    /// <summary>Une demande de rendez-vous pour aujourd'hui attend une réponse.</summary>
    RdvAujourdhui = 1,
    /// <summary>Une voiture devait être finie et n'est pas prête.</summary>
    VoitureEnRetard = 2,
    /// <summary>Un travail d'aujourd'hui n'a personne pour le faire (absence, équipe déjà occupée).</summary>
    SansPersonne = 3,
    /// <summary>Des clients attendent une réponse du gérant sur WhatsApp.</summary>
    MessagesATraiter = 4,
    /// <summary>Une demande de rendez-vous (autre jour) attend une réponse.</summary>
    RdvAValider = 5,
    /// <summary>Un client dont la demande a été refusée attend l'appel du gérant.</summary>
    ClientARappeler = 6,
    /// <summary>Des voitures sont prêtes et pas encore payées.</summary>
    AEncaisser = 7,
    /// <summary>Des clients ont un entretien qui arrive à échéance.</summary>
    EntretiensARappeler = 8,
}

/// <summary>
/// Une décision proposée sur la page du matin. <paramref name="Lien"/> ouvre l'écran où la prendre ;
/// <paramref name="RdvId"/> permet de valider ou refuser une demande sans quitter la page.
/// </summary>
public sealed record DecisionDuJour(SorteDecision Sorte, string Texte, string Action, string Lien, Guid? RdvId = null, DateTimeOffset? Depuis = null);

/// <summary>Règles de la page du matin, sans base de données (testables seules).</summary>
public static class PageDuMatin
{
    /// <summary>La page montre au plus deux décisions : celles qui ne peuvent pas attendre.</summary>
    public const int NombreDecisions = 2;

    private static readonly string[] Mois =
        ["janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre"];

    /// <summary>Les décisions les plus urgentes : par sorte, puis la plus ancienne d'abord ; une seule par sorte tant qu'il y a le choix.</summary>
    public static List<DecisionDuJour> Choisir(IEnumerable<DecisionDuJour> candidates, int nombre = NombreDecisions)
    {
        var triees = candidates.OrderBy(d => d.Sorte).ThenBy(d => d.Depuis ?? DateTimeOffset.MaxValue).ToList();
        var choisies = triees.GroupBy(d => d.Sorte).Select(g => g.First()).Take(nombre).ToList();
        // Moins de sortes que de places : on complète avec les suivantes, dans l'ordre.
        choisies.AddRange(triees.Except(choisies).Take(nombre - choisies.Count));
        return choisies.OrderBy(d => d.Sorte).ThenBy(d => d.Depuis ?? DateTimeOffset.MaxValue).ToList();
    }

    /// <summary>« Jeudi 11 décembre ».</summary>
    public static string Date(DateOnly jour) => $"{JoursFrancais.Nom(jour.DayOfWeek)} {jour.Day} {Mois[jour.Month - 1]}";

    /// <summary>« ouvert 8 h – 18 h », « ouvert 8 h 30 – 18 h » ou « fermé aujourd'hui ».</summary>
    public static string Horaires(ReglagesGarage reglages, DateOnly jour) =>
        reglages.JoursFermeture.Contains(jour.DayOfWeek)
            ? "fermé aujourd'hui"
            : $"ouvert {Heure(reglages.Ouverture)} – {Heure(reglages.Fermeture)}";

    /// <summary>« 8 h », « 8 h 30 ».</summary>
    public static string Heure(TimeOnly heure) =>
        heure.Minute == 0 ? $"{heure.Hour} h" : $"{heure.Hour} h {heure.Minute.ToString("00", CultureInfo.InvariantCulture)}";

    /// <summary>Montant en dinars, 3 décimales (« 240,000 DT »).</summary>
    public static string Montant(decimal montant) =>
        montant.ToString("0.000", CultureInfo.InvariantCulture).Replace('.', ',') + " DT";
}
