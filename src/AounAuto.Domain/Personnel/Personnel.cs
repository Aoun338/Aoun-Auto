using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Personnel;

/// <summary>
/// Une personne de l'équipe (laveur, préparateur, mécanicien…). Ce n'est pas un compte de connexion :
/// la plupart des employés n'utilisent pas l'appli. Le salaire n'est visible que par l'admin.
/// </summary>
public class Employe
{
    public const int NomMaximum = 100;
    public const int NoteMaximum = 500;

    public Guid Id { get; private set; }
    public string Nom { get; private set; } = "";
    public string? Telephone { get; private set; }

    /// <summary>Postes où la personne sait travailler (au moins un).</summary>
    public TypePoste[] Postes { get; private set; } = [];

    /// <summary>Salaire mensuel en dinars, facultatif. Réservé à l'admin.</summary>
    public decimal? SalaireMensuel { get; private set; }

    public DateOnly? EmbaucheLe { get; private set; }
    public string? Note { get; private set; }
    public bool Actif { get; private set; } = true;
    public DateTimeOffset CreeLe { get; private set; }

    private Employe() { }

    public static Employe Creer(string? nom, string? telephone, IEnumerable<TypePoste>? postes, decimal? salaireMensuel,
        DateOnly? embaucheLe, string? note, DateTimeOffset le)
    {
        var employe = new Employe { Id = Guid.NewGuid(), CreeLe = le };
        employe.Modifier(nom, telephone, postes, salaireMensuel, embaucheLe, note);
        return employe;
    }

    public void Modifier(string? nom, string? telephone, IEnumerable<TypePoste>? postes, decimal? salaireMensuel,
        DateOnly? embaucheLe, string? note)
    {
        if (string.IsNullOrWhiteSpace(nom))
            throw new ArgumentException("Indiquez le nom de la personne.");
        if (nom.Trim().Length > NomMaximum)
            throw new ArgumentException($"Le nom fait {NomMaximum} caractères au maximum.");

        string? numero = null;
        if (!string.IsNullOrWhiteSpace(telephone) && !NumeroTelephone.TryNormaliser(telephone, out numero))
            throw new ArgumentException("Numéro de téléphone tunisien invalide.");

        var liste = (postes ?? []).Distinct().Order().ToArray();
        if (liste.Length == 0)
            throw new ArgumentException("Choisissez au moins un poste : lavage, detailing ou mécanique.");
        if (liste.Any(p => !Enum.IsDefined(p)))
            throw new ArgumentException("Poste inconnu.");

        if (salaireMensuel is < 0)
            throw new ArgumentException("Le salaire ne peut pas être négatif.");
        if (note?.Trim().Length > NoteMaximum)
            throw new ArgumentException($"La note fait {NoteMaximum} caractères au maximum.");

        Nom = nom.Trim();
        Telephone = numero;
        Postes = liste;
        SalaireMensuel = salaireMensuel is { } s ? Math.Round(s, 3, MidpointRounding.AwayFromZero) : null;
        EmbaucheLe = embaucheLe;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    /// <summary>Un employé parti n'est pas supprimé : son historique de présence reste.</summary>
    public void ChangerActif(bool actif) => Actif = actif;

    public bool SaitTravaillerA(TypePoste poste) => Postes.Contains(poste);
}

/// <summary>Ce qui est prévu pour un employé un jour donné : son poste et ses heures. Pas de ligne = repos.</summary>
public class CreneauPlanning
{
    public Guid EmployeId { get; private set; }
    public DateOnly Jour { get; private set; }
    public TypePoste Poste { get; private set; }
    public TimeOnly Debut { get; private set; }
    public TimeOnly Fin { get; private set; }

    private CreneauPlanning() { }

    public static CreneauPlanning Creer(Employe employe, DateOnly jour, TypePoste poste, TimeOnly debut, TimeOnly fin)
    {
        var creneau = new CreneauPlanning { EmployeId = employe.Id, Jour = jour };
        creneau.Modifier(employe, poste, debut, fin);
        return creneau;
    }

    public void Modifier(Employe employe, TypePoste poste, TimeOnly debut, TimeOnly fin)
    {
        Verifier(employe, poste, debut, fin);
        Poste = poste;
        Debut = debut;
        Fin = fin;
    }

    public static void Verifier(Employe employe, TypePoste poste, TimeOnly debut, TimeOnly fin)
    {
        if (!employe.Actif)
            throw new ArgumentException($"{employe.Nom} ne fait plus partie de l'équipe.");
        if (!Enum.IsDefined(poste))
            throw new ArgumentException("Choisissez le poste : lavage, detailing ou mécanique.");
        if (!employe.SaitTravaillerA(poste))
            throw new ArgumentException($"{employe.Nom} n'est pas prévu au poste {NomsPostes.Nom(poste)} : modifiez sa fiche d'abord.");
        if (fin <= debut)
            throw new ArgumentException("L'heure de fin doit être après l'heure de début.");
    }

    public TimeSpan Duree => Fin - Debut;
}

public enum StatutPresence
{
    Present = 1,
    Retard = 2,
    Absent = 3,
    Conge = 4,
    Malade = 5,
}

/// <summary>Ce qui s'est vraiment passé un jour : noté par le gérant (ou l'admin) le jour même.</summary>
public class Presence
{
    public const int NoteMaximum = 200;

    public Guid EmployeId { get; private set; }
    public DateOnly Jour { get; private set; }
    public StatutPresence Statut { get; private set; }
    public TimeOnly? Arrivee { get; private set; }
    public TimeOnly? Depart { get; private set; }
    public string? Note { get; private set; }
    public Guid NoteePar { get; private set; }
    public DateTimeOffset NoteeLe { get; private set; }

    private Presence() { }

    public static Presence Creer(Guid employeId, DateOnly jour, StatutPresence statut, TimeOnly? arrivee, TimeOnly? depart, string? note,
        Guid par, DateTimeOffset le)
    {
        var presence = new Presence { EmployeId = employeId, Jour = jour };
        presence.Modifier(statut, arrivee, depart, note, par, le);
        return presence;
    }

    public void Modifier(StatutPresence statut, TimeOnly? arrivee, TimeOnly? depart, string? note, Guid par, DateTimeOffset le)
    {
        if (!Enum.IsDefined(statut))
            throw new ArgumentException("Statut de présence inconnu.");
        var travaille = statut is StatutPresence.Present or StatutPresence.Retard;
        if (!travaille && (arrivee is not null || depart is not null))
            throw new ArgumentException("Pas d'heure d'arrivée ni de départ pour une absence.");
        if (arrivee is { } a && depart is { } d && d <= a)
            throw new ArgumentException("L'heure de départ doit être après l'heure d'arrivée.");
        if (note?.Trim().Length > NoteMaximum)
            throw new ArgumentException($"La note fait {NoteMaximum} caractères au maximum.");

        Statut = statut;
        Arrivee = arrivee;
        Depart = depart;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        NoteePar = par;
        NoteeLe = le;
    }

    public bool ATravaille => Statut is StatutPresence.Present or StatutPresence.Retard;
}

public static class NomsPostes
{
    public static string Nom(TypePoste poste) => poste switch
    {
        TypePoste.Lavage => "lavage",
        TypePoste.Detailing => "detailing",
        TypePoste.Mecanique => "mécanique",
        _ => poste.ToString(),
    };
}

/// <summary>Bilan d'un mois pour un employé (paie, absences) : calculé à partir du planning et des présences.</summary>
public sealed record BilanMois(int JoursPrevus, int JoursTravailles, int Retards, int Absences, int Conges, int Maladies, int NonNotes,
    double HeuresPrevues);

public static class CalculPersonnel
{
    /// <param name="jusquA">Dernier jour compté pour « non noté » (aujourd'hui) : les jours à venir ne sont pas encore en retard.</param>
    public static BilanMois Bilan(IReadOnlyCollection<CreneauPlanning> creneaux, IReadOnlyCollection<Presence> presences, DateOnly jusquA)
    {
        var parJour = presences.ToDictionary(p => p.Jour);
        var nonNotes = creneaux.Count(c => c.Jour <= jusquA && !parJour.ContainsKey(c.Jour));
        return new BilanMois(
            JoursPrevus: creneaux.Count,
            JoursTravailles: presences.Count(p => p.ATravaille),
            Retards: presences.Count(p => p.Statut == StatutPresence.Retard),
            Absences: presences.Count(p => p.Statut == StatutPresence.Absent),
            Conges: presences.Count(p => p.Statut == StatutPresence.Conge),
            Maladies: presences.Count(p => p.Statut == StatutPresence.Malade),
            NonNotes: nonNotes,
            HeuresPrevues: Math.Round(creneaux.Sum(c => c.Duree.TotalHours), 2));
    }

    /// <summary>Lundi de la semaine qui contient ce jour.</summary>
    public static DateOnly Lundi(DateOnly jour) => jour.AddDays(-(((int)jour.DayOfWeek + 6) % 7));
}
