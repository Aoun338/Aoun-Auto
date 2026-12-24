using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Planning;

/// <summary>Qui s'occupe d'un rendez-vous validé ou d'une voiture à l'atelier.</summary>
public class Affectation
{
    public const int NoteMaximum = 200;

    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Le rendez-vous, tant que la voiture n'est pas arrivée ; ensuite l'affectation suit la voiture.</summary>
    public Guid? RdvId { get; set; }
    public Guid? PassageId { get; set; }
    public Guid EmployeId { get; set; }

    /// <summary>Choisie par une personne : l'appli n'y touche pas tant que l'employé est là.</summary>
    public bool Manuelle { get; set; }
    public string? Par { get; set; }
    public DateTimeOffset Le { get; set; }

    /// <summary>Pourquoi l'appli a changé la personne (« Karim est absent »).</summary>
    public string? Note { get; set; }
}

/// <summary>Un travail de la journée à confier à quelqu'un.</summary>
/// <param name="DejaLa">Voiture à l'atelier : une personne peut en avoir plusieurs, elle les fait l'une après l'autre.</param>
public sealed record TravailAPlacer(Guid Id, TypePoste Poste, DateTimeOffset Debut, DateTimeOffset Fin, Guid? EmployeActuel = null, bool Manuelle = false,
    bool DejaLa = false);

/// <summary>Une personne prévue ce jour-là et pas notée absente, avec ses heures.</summary>
public sealed record Disponible(Guid Id, string Nom, IReadOnlyCollection<TypePoste> Postes, TypePoste PostePrevu, DateTimeOffset Debut, DateTimeOffset Fin);

public enum ManqueEquipe
{
    /// <summary>Personne de présent ne sait travailler à ce poste à cette heure.</summary>
    PersonneAuPoste = 1,
    /// <summary>Les personnes capables ont déjà une voiture à cette heure.</summary>
    TousOccupes = 2,
}

public sealed record Placement(Guid TravailId, Guid? EmployeId, ManqueEquipe? Manque);

/// <summary>
/// Répartit les voitures d'une journée. Une personne n'a jamais deux rendez-vous en même temps. Ce qui est déjà décidé reste
/// en place tant que c'est possible : l'équipe ne voit pas le planning changer sans raison.
/// </summary>
public static class RepartitionAtelier
{
    public static List<Placement> Repartir(IReadOnlyCollection<TravailAPlacer> travaux, IReadOnlyCollection<Disponible> equipe)
    {
        var parId = equipe.ToDictionary(e => e.Id);
        var pris = equipe.ToDictionary(e => e.Id, _ => new List<TravailAPlacer>());
        var placements = new Dictionary<Guid, Placement>();

        void Confier(TravailAPlacer t, Guid employe)
        {
            pris[employe].Add(t);
            placements[t.Id] = new Placement(t.Id, employe, null);
        }

        var ordre = travaux.OrderBy(t => t.Debut).ThenBy(t => t.Id).ToList();
        // 1. Les choix d'une personne : gardés même s'ils se chevauchent, tant que l'employé est là et connaît le poste.
        foreach (var t in ordre.Where(t => t.Manuelle && t.EmployeActuel is { } id && parId.TryGetValue(id, out var e) && e.Postes.Contains(t.Poste)))
            Confier(t, t.EmployeActuel!.Value);
        // 2. Ce que l'appli avait déjà réparti, si c'est encore possible.
        foreach (var t in ordre.Where(t => !placements.ContainsKey(t.Id) && t.EmployeActuel is not null))
            if (parId.TryGetValue(t.EmployeActuel!.Value, out var e) && Capable(e, t) && Libre(pris[e.Id], t))
                Confier(t, e.Id);
        // 3. Le reste : d'abord quelqu'un du poste, qui peut finir avant de partir, puis le moins chargé.
        foreach (var t in ordre.Where(t => !placements.ContainsKey(t.Id)))
        {
            var capables = equipe.Where(e => Capable(e, t)).ToList();
            var choisi = capables.Where(e => Libre(pris[e.Id], t))
                .OrderBy(e => e.PostePrevu == t.Poste ? 0 : 1)
                .ThenBy(e => e.Fin >= t.Fin ? 0 : 1)
                .ThenBy(e => pris[e.Id].Sum(p => (p.Fin - p.Debut).TotalMinutes))
                .ThenBy(e => e.Nom, StringComparer.Ordinal).ThenBy(e => e.Id)
                .FirstOrDefault();
            if (choisi is not null)
                Confier(t, choisi.Id);
            else
                placements[t.Id] = new Placement(t.Id, null, capables.Count == 0 ? ManqueEquipe.PersonneAuPoste : ManqueEquipe.TousOccupes);
        }
        return ordre.Select(t => placements[t.Id]).ToList();
    }

    /// <summary>Connaît le poste et est là quand le travail commence.</summary>
    private static bool Capable(Disponible e, TravailAPlacer t) => e.Postes.Contains(t.Poste) && e.Debut <= t.Debut && t.Debut < e.Fin;

    private static bool Libre(List<TravailAPlacer> pris, TravailAPlacer t) => !pris.Any(p => !(p.DejaLa && t.DejaLa) && p.Debut < t.Fin && p.Fin > t.Debut);
}
