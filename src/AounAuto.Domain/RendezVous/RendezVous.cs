using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;

namespace AounAuto.Domain.RendezVous;

public enum StatutRdv
{
    /// <summary>Demandé par le client, le gérant n'a pas encore répondu.</summary>
    EnAttente = 1,
    Valide = 2,
    /// <summary>Refusé : le gérant appelle lui-même le client pour fixer un autre créneau.</summary>
    ARappeler = 3,
    /// <summary>Annulé (le client ne vient plus) : son créneau est libre.</summary>
    Annule = 4,
}

/// <summary>Canal par lequel la demande est arrivée.</summary>
public enum OrigineRdv
{
    WhatsApp = 1,
    Application = 2,
}

/// <summary>Demande de rendez-vous prise par l'agent ; confirmée au client seulement après validation du gérant.</summary>
public class DemandeRdv
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public int ServiceId { get; set; }
    public Service Service { get; set; } = null!;
    public DateTimeOffset Debut { get; set; }
    public DateTimeOffset Fin { get; set; }
    public StatutRdv Statut { get; set; } = StatutRdv.EnAttente;
    public DateTimeOffset CreeLe { get; set; }

    /// <summary>Heure de la prochaine alerte au gérant (proche si la dernière n'est pas partie).</summary>
    public DateTimeOffset? ProchaineAlerteLe { get; set; }

    /// <summary>Résultat du message de décision au client : « en cours », « texte », « modele » ou « échec : … ».</summary>
    public string? NotificationClient { get; set; }
    public DateTimeOffset? NotificationLe { get; set; }
    public DateTimeOffset? TraiteLe { get; set; }

    public OrigineRdv Origine { get; set; } = OrigineRdv.WhatsApp;

    /// <summary>Véhicule enregistré du client, s'il l'a choisi dans l'appli.</summary>
    public Guid? VehiculeId { get; set; }

    /// <summary>Véhicule tel que le client l'a décrit (« BMW Série 3 »).</summary>
    public string? VehiculeDescription { get; set; }

    public int? CategorieVehiculeId { get; set; }

    /// <summary>Prix affiché au client au moment de la demande, recalculé par le serveur (jamais envoyé par le client).</summary>
    public StatutTarif? StatutPrixAnnonce { get; set; }
    public decimal? PrixAnnonceTtc { get; set; }

    /// <summary>Options demandées (noms du catalogue, séparés par « ; »), à confirmer sur place.</summary>
    public string? Options { get; set; }

    /// <summary>Année du véhicule indiquée par le client dans l'appli.</summary>
    public int? AnneeVehicule { get; set; }

    /// <summary>Immatriculation indiquée par le client (facultative), en majuscules.</summary>
    public string? Immatriculation { get; set; }

    /// <summary>Numéro pour appeler le client s'il diffère de son numéro WhatsApp (celui du compte), au format E.164.</summary>
    public string? TelephoneContact { get; set; }

    /// <summary>Commentaire libre du client (bruit, rayure à regarder, contrainte d'horaire…).</summary>
    public string? Commentaire { get; set; }
}

/// <summary>Période pendant laquelle un poste est occupé.</summary>
public readonly record struct Creneau(DateTimeOffset Debut, DateTimeOffset Fin);

/// <summary>La Tunisie est à UTC+1 toute l'année : décalage fixe, sans base de fuseaux horaires.</summary>
public static class HeureTunisie
{
    public static readonly TimeSpan Decalage = TimeSpan.FromHours(1);

    public static DateTimeOffset De(DateTimeOffset instant) => instant.ToOffset(Decalage);

    public static DateTimeOffset Le(DateOnly jour, TimeOnly heure) => new(jour.ToDateTime(heure), Decalage);

    /// <summary>Date du jour en Tunisie à cet instant.</summary>
    public static DateOnly Jour(DateTimeOffset instant) => DateOnly.FromDateTime(De(instant).DateTime);

    /// <summary>Dernier jour valable (heure de Tunis) d'une fin exclue : une fin à minuit annonce la veille.</summary>
    public static DateOnly DernierJour(DateTimeOffset finExclue) => Jour(finExclue.AddTicks(-1));

    /// <summary>Minuit à Tunis, en UTC (23:00 UTC la veille).</summary>
    public static DateTimeOffset DebutJourUtc(DateOnly jour) => Le(jour, TimeOnly.MinValue).ToUniversalTime();
}

/// <summary>Calcule les créneaux libres selon les horaires, les jours de fermeture et le nombre de postes.</summary>
public static class CalculCreneaux
{
    public static readonly TimeSpan Pas = TimeSpan.FromMinutes(30);
    public const int JoursMaximum = 30;

    /// <param name="occupes">Occupations de ce type de poste seulement.</param>
    public static List<DateTimeOffset> Libres(ReglagesGarage reglages, TypePoste poste, IReadOnlyCollection<Creneau> occupes, TimeSpan duree,
        DateTimeOffset maintenant, DateOnly? jour, int nombre)
    {
        var libres = new List<DateTimeOffset>();
        var aujourdhui = DateOnly.FromDateTime(HeureTunisie.De(maintenant).DateTime);
        var premier = jour ?? aujourdhui;
        var dernier = jour ?? aujourdhui.AddDays(JoursMaximum);
        for (var j = premier; j <= dernier && libres.Count < nombre; j = j.AddDays(1))
        {
            var fermeture = HeureTunisie.Le(j, reglages.Fermeture);
            for (var debut = HeureTunisie.Le(j, reglages.Ouverture); debut + duree <= fermeture && libres.Count < nombre; debut += Pas)
                if (EstLibre(reglages, poste, occupes, debut, duree, maintenant))
                    libres.Add(debut);
        }
        return libres;
    }

    /// <summary>
    /// Tous les départs possibles d'une journée (pas de 30 min, dans les horaires), libres ou non :
    /// l'appli affiche les créneaux pris comme indisponibles. Jour fermé ou hors délai : liste vide.
    /// </summary>
    public static List<(DateTimeOffset Debut, bool Libre)> Journee(ReglagesGarage reglages, TypePoste poste, IReadOnlyCollection<Creneau> occupes,
        TimeSpan duree, DateTimeOffset maintenant, DateOnly jour)
    {
        var aujourdhui = HeureTunisie.Jour(maintenant);
        var creneaux = new List<(DateTimeOffset, bool)>();
        if (reglages.JoursFermeture.Contains(jour.DayOfWeek) || jour < aujourdhui || jour > aujourdhui.AddDays(JoursMaximum) || duree <= TimeSpan.Zero)
            return creneaux;
        var fermeture = HeureTunisie.Le(jour, reglages.Fermeture);
        for (var debut = HeureTunisie.Le(jour, reglages.Ouverture); debut + duree <= fermeture; debut += Pas)
            creneaux.Add((debut, EstLibre(reglages, poste, occupes, debut, duree, maintenant)));
        return creneaux;
    }

    public static bool EstLibre(ReglagesGarage reglages, TypePoste poste, IReadOnlyCollection<Creneau> occupes, DateTimeOffset debut,
        TimeSpan duree, DateTimeOffset maintenant)
    {
        var local = HeureTunisie.De(debut);
        var jour = DateOnly.FromDateTime(local.DateTime);
        var aujourdhui = DateOnly.FromDateTime(HeureTunisie.De(maintenant).DateTime);
        var ouverture = HeureTunisie.Le(jour, reglages.Ouverture);
        var fin = local + duree;
        if (debut <= maintenant || duree <= TimeSpan.Zero || jour > aujourdhui.AddDays(JoursMaximum)
            || reglages.JoursFermeture.Contains(local.DayOfWeek)
            || local < ouverture || fin > HeureTunisie.Le(jour, reglages.Fermeture)
            || (local - ouverture).Ticks % Pas.Ticks != 0)
            return false;

        // Le nombre de postes pris ne peut augmenter qu'au début d'un rendez-vous : il suffit de compter à ces instants.
        var pendant = occupes.Where(o => o.Debut < fin && o.Fin > debut).ToList();
        return pendant.Select(o => o.Debut > debut ? o.Debut : debut).Append(debut)
            .All(instant => pendant.Count(o => o.Debut <= instant && o.Fin > instant) < reglages.NombrePostes(poste));
    }
}
