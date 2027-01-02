using AounAuto.Domain.Achats;

namespace AounAuto.Domain.Machines;

public sealed record SaisieMachine(string? Nom, string? Emplacement, string? Marque, string? NumeroSerie, DateOnly? MiseEnServiceLe,
    DateOnly? GarantieJusquau, decimal? PrixAchat, string? Technicien1, string? Telephone1, string? Technicien2, string? Telephone2,
    string? Note, bool Active = true);

/// <summary>Une machine du garage (pompe, haute pression, adoucisseur…). Une machine remplacée est désactivée, jamais supprimée.</summary>
public class Machine
{
    public const int NomMaximum = 80;
    public const int TexteMaximum = 80;
    public const int TelephoneMaximum = 30;
    public const int NoteMaximum = 500;

    public Guid Id { get; private set; }
    public string Nom { get; private set; } = "";
    public string? Emplacement { get; private set; }
    public string? Marque { get; private set; }
    public string? NumeroSerie { get; private set; }
    public DateOnly? MiseEnServiceLe { get; private set; }
    public DateOnly? GarantieJusquau { get; private set; }

    /// <summary>Prix payé pour la machine, à comparer au coût des réparations. Montré seulement à ceux qui voient les coûts.</summary>
    public decimal? PrixAchat { get; private set; }
    public string? Technicien1 { get; private set; }
    public string? Telephone1 { get; private set; }
    public string? Technicien2 { get; private set; }
    public string? Telephone2 { get; private set; }
    public string? Note { get; private set; }
    public Guid? PhotoId { get; set; }
    public Guid? NoticeId { get; set; }
    public bool Active { get; private set; } = true;
    public DateTimeOffset CreeLe { get; private set; }

    private Machine() { }

    public static Machine Creer(SaisieMachine s, DateTimeOffset le)
    {
        var m = new Machine { Id = Guid.NewGuid(), CreeLe = le };
        m.Modifier(s);
        return m;
    }

    public void Modifier(SaisieMachine s)
    {
        if (s.PrixAchat is < 0 or > 1_000_000)
            throw new ArgumentException("Vérifiez le prix d'achat de la machine.");
        Nom = Texte.Obligatoire(s.Nom, NomMaximum, "Indiquez le nom de la machine.", "Le nom");
        Emplacement = Texte.Facultatif(s.Emplacement, TexteMaximum, "L'emplacement");
        Marque = Texte.Facultatif(s.Marque, TexteMaximum, "La marque");
        NumeroSerie = Texte.Facultatif(s.NumeroSerie, TexteMaximum, "Le numéro de série");
        MiseEnServiceLe = s.MiseEnServiceLe;
        GarantieJusquau = s.GarantieJusquau;
        PrixAchat = s.PrixAchat is { } p ? Arrondi.Dinars(p) : null;
        Technicien1 = Texte.Facultatif(s.Technicien1, TexteMaximum, "Le nom du technicien");
        Telephone1 = Texte.Facultatif(s.Telephone1, TelephoneMaximum, "Le téléphone");
        Technicien2 = Texte.Facultatif(s.Technicien2, TexteMaximum, "Le nom du technicien");
        Telephone2 = Texte.Facultatif(s.Telephone2, TelephoneMaximum, "Le téléphone");
        Note = Texte.Facultatif(s.Note, NoteMaximum, "La note");
        Active = s.Active;
    }
}

public enum UniteFrequence
{
    Jour = 1,
    Semaine = 2,
    Mois = 3,
}

/// <summary>Qui fait le geste. L'ordre est celui de l'écran.</summary>
public enum FaitPar
{
    Equipe = 1,
    Technicien = 2,
}

public enum MomentJournee
{
    Ouverture = 1,
    Fermeture = 2,
}

public enum EtatTache
{
    AVenir = 1,
    Bientot = 2,
    AFaire = 3,
    EnRetard = 4,
}

public sealed record SaisieTacheEntretien(string? Libelle, string? Consigne, FaitPar FaitPar, int Nombre, UniteFrequence Unite,
    MomentJournee? Moment = null, string? Mesure = null, string? UniteMesure = null, decimal? MesureMin = null, decimal? MesureMax = null,
    int? ApresVoitures = null, DateOnly? Prochaine = null, bool Active = true);

/// <summary>Un geste d'entretien qui revient : tous les jours, toutes les 2 semaines, tous les 12 mois…</summary>
public class TacheEntretien
{
    public const int LibelleMaximum = 120;
    public const int ConsigneMaximum = 300;
    public const int MesureMaximum = 30;

    /// <summary>Un geste quotidien oublié hier ne se rattrape pas : il devient « en retard » après 3 jours sans personne.</summary>
    private const int JoursOubli = 3;

    public Guid Id { get; private set; }
    public Guid MachineId { get; private set; }
    public string Libelle { get; private set; } = "";
    public string? Consigne { get; private set; }
    public FaitPar FaitPar { get; private set; }
    public int Nombre { get; private set; } = 1;
    public UniteFrequence Unite { get; private set; }

    /// <summary>Pour un geste quotidien : à l'ouverture ou à la fermeture.</summary>
    public MomentJournee? Moment { get; private set; }

    /// <summary>Valeur à relever (« Pression »), obligatoire pour cocher le geste ; null = pas de mesure.</summary>
    public string? Mesure { get; private set; }
    public string? UniteMesure { get; private set; }
    public decimal? MesureMin { get; private set; }
    public decimal? MesureMax { get; private set; }

    /// <summary>À faire aussi après ce nombre de voitures, si la date n'est pas encore arrivée.</summary>
    public int? ApresVoitures { get; private set; }
    public DateOnly Prochaine { get; private set; }
    public bool Active { get; private set; } = true;
    public DateTimeOffset CreeLe { get; private set; }

    /// <summary>Échéance pour laquelle l'admin a déjà reçu l'alerte de retard : une seule alerte par retard.</summary>
    public DateOnly? RetardAnnonce { get; set; }

    public bool Quotidienne => Unite == UniteFrequence.Jour && Nombre == 1;

    private TacheEntretien() { }

    public static TacheEntretien Creer(Guid machineId, SaisieTacheEntretien s, DateOnly jour, DateTimeOffset le)
    {
        var t = new TacheEntretien { Id = Guid.NewGuid(), MachineId = machineId, CreeLe = le };
        t.Modifier(s);
        // Un geste quotidien commence tout de suite ; les autres après une première période, sauf date choisie.
        t.Prochaine = s.Prochaine ?? (t.Quotidienne ? jour : t.Apres(jour));
        return t;
    }

    public void Modifier(SaisieTacheEntretien s)
    {
        if (!Enum.IsDefined(s.FaitPar) || !Enum.IsDefined(s.Unite) || (s.Moment is { } m && !Enum.IsDefined(m)))
            throw new ArgumentException("Choisissez qui fait le geste et sa fréquence.");
        if (s.Nombre is < 1 or > 60)
            throw new ArgumentException("La fréquence va de 1 à 60 jours, semaines ou mois.");
        if (s.ApresVoitures is < 1 or > 100_000)
            throw new ArgumentException("Le nombre de voitures doit être positif.");
        var mesure = Texte.Facultatif(s.Mesure, MesureMaximum, "Le nom de la mesure");
        if (mesure is not null && s.MesureMin > s.MesureMax)
            throw new ArgumentException("Le minimum de la mesure dépasse le maximum.");
        Libelle = Texte.Obligatoire(s.Libelle, LibelleMaximum, "Indiquez le geste à faire.", "Le geste");
        Consigne = Texte.Facultatif(s.Consigne, ConsigneMaximum, "La consigne");
        FaitPar = s.FaitPar;
        Nombre = s.Nombre;
        Unite = s.Unite;
        Moment = Quotidienne ? s.Moment : null;
        Mesure = mesure;
        UniteMesure = mesure is null ? null : Texte.Facultatif(s.UniteMesure, 15, "L'unité");
        MesureMin = mesure is null ? null : s.MesureMin;
        MesureMax = mesure is null ? null : s.MesureMax;
        ApresVoitures = s.ApresVoitures;
        Active = s.Active;
        if (s.Prochaine is { } p)
            Prochaine = p;
    }

    private DateOnly Apres(DateOnly jour) => Unite switch
    {
        UniteFrequence.Jour => jour.AddDays(Nombre),
        UniteFrequence.Semaine => jour.AddDays(7 * Nombre),
        _ => jour.AddMonths(Nombre),
    };

    /// <summary>L'échéance, repoussée au premier jour ouvert si elle tombe un jour de fermeture.</summary>
    public DateOnly Echeance(IReadOnlyCollection<DayOfWeek> fermeture)
    {
        var jour = Prochaine;
        for (var i = 0; i < 7 && fermeture.Contains(jour.DayOfWeek); i++)
            jour = jour.AddDays(1);
        return jour;
    }

    public EtatTache Etat(DateOnly jour, IReadOnlyCollection<DayOfWeek> fermeture, int voituresDepuis = 0)
    {
        var echeance = Echeance(fermeture);
        if (echeance < jour && (!Quotidienne || jour.DayNumber - echeance.DayNumber >= JoursOubli))
            return EtatTache.EnRetard;
        if (echeance <= jour || (ApresVoitures is { } n && voituresDepuis >= n))
            return EtatTache.AFaire;
        if (Quotidienne)
            return EtatTache.AVenir;
        // Affiché 7 jours avant ; la veille seulement pour ce qui revient chaque semaine, sinon il serait toujours à l'écran.
        var avance = Apres(jour).DayNumber - jour.DayNumber <= 7 ? 1 : 7;
        return echeance.DayNumber - jour.DayNumber <= avance ? EtatTache.Bientot : EtatTache.AVenir;
    }

    public bool HorsLimite(decimal valeur) => valeur < MesureMin || valeur > MesureMax;

    public ExecutionEntretien Faire(decimal? mesure, string? note, Guid? photoId, Guid parId, string? par, DateOnly jour, DateTimeOffset le)
    {
        if (!Active)
            throw new InvalidOperationException("Ce geste n'est plus dans le calendrier.");
        if (Mesure is not null && mesure is null)
            throw new ArgumentException($"Notez la mesure : {Mesure.ToLowerInvariant()}.");
        if (mesure is < 0 or > 1_000_000)
            throw new ArgumentException("Vérifiez la mesure.");
        var valeur = Mesure is null ? null : mesure;
        var execution = new ExecutionEntretien
        {
            Id = Guid.NewGuid(), TacheId = Id, MachineId = MachineId, Jour = jour, Le = le, ParId = parId, Par = par ?? "L'équipe",
            Mesure = valeur, HorsLimite = valeur is { } v && HorsLimite(v), PhotoId = photoId,
            Note = Texte.Facultatif(note, ExecutionEntretien.NoteMaximum, "La note"), ProchaineAvant = Prochaine,
        };
        Prochaine = Apres(jour);
        return execution;
    }

    /// <summary>Coché par erreur : l'échéance d'avant revient.</summary>
    public void Annuler(ExecutionEntretien execution) => Prochaine = execution.ProchaineAvant;
}

/// <summary>Un geste fait : qui, quand, avec sa mesure ou sa photo. Un même geste compte une fois par jour.</summary>
public class ExecutionEntretien
{
    public const int NoteMaximum = 300;

    public Guid Id { get; set; }
    public Guid TacheId { get; set; }
    public Guid MachineId { get; set; }
    public DateOnly Jour { get; set; }
    public DateTimeOffset Le { get; set; }
    public Guid ParId { get; set; }
    public string Par { get; set; } = "";
    public decimal? Mesure { get; set; }
    public bool HorsLimite { get; set; }
    public string? Note { get; set; }
    public Guid? PhotoId { get; set; }
    public DateOnly ProchaineAvant { get; set; }
}

/// <summary>Une panne, du bouton « En panne » à la remise en marche. Une seule panne ouverte par machine.</summary>
public class PanneMachine
{
    public const int TexteMaximum = 500;

    public Guid Id { get; private set; }
    public Guid MachineId { get; private set; }
    public string Description { get; private set; } = "";

    /// <summary>Vrai = la machine ne sert plus ; faux = elle marche encore, mais mal.</summary>
    public bool Arretee { get; private set; }
    public Guid? PhotoId { get; private set; }
    public string SignaleePar { get; private set; } = "";
    public DateTimeOffset SignaleeLe { get; private set; }
    public string? Reparation { get; private set; }
    public string? RepareePar { get; private set; }
    public DateTimeOffset? RepareeLe { get; private set; }

    private PanneMachine() { }

    public static PanneMachine Signaler(Guid machineId, string? description, bool arretee, Guid? photoId, string? par, DateTimeOffset le) => new()
    {
        Id = Guid.NewGuid(), MachineId = machineId, Arretee = arretee, PhotoId = photoId, SignaleePar = par ?? "L'équipe", SignaleeLe = le,
        Description = Texte.Obligatoire(description, TexteMaximum, "Dites en quelques mots ce qui ne va pas.", "La description"),
    };

    public void Reparer(string? reparation, string? par, DateTimeOffset le)
    {
        if (RepareeLe is not null)
            throw new InvalidOperationException("Cette machine est déjà remise en marche.");
        Reparation = Texte.Obligatoire(reparation, TexteMaximum, "Dites ce qui a été réparé.", "La réparation");
        RepareePar = par ?? "L'équipe";
        RepareeLe = le;
    }
}

/// <summary>Photo ou notice PDF d'une machine, d'un geste ou d'une panne (dossier « machines » des photos).</summary>
public class FichierMachine
{
    public Guid Id { get; set; }
    public Guid MachineId { get; set; }
    public string Fichier { get; set; } = "";
    public string TypeContenu { get; set; } = "";
    public DateTimeOffset AjouteLe { get; set; }
}

public sealed record ModeleMachine(string Cle, string Nom, IReadOnlyList<SaisieTacheEntretien> Taches);

/// <summary>
/// Calendriers de départ, proposés quand l'admin ajoute une machine. Ils viennent du plan sur 6 mois (sources dans docs/entretien-machines.md) ;
/// la notice de la machine passe avant. L'intervalle le plus court est pris quand la source donne une fourchette.
/// </summary>
public static class ModelesMachines
{
    public static readonly IReadOnlyList<ModeleMachine> Tous =
    [
        new("pompe-puits", "Pompe du puits",
        [
            Equipe("Noter la pression", 1, UniteFrequence.Semaine, "Écouter le moteur et chercher une fuite en même temps.", mesure: "Pression", unite: "bar"),
            Technicien("Visite de la pompe", 12, "Débit, niveau d'eau, moteur, ballon, pressostat et analyse de l'eau."),
        ]),
        new("haute-pression", "Nettoyeur haute pression",
        [
            Equipe("Regarder le flexible", 1, UniteFrequence.Jour, "Ni coupure, ni bosse, ni fuite. Abîmé = on ne l'utilise pas.", MomentJournee.Ouverture),
            Equipe("Vérifier l'huile", 1, UniteFrequence.Semaine, "Niveau et couleur, machine arrêtée."),
            Equipe("Nettoyer le filtre à eau", 1, UniteFrequence.Mois),
            // 500 heures à 10 minutes par voiture = 3 000 voitures.
            Technicien("Vidange d'huile et révision", 12, "Toutes les 500 heures, au moins une fois par an.") with { ApresVoitures = 3000 },
        ]),
        new("adoucisseur", "Adoucisseur",
        [
            Equipe("Vérifier le sel", 1, UniteFrequence.Mois),
            Equipe("Changer la cartouche du préfiltre", 3, UniteFrequence.Mois, "Tous les 3 à 6 mois selon l'eau."),
            Technicien("Visite de l'adoucisseur", 12, "Résine, bac à sel, dureté en sortie."),
        ]),
        new("osmoseur", "Osmoseur",
        [
            Equipe("Mesurer les sels en sortie", 1, UniteFrequence.Mois, "Au-dessus de 20 : mesurer 3 jours de suite, puis faire changer la membrane.",
                mesure: "Sels", unite: "mg/L", maximum: 20),
            Equipe("Mesurer le débit", 1, UniteFrequence.Mois, "40 % de moins qu'au début : faire changer la membrane.", mesure: "Débit", unite: "L/h"),
            Technicien("Changer les filtres", 3, "Tous les 3 à 12 mois selon l'eau."),
        ]),
        new("deshuileur", "Déshuileur-désableur",
        [
            Equipe("Regarder le niveau", 1, UniteFrequence.Mois),
            Technicien("Vider les boues", 6),
            Technicien("Vider les hydrocarbures", 12),
        ]),
        new("compresseur", "Compresseur",
        [
            Equipe("Purger l'eau et vérifier l'huile", 1, UniteFrequence.Jour, null, MomentJournee.Fermeture),
            Technicien("Filtre à air et clapets", 12),
        ]),
        new("aspirateur", "Aspirateur",
        [
            Equipe("Vider la cuve, nettoyer le filtre", 1, UniteFrequence.Jour, "Si l'aspiration baisse, appeler le technicien.", MomentJournee.Fermeture),
        ]),
        new("cuves", "Cuves d'eau",
        [
            Equipe("Vérifier le niveau et le couvercle", 1, UniteFrequence.Semaine),
            Technicien("Vider et nettoyer les cuves", 6),
        ]),
    ];

    private static SaisieTacheEntretien Equipe(string libelle, int nombre, UniteFrequence frequence, string? consigne = null, MomentJournee? moment = null,
        string? mesure = null, string? unite = null, decimal? maximum = null) =>
        new(libelle, consigne, FaitPar.Equipe, nombre, frequence, moment, mesure, unite, null, maximum);

    private static SaisieTacheEntretien Technicien(string libelle, int mois, string? consigne = null) =>
        new(libelle, consigne, FaitPar.Technicien, mois, UniteFrequence.Mois);
}
