using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Travail;

public enum TypeSignalement
{
    PieceManquante = 1,
    DegatConstate = 2,
    TravauxEnPlus = 3,
    PanneMateriel = 4,
    Autre = 5,
}

/// <summary>« Je suis bloqué » : le poste explique le problème, un responsable répond dans l'appli et le travail repart.</summary>
public class Signalement
{
    public const int TexteMaximum = 500;

    public Guid Id { get; private set; }
    public Guid PassageId { get; private set; }
    public TypeSignalement Type { get; private set; }
    public string Texte { get; private set; } = "";
    public string? Par { get; private set; }
    public DateTimeOffset Le { get; private set; }
    public string? Reponse { get; private set; }
    public string? ReponduPar { get; private set; }
    public DateTimeOffset? ReponduLe { get; private set; }

    private Signalement() { }

    public static Signalement Creer(Guid passageId, TypeSignalement type, string? texte, string? par, DateTimeOffset le) => new()
    {
        Id = Guid.NewGuid(), PassageId = passageId, Type = Enum.IsDefined(type) ? type : throw new ArgumentException("Choisissez le type de problème."),
        Texte = Textes.Obligatoire(texte, TexteMaximum, "Expliquez le problème"), Par = Textes.Nom(par), Le = le,
    };

    public void Repondre(string? reponse, string? par, DateTimeOffset le)
    {
        if (ReponduLe is not null)
            throw new InvalidOperationException("Ce blocage a déjà reçu une réponse.");
        Reponse = Textes.Obligatoire(reponse, TexteMaximum, "Écrivez ce que le poste doit faire");
        ReponduPar = Textes.Nom(par);
        ReponduLe = le;
    }

    public static string Libelle(TypeSignalement type) => type switch
    {
        TypeSignalement.PieceManquante => "Pièce ou produit manquant",
        TypeSignalement.DegatConstate => "Dégât constaté",
        TypeSignalement.TravauxEnPlus => "Travaux en plus à proposer au client",
        TypeSignalement.PanneMateriel => "Matériel en panne",
        _ => "Autre problème",
    };
}

public enum MomentRoutine
{
    Ouverture = 1,
    Fermeture = 2,
}

/// <summary>Une tâche de l'ouverture ou de la fermeture du garage, à cocher chaque jour ; liste modifiable par l'admin.</summary>
public class TacheRoutine
{
    public const int LibelleMaximum = 200;

    public int Id { get; private set; }
    public MomentRoutine Moment { get; private set; }
    public string Libelle { get; private set; } = "";
    public int Ordre { get; private set; }
    public bool Actif { get; private set; } = true;

    private TacheRoutine() { }

    public static TacheRoutine Creer(MomentRoutine moment, string? libelle, int ordre)
    {
        if (!Enum.IsDefined(moment))
            throw new ArgumentException("Choisissez l'ouverture ou la fermeture.");
        var tache = new TacheRoutine { Moment = moment };
        tache.Modifier(libelle, ordre, true);
        return tache;
    }

    public void Modifier(string? libelle, int ordre, bool actif)
    {
        Libelle = Textes.Obligatoire(libelle, LibelleMaximum, "Indiquez la tâche");
        Ordre = ordre;
        Actif = actif;
    }
}

/// <summary>Une tâche cochée un jour donné.</summary>
public class RoutineFaite
{
    public int TacheId { get; set; }
    public DateOnly Jour { get; set; }
    public string? Par { get; set; }
    public DateTimeOffset Le { get; set; }
}

/// <summary>
/// Absence du propriétaire : du premier au dernier jour, le remplaçant a les accès du gérant et reçoit les alertes.
/// Tout s'arrête seul le lendemain du dernier jour. Les prix, les comptes et les corrections de caisse restent à l'admin.
/// </summary>
public class AbsenceAdmin
{
    public const int DureeMaximum = 60;

    public Guid Id { get; private set; }
    public DateOnly Du { get; private set; }
    public DateOnly Au { get; private set; }
    public Guid RemplacantId { get; private set; }

    /// <summary>Un rendez-vous resté sans réponse après le délai de relance est accepté seul (son créneau est déjà réservé).</summary>
    public bool AccepterRendezVous { get; private set; }
    public bool Annulee { get; private set; }

    private AbsenceAdmin() { }

    public static AbsenceAdmin Creer(DateOnly du, DateOnly au, Guid remplacantId, bool accepterRendezVous, DateOnly aujourdhui)
    {
        if (du < aujourdhui)
            throw new ArgumentException("L'absence commence aujourd'hui au plus tôt.");
        if (au < du)
            throw new ArgumentException("Le dernier jour doit être après le premier.");
        if (au.DayNumber - du.DayNumber >= DureeMaximum)
            throw new ArgumentException($"Une absence dure {DureeMaximum} jours au maximum.");
        return new AbsenceAdmin { Id = Guid.NewGuid(), Du = du, Au = au, RemplacantId = remplacantId, AccepterRendezVous = accepterRendezVous };
    }

    /// <summary>Retour plus tôt que prévu : le remplaçant perd tout de suite ses accès.</summary>
    public void Annuler() => Annulee = true;
}

/// <summary>Une règle passée outre par un responsable (voiture annoncée prête sans contrôle), avec son motif.</summary>
public class ExceptionAtelier
{
    public const int MotifMaximum = 300;

    public Guid Id { get; private set; }
    public Guid PassageId { get; private set; }
    public string Motif { get; private set; } = "";
    public string? Par { get; private set; }
    public DateTimeOffset Le { get; private set; }

    private ExceptionAtelier() { }

    public static ExceptionAtelier Creer(Guid passageId, string? motif, string? par, DateTimeOffset le) => new()
    {
        Id = Guid.NewGuid(), PassageId = passageId, Motif = Textes.Obligatoire(motif, MotifMaximum, "Écrivez le motif"), Par = Textes.Nom(par), Le = le,
    };
}

/// <summary>
/// Un défaut trouvé au contrôle, gardé après la retouche : il sert à rappeler au poste ce qui revient souvent,
/// avant d'envoyer la voiture. Aucun nom de personne : on corrige la méthode, on ne note pas les gens.
/// </summary>
public class DefautReleve
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PassageId { get; set; }
    public TypePoste Poste { get; set; }
    public string Libelle { get; set; } = "";
    public DateTimeOffset Le { get; set; }
}
