using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Travail;

/// <summary>
/// Une étape de la méthode du garage pour un service (« Prérinçage, du toit vers le bas »).
/// La méthode est en base : l'admin ajoute, renomme ou retire des étapes sans toucher au code.
/// </summary>
public class EtapeTravail
{
    public const int SectionMaximum = 60;
    public const int LibelleMaximum = 200;
    public const int ConsigneMaximum = 400;

    public int Id { get; private set; }

    /// <summary>Service du catalogue concerné ; null = méthode générale du poste, pour les travaux sans méthode propre.</summary>
    public int? ServiceId { get; private set; }
    public TypePoste Poste { get; private set; }
    public string Section { get; private set; } = "";
    public string Libelle { get; private set; } = "";

    /// <summary>Le « comment » ou le « pourquoi », lu par quelqu'un qui débute.</summary>
    public string? Consigne { get; private set; }

    /// <summary>Étape de sécurité (serrage, niveau d'huile…) : elle ne peut pas être passée en « non concerné ».</summary>
    public bool Securite { get; private set; }
    public int Ordre { get; private set; }
    public bool Actif { get; private set; } = true;

    private EtapeTravail() { }

    public static EtapeTravail Creer(int? serviceId, TypePoste poste, string? section, string? libelle, string? consigne, bool securite, int ordre)
    {
        if (!Enum.IsDefined(poste))
            throw new ArgumentException("Poste inconnu.");
        var etape = new EtapeTravail { ServiceId = serviceId, Poste = poste };
        etape.Modifier(section, libelle, consigne, securite, ordre, true);
        return etape;
    }

    public void Modifier(string? section, string? libelle, string? consigne, bool securite, int ordre, bool actif)
    {
        Section = Textes.Obligatoire(section, SectionMaximum, "Indiquez la section");
        Libelle = Textes.Obligatoire(libelle, LibelleMaximum, "Indiquez l'étape");
        Consigne = Textes.Facultatif(consigne, ConsigneMaximum, "La consigne");
        Securite = securite;
        Ordre = ordre;
        Actif = actif;
    }

    /// <summary>Copie de l'étape avec un texte propre à une voiture ; coupé s'il dépasse la place prévue.</summary>
    public EtapeTravail Avec(string libelle, string? consigne, bool securite)
    {
        var copie = (EtapeTravail)MemberwiseClone();
        copie.Libelle = Couper(libelle, LibelleMaximum);
        copie.Consigne = consigne is null ? null : Couper(consigne, ConsigneMaximum);
        copie.Securite = securite;
        return copie;
    }

    private static string Couper(string texte, int maximum) => texte.Length <= maximum ? texte : texte[..(maximum - 1)] + "…";

    /// <summary>La méthode à suivre pour une voiture : celle de son service, sinon la méthode générale de son poste.</summary>
    public static List<EtapeTravail> PourVoiture(IEnumerable<EtapeTravail> etapes, int? serviceId, TypePoste poste)
    {
        var actives = etapes.Where(e => e.Actif).ToList();
        var duService = serviceId is null ? [] : actives.Where(e => e.ServiceId == serviceId).ToList();
        return (duService.Count > 0 ? duService : actives.Where(e => e.ServiceId is null && e.Poste == poste))
            .OrderBy(e => e.Ordre).ThenBy(e => e.Id).ToList();
    }
}

public enum StatutLigne
{
    AFaire = 0,
    Faite = 1,
    NonConcerne = 2,
}

/// <summary>
/// Une étape à cocher sur une voiture. Le texte est recopié de la méthode au début du travail : l'historique reste juste
/// si l'admin change la méthode ensuite. Une ligne par étape, pour que deux personnes puissent cocher en même temps.
/// </summary>
public class LigneTravail
{
    public const int NoteMaximum = 300;

    public Guid Id { get; private set; }
    public Guid PassageId { get; private set; }
    public int EtapeId { get; private set; }
    public string Section { get; private set; } = "";
    public string Libelle { get; private set; } = "";
    public string? Consigne { get; private set; }
    public bool Securite { get; private set; }
    public int Ordre { get; private set; }
    public StatutLigne Statut { get; private set; }
    public Guid? ParId { get; private set; }
    public string? Par { get; private set; }
    public DateTimeOffset? Le { get; private set; }
    public string? Note { get; private set; }

    private LigneTravail() { }

    public static LigneTravail Copier(Guid passageId, EtapeTravail e) => new()
    {
        Id = Guid.NewGuid(), PassageId = passageId, EtapeId = e.Id, Section = e.Section, Libelle = e.Libelle, Consigne = e.Consigne,
        Securite = e.Securite, Ordre = e.Ordre,
    };

    public void Cocher(StatutLigne statut, string? note, Guid parId, string? par, DateTimeOffset le)
    {
        if (!Enum.IsDefined(statut))
            throw new ArgumentException("Réponse inconnue.");
        var texte = Textes.Facultatif(note, NoteMaximum, "La note");
        if (statut == StatutLigne.NonConcerne && Securite)
            throw new ArgumentException("Cette étape de sécurité est obligatoire. Si elle est impossible, signalez un blocage.");
        if (statut == StatutLigne.NonConcerne && texte is null)
            throw new ArgumentException("Écrivez pourquoi cette étape ne concerne pas la voiture.");
        Note = texte;
        if (statut == Statut)
            return; // double appui : la première personne et la première heure restent
        Statut = statut;
        (ParId, Par, Le) = statut == StatutLigne.AFaire ? (null, null, null) : ((Guid?)parId, Textes.Nom(par), (DateTimeOffset?)le);
    }

    /// <summary>
    /// Beaucoup d'étapes cochées en très peu de temps : la liste a sans doute été remplie après coup.
    /// Un simple signal pour l'admin, jamais un blocage.
    /// </summary>
    public static bool CocheesTropVite(IEnumerable<LigneTravail> lignes)
    {
        var heures = lignes.Where(l => l.Le is not null).Select(l => l.Le!.Value).ToList();
        return heures.Count >= 6 && heures.Max() - heures.Min() < TimeSpan.FromMinutes(2);
    }
}

/// <summary>
/// Compte rendu d'un passage en mécanique : ce que le prochain mécanicien doit savoir sans appeler personne.
/// </summary>
public class CompteRenduMecanique
{
    public const int TexteMaximum = 1000;

    public Guid PassageId { get; private set; }
    public int Kilometrage { get; private set; }
    public string? Constat { get; private set; }
    public string TravauxFaits { get; private set; } = "";
    /// <summary>Pièces et fluides posés, avec leur référence (« Filtre à huile Mann W712/95, huile 5W30 4,5 L »).</summary>
    public string? Pieces { get; private set; }
    /// <summary>Ce qu'il faudra faire plus tard, ou que le client a refusé.</summary>
    public string? AFairePlusTard { get; private set; }
    public int? ProchainKilometrage { get; private set; }
    public DateOnly? ProchaineDate { get; private set; }
    public string? Par { get; private set; }
    public DateTimeOffset Le { get; private set; }

    private CompteRenduMecanique() { }

    public static CompteRenduMecanique Creer(Guid passageId) => new() { PassageId = passageId };

    public void Remplir(int? kilometrage, string? constat, string? travauxFaits, string? pieces, string? aFairePlusTard, int? prochainKilometrage,
        DateOnly? prochaineDate, string? par, DateTimeOffset le)
    {
        if (kilometrage is not (> 0 and <= Atelier.Inspection.KilometrageMaximum))
            throw new ArgumentException("Relevez le kilométrage au compteur.");
        if (prochainKilometrage is { } p && (p <= kilometrage || p > Atelier.Inspection.KilometrageMaximum))
            throw new ArgumentException("Le prochain entretien doit être à un kilométrage plus grand que celui du compteur.");
        TravauxFaits = Textes.Obligatoire(travauxFaits, TexteMaximum, "Écrivez les travaux faits");
        Constat = Textes.Facultatif(constat, TexteMaximum, "Le constat");
        Pieces = Textes.Facultatif(pieces, TexteMaximum, "La liste des pièces");
        AFairePlusTard = Textes.Facultatif(aFairePlusTard, TexteMaximum, "Le texte « à faire plus tard »");
        Kilometrage = kilometrage.Value;
        ProchainKilometrage = prochainKilometrage;
        ProchaineDate = prochaineDate;
        Par = Textes.Nom(par);
        Le = le;
    }
}

internal static class Textes
{
    public static string Obligatoire(string? texte, int maximum, string demande) =>
        Facultatif(texte, maximum, "Le texte") ?? throw new ArgumentException(demande + ".");

    public static string? Facultatif(string? texte, int maximum, string nom)
    {
        var net = string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();
        return net?.Length > maximum ? throw new ArgumentException($"{nom} fait {maximum} caractères au maximum.") : net;
    }

    public static string? Nom(string? nom) => string.IsNullOrWhiteSpace(nom) ? null : nom.Trim() is { Length: > 100 } n ? n[..100] : nom.Trim();
}
