using System.Globalization;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.RendezVous;

public sealed record ResultatCreneaux(string? Service, IReadOnlyList<DateTimeOffset> Creneaux, string? Erreur);

public sealed record ResultatDemande(Guid? Id, string? Erreur, bool CreneauIndisponible = false);

public enum EtatDecision
{
    Faite,
    DejaTraitee,
    Introuvable,
    CreneauPasse,
}

public sealed record ResultatDecision(EtatDecision Etat, string? EnvoiClient = null);

/// <summary>
/// Rendez-vous : proposition de créneaux, demande, décision du gérant et relance.
/// Le webhook WhatsApp et l'appli passent tous les deux par cette classe.
/// </summary>
public sealed class ServiceRendezVous(AounAutoDbContext db, MessagesClient messages, IEnvoiWhatsApp envoi,
    IConfiguration configuration, TimeProvider horloge, ILogger<ServiceRendezVous> journal)
{
    public const string ModeleAlerte = "alerte_rdv_gerant";
    public const string ModeleConfirme = "rdv_confirme";
    public const string ModeleRappel = "rdv_a_rappeler";
    public const string PrefixeValider = "rdv:valider:";
    public const string PrefixeRefuser = "rdv:refuser:";
    public const int DemandesMaximumParClient = 3;

    private static readonly TimeSpan DureeParDefaut = TimeSpan.FromMinutes(60);
    private const long VerrouPlanning = 20261201; // numéro quelconque, réservé à la prise de rendez-vous

    /// <summary>Date du jour en Tunisie.</summary>
    public DateOnly Aujourdhui => DateOnly.FromDateTime(HeureTunisie.De(horloge.GetUtcNow()).DateTime);

    public async Task<ResultatCreneaux> ProposerAsync(string service, DateOnly? jour, CancellationToken ct)
    {
        var (trouve, erreur) = await TrouverServiceAsync(service, ct);
        if (trouve is null)
            return new ResultatCreneaux(null, [], erreur);

        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var maintenant = horloge.GetUtcNow();
        var creneaux = CalculCreneaux.Libres(reglages, await OccupesAsync(maintenant, ct), Duree(trouve), maintenant, jour, 3);
        return new ResultatCreneaux(trouve.Nom, creneaux, null);
    }

    public async Task<ResultatDemande> DemanderAsync(Guid clientId, string service, DateTimeOffset debut, CancellationToken ct)
    {
        var (trouve, erreur) = await TrouverServiceAsync(service, ct);
        if (trouve is null)
            return new ResultatDemande(null, erreur);

        var debutUtc = debut.ToUniversalTime();
        DemandeRdv demande;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            // Une seule prise de rendez-vous à la fois : le dernier poste ne peut pas être donné deux fois.
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({VerrouPlanning})", ct);
            var maintenant = horloge.GetUtcNow();

            var enAttente = await db.RendezVous.AsNoTracking()
                .Where(r => r.ClientId == clientId && r.Statut == StatutRdv.EnAttente && r.Debut > maintenant)
                .ToListAsync(ct);
            if (enAttente.FirstOrDefault(r => r.Debut == debutUtc && r.ServiceId == trouve.Id) is { } existante)
                return new ResultatDemande(existante.Id, null); // le modèle a répété la même demande
            if (enAttente.Count >= DemandesMaximumParClient)
                return new ResultatDemande(null, "Ce client a déjà plusieurs demandes en attente : le gérant doit d'abord y répondre.");

            var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
            if (!CalculCreneaux.EstLibre(reglages, await OccupesAsync(maintenant, ct), debutUtc, Duree(trouve), maintenant))
                return new ResultatDemande(null, "Ce créneau n'est pas disponible.", CreneauIndisponible: true);

            demande = new DemandeRdv
            {
                ClientId = clientId,
                ServiceId = trouve.Id,
                Debut = debutUtc,
                Fin = debutUtc + Duree(trouve),
                CreeLe = maintenant,
                DerniereAlerteLe = maintenant,
            };
            db.RendezVous.Add(demande);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        // L'alerte part après l'enregistrement : si elle échoue, la demande reste et la relance réessaiera.
        await AlerterGerantAsync(demande.Id, ct);
        return new ResultatDemande(demande.Id, null);
    }

    public async Task<ResultatDecision> DeciderAsync(Guid id, bool valider, CancellationToken ct)
    {
        var demande = await db.RendezVous.AsNoTracking().Include(r => r.Client).Include(r => r.Service)
            .SingleOrDefaultAsync(r => r.Id == id, ct);
        if (demande is null)
            return new ResultatDecision(EtatDecision.Introuvable);
        if (demande.Statut != StatutRdv.EnAttente)
            return new ResultatDecision(EtatDecision.DejaTraitee);
        var maintenant = horloge.GetUtcNow();
        if (valider && demande.Debut <= maintenant)
            return new ResultatDecision(EtatDecision.CreneauPasse);

        // Décision en une seule requête SQL : deux appuis simultanés n'envoient qu'un message au client.
        var statut = valider ? StatutRdv.Valide : StatutRdv.ARappeler;
        var modifiees = await db.RendezVous
            .Where(r => r.Id == id && r.Statut == StatutRdv.EnAttente)
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.Statut, statut).SetProperty(x => x.TraiteLe, maintenant), ct);
        if (modifiees == 0)
            return new ResultatDecision(EtatDecision.DejaTraitee);

        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var nom = demande.Client.Nom ?? "cher client";
        var quand = Format(demande.Debut);
        if (!valider)
            return new ResultatDecision(EtatDecision.Faite, await messages.PrevenirAsync(demande.Client,
                $"Bonjour {nom}, le créneau du {quand} n'est pas possible. Le garage va vous appeler pour en fixer un autre.",
                ModeleRappel, [nom, quand], AuteurMessage.Agent, ct));

        var adresse = reglages.AdresseRenseignee ? reglages.Adresse.Trim() : reglages.Nom;
        var texte = $"Bonjour {nom}, votre rendez-vous est confirmé : {demande.Service.Nom}, {quand}. Adresse : {adresse}."
            + (string.IsNullOrWhiteSpace(reglages.LienGoogleMaps) ? "" : $" {reglages.LienGoogleMaps}");
        return new ResultatDecision(EtatDecision.Faite, await messages.PrevenirAsync(demande.Client, texte,
            ModeleConfirme, [nom, quand, adresse], AuteurMessage.Agent, ct));
    }

    /// <summary>Relance le gérant pour chaque demande sans réponse depuis le délai réglé (appelé chaque minute par Hangfire).</summary>
    public async Task RelancerAsync(CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var delai = await db.Reglages.AsNoTracking().Select(r => r.DelaiRelanceMinutes).SingleAsync(ct);
        var limite = maintenant.AddMinutes(-delai);
        var ids = await db.RendezVous.AsNoTracking()
            .Where(r => r.Statut == StatutRdv.EnAttente && r.Debut > maintenant && (r.DerniereAlerteLe == null || r.DerniereAlerteLe <= limite))
            .Select(r => r.Id).ToListAsync(ct);
        foreach (var id in ids)
        {
            // Réserve la relance avant d'envoyer : deux tâches simultanées n'alertent qu'une fois.
            var reservee = await db.RendezVous
                .Where(r => r.Id == id && r.Statut == StatutRdv.EnAttente && (r.DerniereAlerteLe == null || r.DerniereAlerteLe <= limite))
                .ExecuteUpdateAsync(r => r.SetProperty(x => x.DerniereAlerteLe, maintenant), ct);
            if (reservee == 1)
                await AlerterGerantAsync(id, ct);
        }
    }

    /// <summary>« mercredi 02/12 à 10:00 », en heure de Tunisie.</summary>
    public static string Format(DateTimeOffset instant)
    {
        var local = HeureTunisie.De(instant);
        return $"{JoursFrancais.Nom(local.DayOfWeek).ToLowerInvariant()} {local.ToString("dd'/'MM 'à' HH:mm", CultureInfo.InvariantCulture)}";
    }

    private async Task AlerterGerantAsync(Guid id, CancellationToken ct)
    {
        if (!NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var gerant))
        {
            journal.LogWarning("Comptes:TelephoneGerant manquant : demande de rendez-vous {Id} visible seulement dans l'appli", id);
            return;
        }
        var demande = await db.RendezVous.AsNoTracking().Include(r => r.Client).Include(r => r.Service).SingleAsync(r => r.Id == id, ct);
        try
        {
            await envoi.EnvoyerModeleAvecBoutonsAsync(gerant, ModeleAlerte, "fr",
                [$"{demande.Client.Nom ?? "Client"} ({demande.Client.Telephone})", demande.Service.Nom, Format(demande.Debut)],
                [PrefixeValider + id, PrefixeRefuser + id], ct);
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Alerte de rendez-vous {Id} non envoyée au gérant ; nouvel essai à la prochaine relance", id);
        }
    }

    /// <summary>Les demandes en attente occupent un poste comme les rendez-vous validés.</summary>
    private async Task<List<Creneau>> OccupesAsync(DateTimeOffset maintenant, CancellationToken ct) =>
        (await db.RendezVous.AsNoTracking()
            .Where(r => r.Fin > maintenant && (r.Statut == StatutRdv.EnAttente || r.Statut == StatutRdv.Valide))
            .Select(r => new { r.Debut, r.Fin }).ToListAsync(ct))
        .Select(r => new Creneau(r.Debut, r.Fin)).ToList();

    private async Task<(Service? Service, string? Erreur)> TrouverServiceAsync(string nom, CancellationToken ct)
    {
        var cherche = Simplifier(nom.Trim());
        var actifs = await db.Services.AsNoTracking().Where(s => s.Actif).ToListAsync(ct);
        var exact = actifs.Where(s => Simplifier(s.Nom) == cherche).ToList();
        if (exact.Count == 1)
            return (exact[0], null);
        // Sinon le nom qui contient l'expression entière, et en dernier recours tous ses mots dans n'importe quel ordre.
        var proches = cherche.Length == 0 ? [] : actifs.Where(s => Simplifier(s.Nom).Contains(cherche, StringComparison.Ordinal)).ToList();
        var mots = cherche.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (proches.Count == 0 && mots.Length > 0)
            proches = actifs.Where(s => mots.All(m => Simplifier(s.Nom).Contains(m, StringComparison.Ordinal))).ToList();
        return proches.Count switch
        {
            1 => (proches[0], null),
            0 => (null, $"Service inconnu : « {nom} ». Services proposés : {string.Join(" ; ", actifs.Select(s => s.Nom))}."),
            _ => (null, $"Plusieurs services correspondent : {string.Join(" ; ", proches.Select(s => s.Nom))}. Demande au client lequel."),
        };
    }

    /// <summary>Minuscules sans accents français (table fixe : fonctionne aussi sur les images Docker sans cultures).</summary>
    private static string Simplifier(string texte) => new(texte.ToLowerInvariant().Select(c => c switch
    {
        'à' or 'â' or 'ä' => 'a',
        'é' or 'è' or 'ê' or 'ë' => 'e',
        'î' or 'ï' => 'i',
        'ô' or 'ö' => 'o',
        'ù' or 'û' or 'ü' => 'u',
        'ç' => 'c',
        '’' => '\'',
        _ => c,
    }).ToArray());

    private static TimeSpan Duree(Service service) =>
        service.DureeMinutes is { } minutes ? TimeSpan.FromMinutes(minutes) : DureeParDefaut;
}
