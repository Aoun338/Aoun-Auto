using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Qualite;

/// <summary>
/// Un point de la liste de contrôle qualité (« Vitres sans trace », « Aucune fuite »…).
/// La liste est en base : l'admin ajoute, renomme ou retire des points sans toucher au code.
/// </summary>
public class PointControle
{
    public const int SectionMaximum = 60;
    public const int LibelleMaximum = 200;

    public int Id { get; private set; }
    public string Section { get; private set; } = "";
    public string Libelle { get; private set; } = "";

    /// <summary>Postes concernés ; vide = toutes les voitures (points de remise au client).</summary>
    public TypePoste[] Postes { get; private set; } = [];

    /// <summary>Services qui n'ont pas ce point (pas de contrôle de l'intérieur pour un lavage extérieur).</summary>
    public int[] SaufServices { get; private set; } = [];

    /// <summary>Point réservé aux vidanges (niveau d'huile, bouchon de carter, joint).</summary>
    public bool VidangeSeulement { get; private set; }

    /// <summary>Point vital : le contrôleur ne peut pas répondre « non applicable ».</summary>
    public bool Vital { get; private set; }

    public int Ordre { get; private set; }
    public bool Actif { get; private set; } = true;

    private PointControle() { }

    public static PointControle Creer(string? section, string? libelle, IEnumerable<TypePoste>? postes, int ordre, IEnumerable<int>? saufServices = null,
        bool vidangeSeulement = false, bool vital = false)
    {
        var point = new PointControle();
        point.Modifier(section, libelle, postes, ordre, true, saufServices, vidangeSeulement, vital);
        return point;
    }

    public void Modifier(string? section, string? libelle, IEnumerable<TypePoste>? postes, int ordre, bool actif, IEnumerable<int>? saufServices = null,
        bool vidangeSeulement = false, bool vital = false)
    {
        if (string.IsNullOrWhiteSpace(section) || section.Trim().Length > SectionMaximum)
            throw new ArgumentException($"Indiquez la section ({SectionMaximum} caractères au maximum).");
        if (string.IsNullOrWhiteSpace(libelle) || libelle.Trim().Length > LibelleMaximum)
            throw new ArgumentException($"Indiquez le point à vérifier ({LibelleMaximum} caractères au maximum).");
        var liste = (postes ?? []).Distinct().Order().ToArray();
        if (liste.Any(p => !Enum.IsDefined(p)))
            throw new ArgumentException("Poste inconnu.");
        Section = section.Trim();
        Libelle = libelle.Trim();
        Postes = liste;
        SaufServices = (saufServices ?? []).Distinct().Order().ToArray();
        VidangeSeulement = vidangeSeulement;
        Vital = vital;
        Ordre = ordre;
        Actif = actif;
    }

    public bool Concerne(TypePoste poste) => Postes.Length == 0 || Postes.Contains(poste);

    /// <summary>Les points actifs à vérifier pour une voiture de ce poste et de ce service, dans l'ordre d'affichage.</summary>
    public static List<PointControle> Applicables(IEnumerable<PointControle> points, TypePoste poste, int? serviceId = null, bool vidange = false) =>
        points.Where(p => p.Actif && p.Concerne(poste) && !(serviceId is { } s && p.SaufServices.Contains(s))
            && (vidange || !p.VidangeSeulement)).OrderBy(p => p.Ordre).ThenBy(p => p.Id).ToList();
}

public enum StatutControle
{
    /// <summary>Travail terminé au poste : la voiture attend le contrôleur.</summary>
    AControler = 1,
    /// <summary>Le contrôleur a trouvé des défauts : retour au poste.</summary>
    ARetoucher = 2,
    /// <summary>Tout est conforme : la voiture peut être annoncée prête.</summary>
    Valide = 3,
}

public enum ResultatPoint
{
    Conforme = 1,
    NonConforme = 2,
    NonApplicable = 3,
}

/// <summary>Réponse du contrôleur sur un point. Section et libellé sont recopiés : la preuve reste lisible si la liste change.</summary>
public class ReponseControle
{
    public const int NoteMaximum = 300;

    public int PointId { get; set; }
    public string Section { get; set; } = "";
    public string Libelle { get; set; } = "";
    public ResultatPoint Resultat { get; set; }
    public string? Note { get; set; }
}

public sealed record SaisiePoint(int PointId, ResultatPoint Resultat, string? Note);

/// <summary>
/// Contrôle qualité d'une voiture avant sa remise au client : une ligne par passage, reprise à chaque retouche.
/// </summary>
public class ControleQualite
{
    public const int RemarqueMaximum = 1000;
    public const int NomMaximum = 100;

    public Guid Id { get; private set; }
    public Guid PassageId { get; private set; }
    public StatutControle Statut { get; private set; }

    /// <summary>1 au premier contrôle, +1 à chaque retour après retouche.</summary>
    public int Tour { get; private set; }

    public DateTimeOffset DemandeLe { get; private set; }
    public string? DemandePar { get; private set; }
    public DateTimeOffset? ControleLe { get; private set; }
    public string? ControlePar { get; private set; }

    /// <summary>Vrai si la personne qui a validé a aussi fait une partie du travail : permis, mais montré à l'admin.</summary>
    public bool AutoControle { get; private set; }

    /// <summary>Mot du contrôleur pour le poste (ce qui est à reprendre) ou pour le comptoir.</summary>
    public string? Remarque { get; private set; }

    public List<ReponseControle> Reponses { get; private set; } = [];

    private ControleQualite() { }

    /// <summary>Le poste a fini : la voiture part au contrôle.</summary>
    public static ControleQualite Demander(Guid passageId, string? par, DateTimeOffset le) => new()
    {
        Id = Guid.NewGuid(), PassageId = passageId, Statut = StatutControle.AControler, Tour = 1, DemandeLe = le, DemandePar = Nom(par),
    };

    /// <summary>Retouche faite : nouveau tour de contrôle. Les réponses précédentes restent, le contrôleur revoit surtout les défauts.</summary>
    public void Redemander(string? par, DateTimeOffset le)
    {
        switch (Statut)
        {
            case StatutControle.AControler:
                return; // déjà en attente : rien ne change (double clic)
            case StatutControle.Valide:
                throw new InvalidOperationException("Cette voiture a déjà passé le contrôle.");
        }
        Statut = StatutControle.AControler;
        Tour++;
        DemandeLe = le;
        DemandePar = Nom(par);
    }

    /// <summary>Enregistre les réponses (brouillon) ; seuls les points de la liste de cette voiture sont acceptés.</summary>
    public void Enregistrer(IReadOnlyCollection<PointControle> applicables, IEnumerable<SaisiePoint>? saisies)
    {
        if (Statut == StatutControle.Valide)
            throw new InvalidOperationException("Cette voiture a déjà passé le contrôle.");
        var parId = applicables.ToDictionary(p => p.Id);
        var nouvelles = new List<ReponseControle>();
        foreach (var s in saisies ?? [])
        {
            if (!parId.TryGetValue(s.PointId, out var point))
                throw new ArgumentException("Ce point ne fait pas partie de la liste de cette voiture.");
            if (!Enum.IsDefined(s.Resultat))
                throw new ArgumentException("Réponse inconnue.");
            if (point.Vital && s.Resultat == ResultatPoint.NonApplicable)
                throw new ArgumentException($"« {point.Libelle} » se vérifie toujours : répondez OK ou Défaut.");
            var note = string.IsNullOrWhiteSpace(s.Note) ? null : s.Note.Trim();
            if (note?.Length > ReponseControle.NoteMaximum)
                throw new ArgumentException($"Une note fait {ReponseControle.NoteMaximum} caractères au maximum.");
            if (nouvelles.Any(r => r.PointId == s.PointId))
                throw new ArgumentException("Un point a reçu deux réponses.");
            nouvelles.Add(new ReponseControle { PointId = point.Id, Section = point.Section, Libelle = point.Libelle, Resultat = s.Resultat, Note = note });
        }
        Reponses = nouvelles;
    }

    /// <summary>Points de la liste encore sans réponse.</summary>
    public List<PointControle> SansReponse(IEnumerable<PointControle> applicables) =>
        applicables.Where(p => Reponses.All(r => r.PointId != p.Id)).ToList();

    public List<ReponseControle> Defauts => Reponses.Where(r => r.Resultat == ResultatPoint.NonConforme).ToList();

    /// <summary>Tout est vérifié et conforme : la voiture peut être annoncée prête.</summary>
    public void Valider(IReadOnlyCollection<PointControle> applicables, string? par, string? remarque, DateTimeOffset le, bool autoControle = false)
    {
        if (Statut == StatutControle.Valide)
            return;
        if (Statut == StatutControle.ARetoucher)
            throw new InvalidOperationException("La voiture est en retouche : le poste doit la renvoyer au contrôle.");
        if (SansReponse(applicables).Count is var manque and > 0)
            throw new ArgumentException($"Il reste {manque} point(s) à vérifier.");
        if (Defauts.Count > 0)
            throw new ArgumentException("Un point n'est pas conforme : renvoyez la voiture en retouche.");
        Terminer(StatutControle.Valide, par, remarque, le);
        AutoControle = autoControle;
    }

    /// <summary>Défaut trouvé : la voiture retourne au poste avec la liste de ce qui est à reprendre.</summary>
    public void DemanderRetouche(string? par, string? remarque, DateTimeOffset le)
    {
        if (Statut != StatutControle.AControler)
            throw new InvalidOperationException(Statut == StatutControle.Valide
                ? "Cette voiture a déjà passé le contrôle."
                : "La voiture est déjà en retouche.");
        if (Defauts.Count == 0 && string.IsNullOrWhiteSpace(remarque))
            throw new ArgumentException("Marquez au moins un point non conforme ou écrivez ce qui est à reprendre.");
        Terminer(StatutControle.ARetoucher, par, remarque, le);
    }

    private void Terminer(StatutControle statut, string? par, string? remarque, DateTimeOffset le)
    {
        var texte = string.IsNullOrWhiteSpace(remarque) ? null : remarque.Trim();
        if (texte?.Length > RemarqueMaximum)
            throw new ArgumentException($"La remarque fait {RemarqueMaximum} caractères au maximum.");
        Statut = statut;
        Remarque = texte;
        ControleLe = le;
        ControlePar = Nom(par);
    }

    private static string? Nom(string? nom) =>
        string.IsNullOrWhiteSpace(nom) ? null : nom.Trim() is var n && n.Length > NomMaximum ? n[..NomMaximum] : nom.Trim();

    public static string Libelle(StatutControle statut) => statut switch
    {
        StatutControle.AControler => "à contrôler",
        StatutControle.ARetoucher => "à retoucher",
        StatutControle.Valide => "contrôle OK",
        _ => statut.ToString(),
    };
}
