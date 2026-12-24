using System.Globalization;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Commun;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Travail;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.RendezVous;

public sealed record ResultatCreneaux(string? Service, IReadOnlyList<DateTimeOffset> Creneaux, string? Erreur);

public sealed record ResultatDemande(Guid? Id, string? Erreur, bool CreneauIndisponible = false, string? Service = null,
    StatutRdv Statut = StatutRdv.EnAttente);

public enum EtatDecision
{
    Faite,
    DejaTraitee,
    Introuvable,
    CreneauPasse,
    PosteOccupe,
    /// <summary>Déplacement : l'heure choisie n'est pas libre (ou le garage est fermé).</summary>
    CreneauIndisponible,
}

public sealed record ResultatDecision(EtatDecision Etat, string? EnvoiClient = null);

/// <summary>
/// Rendez-vous : proposition de créneaux, demande, décision du gérant et relance.
/// Le webhook WhatsApp et l'appli passent tous les deux par cette classe.
/// </summary>
public sealed class ServiceRendezVous(AounAutoDbContext db, DbContextOptions<AounAutoDbContext> options, MessagesClient messages, IEnvoiWhatsApp envoi,
    IConfiguration configuration, TimeProvider horloge, ILogger<ServiceRendezVous> journal)
{
    public const string ModeleAlerte = "alerte_rdv_gerant";
    public const string ModeleConfirme = "rdv_confirme";
    public const string ModeleRappel = "rdv_a_rappeler";
    public const string PrefixeValider = "rdv:valider:";
    public const string PrefixeRefuser = "rdv:refuser:";
    public const int DemandesMaximumParClient = 3;

    public const string NotificationEnCours = "en cours";

    /// <summary>Nouvel essai rapide quand l'alerte au gérant n'est pas partie.</summary>
    private static readonly TimeSpan RepriseAlerte = TimeSpan.FromMinutes(5);

    /// <summary>Au-delà, une notification « en cours » est considérée comme interrompue (arrêt du serveur).</summary>
    private static readonly TimeSpan NotificationInterrompue = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan DureeParDefaut = TimeSpan.FromMinutes(60);
    private const long VerrouPlanning = 20261201; // numéro quelconque, réservé à la prise de rendez-vous

    /// <summary>Date du jour en Tunisie.</summary>
    public DateOnly Aujourdhui => DateOnly.FromDateTime(HeureTunisie.De(horloge.GetUtcNow()).DateTime);

    public async Task<ResultatCreneaux> ProposerAsync(string service, DateOnly? jour, CancellationToken ct)
    {
        var (trouve, erreur) = await TrouverServiceAsync(service, ct);
        if (trouve is null)
            return new ResultatCreneaux(null, [], erreur);

        var poste = Postes.Pour(trouve.Categorie);
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var maintenant = horloge.GetUtcNow();
        var creneaux = CalculCreneaux.Libres(reglages, poste, await OccupesAsync(db, poste, maintenant, ct), Duree(trouve), AuPlusTot(reglages, maintenant), jour, 3);
        return new ResultatCreneaux(trouve.Nom, creneaux, null);
    }

    public async Task<ResultatDemande> DemanderAsync(Guid clientId, string service, DateTimeOffset debut, CancellationToken ct)
    {
        var (trouve, erreur) = await TrouverServiceAsync(service, ct);
        if (trouve is null)
            return new ResultatDemande(null, erreur);
        return await EnregistrerAsync(clientId, trouve, debut, null, ct);
    }

    /// <summary>Service réservable dans l'appli : actif et rattaché à une prestation.</summary>
    public async Task<Service?> ServiceReservableAsync(int id, CancellationToken ct) =>
        await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.Actif && s.PrestationCle != null, ct);

    /// <summary>Durée réservée pour ce service (60 min si elle n'est pas encore renseignée).</summary>
    public static TimeSpan DureeDe(Service service) => Duree(service);

    /// <summary>Tous les départs d'une journée, libres ou pris, calculés sur les vraies occupations.</summary>
    public async Task<List<(DateTimeOffset Debut, bool Libre)>> JourneeAsync(Service service, DateOnly jour, CancellationToken ct)
    {
        var poste = Postes.Pour(service.Categorie);
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var maintenant = horloge.GetUtcNow();
        return CalculCreneaux.Journee(reglages, poste, await OccupesAsync(db, poste, maintenant, ct), Duree(service), AuPlusTot(reglages, maintenant), jour);
    }

    /// <summary>Nombre de départs libres par jour, du jour donné au dernier jour réservable (calendrier de l'appli).</summary>
    public async Task<List<(DateOnly Jour, bool Ferme, int Libres)>> DisponibilitesAsync(Service service, DateOnly du, int jours, CancellationToken ct)
    {
        var poste = Postes.Pour(service.Categorie);
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var maintenant = horloge.GetUtcNow();
        var occupes = await OccupesAsync(db, poste, maintenant, ct);
        var auPlusTot = AuPlusTot(reglages, maintenant);
        var resultat = new List<(DateOnly, bool, int)>();
        for (var jour = du; jour < du.AddDays(jours); jour = jour.AddDays(1))
        {
            var ferme = reglages.JoursFermeture.Contains(jour.DayOfWeek);
            var libres = ferme ? 0 : CalculCreneaux.Journee(reglages, poste, occupes, Duree(service), auPlusTot, jour).Count(c => c.Libre);
            resultat.Add((jour, ferme, libres));
        }
        return resultat;
    }

    /// <summary>Demande faite dans l'appli : mêmes règles que WhatsApp, avec le véhicule et le prix annoncé.</summary>
    public Task<ResultatDemande> DemanderEnLigneAsync(Guid clientId, Service service, DateTimeOffset debut, Action<DemandeRdv> completer,
        CancellationToken ct) => EnregistrerAsync(clientId, service, debut, completer, ct);

    private async Task<ResultatDemande> EnregistrerAsync(Guid clientId, Service trouve, DateTimeOffset debut, Action<DemandeRdv>? completer,
        CancellationToken ct)
    {
        var debutUtc = debut.ToUniversalTime();
        DemandeRdv demande;
        // Contexte à part : si l'enregistrement échoue, la boucle de l'agent ne peut pas le rejouer sans le verrou.
        await using (var db = new AounAutoDbContext(options))
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            // Une seule prise de rendez-vous à la fois : le dernier poste ne peut pas être donné deux fois.
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({VerrouPlanning})", ct);
            var maintenant = horloge.GetUtcNow();

            var existantes = await db.RendezVous.AsNoTracking()
                .Where(r => r.ClientId == clientId && r.Debut > maintenant && (r.Statut == StatutRdv.EnAttente || r.Statut == StatutRdv.Valide))
                .ToListAsync(ct);
            // Demande répétée (« merci, à demain 10 h ») : on rend la première avec son vrai statut, sans prendre un autre poste.
            if (existantes.FirstOrDefault(r => r.Debut == debutUtc && r.ServiceId == trouve.Id) is { } existante)
                return new ResultatDemande(existante.Id, null, Service: trouve.Nom, Statut: existante.Statut);
            if (existantes.Count(r => r.Statut == StatutRdv.EnAttente) >= DemandesMaximumParClient)
                return new ResultatDemande(null, "Ce client a déjà plusieurs demandes en attente : le gérant doit d'abord y répondre.");

            var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
            var poste = Postes.Pour(trouve.Categorie);
            if (!CalculCreneaux.EstLibre(reglages, poste, await OccupesAsync(db, poste, maintenant, ct), debutUtc, Duree(trouve), AuPlusTot(reglages, maintenant)))
                return new ResultatDemande(null, "Ce créneau n'est pas disponible.", CreneauIndisponible: true);

            demande = new DemandeRdv
            {
                ClientId = clientId,
                ServiceId = trouve.Id,
                Debut = debutUtc,
                Fin = debutUtc + Duree(trouve),
                CreeLe = maintenant,
                ProchaineAlerteLe = maintenant + RepriseAlerte, // si le serveur s'arrête avant l'alerte, elle repartira
            };
            completer?.Invoke(demande);
            db.RendezVous.Add(demande);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        // L'alerte part après l'enregistrement : si elle échoue, la demande reste et la relance réessaiera.
        await AlerterGerantAsync(demande.Id, ct);
        return new ResultatDemande(demande.Id, null, Service: trouve.Nom);
    }

    /// <summary>Rendez-vous à venir de ce client uniquement.</summary>
    public async Task<List<DemandeRdv>> DuClientAsync(Guid clientId, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        return await db.RendezVous.AsNoTracking().Include(r => r.Service)
            .Where(r => r.ClientId == clientId && r.Fin > maintenant && r.Statut != StatutRdv.Annule).OrderBy(r => r.Debut).ToListAsync(ct);
    }

    /// <summary>
    /// Délai minimum avant un rendez-vous : le délai de relance plus une heure, pour que le gérant
    /// ait le temps de recevoir une relance et d'y répondre.
    /// </summary>
    private static DateTimeOffset AuPlusTot(ReglagesGarage reglages, DateTimeOffset maintenant) =>
        maintenant.AddMinutes(reglages.DelaiRelanceMinutes + 60);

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
        if (valider)
        {
            // Une voiture arrivée à l'atelier depuis la demande a pu prendre le poste.
            var poste = Postes.Pour(demande.Service.Categorie);
            var postes = await db.Reglages.AsNoTracking().SingleAsync(ct);
            var pendant = (await VoituresAsync(db, poste, maintenant, ct)).Count(v => v.Debut < demande.Fin && v.Fin > demande.Debut);
            if (pendant >= postes.NombrePostes(poste))
                return new ResultatDecision(EtatDecision.PosteOccupe);
        }

        // Décision en une seule requête SQL : deux appuis simultanés n'envoient qu'un message au client.
        var statut = valider ? StatutRdv.Valide : StatutRdv.ARappeler;
        var modifiees = await db.RendezVous
            .Where(r => r.Id == id && r.Statut == StatutRdv.EnAttente)
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.Statut, statut).SetProperty(x => x.TraiteLe, maintenant)
                .SetProperty(x => x.NotificationClient, NotificationEnCours).SetProperty(x => x.NotificationLe, maintenant), ct);
        if (modifiees == 0)
            return new ResultatDecision(EtatDecision.DejaTraitee);

        return new ResultatDecision(EtatDecision.Faite, await NotifierAsync(demande, valider));
    }

    /// <summary>Le client ne vient plus : le créneau se libère. Aucun message ne part, c'est le client qui a prévenu (ou le garage l'appelle).</summary>
    public async Task<bool> AnnulerAsync(Guid id, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        return await db.RendezVous.Where(r => r.Id == id && r.Statut != StatutRdv.Annule)
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.Statut, StatutRdv.Annule).SetProperty(x => x.TraiteLe, maintenant)
                .SetProperty(x => x.NotificationClient, (string?)null), ct) == 1;
    }

    /// <summary>Départs d'une journée pour déplacer ce rendez-vous : sa propre place compte comme libre.</summary>
    public async Task<List<(DateTimeOffset Debut, bool Libre)>?> JourneePourDeplacerAsync(Guid id, DateOnly jour, CancellationToken ct)
    {
        var rdv = await db.RendezVous.AsNoTracking().Include(r => r.Service).SingleOrDefaultAsync(r => r.Id == id, ct);
        if (rdv is null)
            return null;
        var poste = Postes.Pour(rdv.Service.Categorie);
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var maintenant = horloge.GetUtcNow();
        return CalculCreneaux.Journee(reglages, poste, await OccupesAsync(db, poste, maintenant, ct, id), rdv.Fin - rdv.Debut, maintenant, jour);
    }

    /// <summary>
    /// Met le rendez-vous à une autre heure et prévient le client. À faire après l'accord du client : le rendez-vous devient validé.
    /// </summary>
    public async Task<ResultatDecision> DeplacerAsync(Guid id, DateTimeOffset debut, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var debutUtc = debut.ToUniversalTime();
        DemandeRdv? demande;
        await using (var verrou = new AounAutoDbContext(options))
        await using (var transaction = await verrou.Database.BeginTransactionAsync(ct))
        {
            await verrou.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({VerrouPlanning})", ct);
            demande = await verrou.RendezVous.Include(r => r.Client).Include(r => r.Service).SingleOrDefaultAsync(r => r.Id == id, ct);
            if (demande is null)
                return new ResultatDecision(EtatDecision.Introuvable);
            if (demande.Statut == StatutRdv.Annule || (demande.Statut == StatutRdv.Valide && demande.Debut == debutUtc))
                return new ResultatDecision(EtatDecision.DejaTraitee);
            var poste = Postes.Pour(demande.Service.Categorie);
            var reglages = await verrou.Reglages.AsNoTracking().SingleAsync(ct);
            var duree = demande.Fin - demande.Debut;
            if (!CalculCreneaux.EstLibre(reglages, poste, await OccupesAsync(verrou, poste, maintenant, ct, id), debutUtc, duree, maintenant))
                return new ResultatDecision(EtatDecision.CreneauIndisponible);
            (demande.Debut, demande.Fin, demande.Statut, demande.TraiteLe) = (debutUtc, debutUtc + duree, StatutRdv.Valide, maintenant);
            (demande.NotificationClient, demande.NotificationLe) = (NotificationEnCours, maintenant);
            await verrou.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        return new ResultatDecision(EtatDecision.Faite, await NotifierAsync(demande, true));
    }

    /// <summary>Premier départ libre pour ce service à partir d'un jour, sans reprendre un créneau de <paramref name="sauf"/>.</summary>
    public async Task<DateTimeOffset?> PremierLibreAsync(Service service, DateOnly du, int jours, IReadOnlySet<DateTimeOffset> sauf, CancellationToken ct)
    {
        var poste = Postes.Pour(service.Categorie);
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var maintenant = horloge.GetUtcNow();
        var occupes = await OccupesAsync(db, poste, maintenant, ct);
        for (var jour = du; jour < du.AddDays(jours); jour = jour.AddDays(1))
            foreach (var (debut, libre) in CalculCreneaux.Journee(reglages, poste, occupes, Duree(service), AuPlusTot(reglages, maintenant), jour))
                if (libre && !sauf.Contains(debut))
                    return debut.ToUniversalTime();
        return null;
    }

    /// <summary>Renvoie au client un message de décision qui n'est pas parti ; null s'il n'y a rien à renvoyer.</summary>
    public async Task<string?> RenvoyerNotificationAsync(Guid id, CancellationToken ct)
    {
        var demande = await db.RendezVous.AsNoTracking().Include(r => r.Client).Include(r => r.Service)
            .SingleOrDefaultAsync(r => r.Id == id, ct);
        if (demande is null)
            return null;

        // Réserve l'envoi : un double clic n'envoie qu'un message.
        var maintenant = horloge.GetUtcNow();
        var limite = maintenant - NotificationInterrompue;
        var reserve = await db.RendezVous
            .Where(r => r.Id == id && r.Statut != StatutRdv.EnAttente
                        && (r.NotificationClient!.StartsWith("échec")
                            || (r.NotificationClient == NotificationEnCours && r.NotificationLe < limite)))
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.NotificationClient, NotificationEnCours)
                .SetProperty(x => x.NotificationLe, maintenant), ct);
        return reserve == 0 ? null : await NotifierAsync(demande, demande.Statut == StatutRdv.Valide);
    }

    /// <summary>Faux si le client n'a pas été prévenu de la décision : l'appli propose alors de renvoyer le message.</summary>
    public static bool ARenvoyer(DemandeRdv r, DateTimeOffset maintenant) =>
        r.Statut != StatutRdv.EnAttente
        && (r.NotificationClient?.StartsWith("échec", StringComparison.Ordinal) == true
            || (r.NotificationClient == NotificationEnCours && r.NotificationLe < maintenant - NotificationInterrompue));

    /// <summary>
    /// Prévient le client et garde le résultat. La décision est déjà enregistrée : une coupure du téléphone
    /// du gérant ou de Meta ne doit plus interrompre l'envoi, d'où l'absence de jeton d'annulation.
    /// </summary>
    private async Task<string> NotifierAsync(DemandeRdv demande, bool valide)
    {
        string resultat;
        try
        {
            resultat = await PrevenirClientAsync(demande, valide);
        }
        catch (Exception e)
        {
            journal.LogError(e, "Message de décision non envoyé (demande {Id})", demande.Id);
            resultat = "échec : erreur interne";
        }
        var court = resultat.Length > 300 ? resultat[..300] : resultat;
        await db.RendezVous.Where(r => r.Id == demande.Id)
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.NotificationClient, court), CancellationToken.None);
        return resultat;
    }

    private async Task<string> PrevenirClientAsync(DemandeRdv demande, bool valide)
    {
        var ct = CancellationToken.None;
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var nom = string.IsNullOrWhiteSpace(demande.Client.Nom) ? "cher client" : demande.Client.Nom;
        var quand = Format(demande.Debut);
        if (!valide)
            return await messages.PrevenirAsync(demande.Client,
                $"Bonjour {nom}, le créneau du {quand} n'est pas possible. Le garage va vous appeler pour en fixer un autre.",
                ModeleRappel, [nom, quand], AuteurMessage.Agent, ct);

        var adresse = reglages.AdresseRenseignee ? reglages.Adresse.Trim() : reglages.Nom;
        var texte = $"Bonjour {nom}, votre rendez-vous est confirmé : {demande.Service.Nom}, {quand}. Adresse : {adresse}."
            + (string.IsNullOrWhiteSpace(reglages.LienGoogleMaps) ? "" : $" {reglages.LienGoogleMaps}");
        return await messages.PrevenirAsync(demande.Client, texte, ModeleConfirme, [nom, quand, adresse], AuteurMessage.Agent, ct);
    }

    /// <summary>
    /// Alerte de nouveau le gérant pour chaque demande sans réponse dont l'heure d'alerte est passée (chaque minute, Hangfire).
    /// </summary>
    public async Task RelancerAsync(CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        await AccepterSansReponseAsync(maintenant, ct);
        var ids = await db.RendezVous.AsNoTracking()
            .Where(r => r.Statut == StatutRdv.EnAttente && r.Debut > maintenant && (r.ProchaineAlerteLe == null || r.ProchaineAlerteLe <= maintenant))
            .Select(r => r.Id).ToListAsync(ct);
        foreach (var id in ids)
        {
            // Réserve l'alerte avant d'envoyer : deux tâches simultanées n'alertent qu'une fois.
            var reprise = maintenant + RepriseAlerte;
            var reservee = await db.RendezVous
                .Where(r => r.Id == id && r.Statut == StatutRdv.EnAttente && (r.ProchaineAlerteLe == null || r.ProchaineAlerteLe <= maintenant))
                .ExecuteUpdateAsync(r => r.SetProperty(x => x.ProchaineAlerteLe, reprise), ct);
            if (reservee == 1)
                await AlerterGerantAsync(id, ct);
        }
    }

    /// <summary>
    /// Pendant une absence de l'admin, s'il l'a choisi : une demande restée sans réponse après le délai de relance est acceptée.
    /// Son créneau est réservé depuis la demande ; si une voiture a pris le poste entre-temps, elle attend une personne.
    /// </summary>
    private async Task AccepterSansReponseAsync(DateTimeOffset maintenant, CancellationToken ct)
    {
        if (await Remplacements.EnCoursAsync(db, maintenant, ct) is not { AccepterRendezVous: true })
            return;
        var limite = maintenant.AddMinutes(-await db.Reglages.AsNoTracking().Select(r => r.DelaiRelanceMinutes).SingleAsync(ct));
        foreach (var id in await db.RendezVous.AsNoTracking()
                     .Where(r => r.Statut == StatutRdv.EnAttente && r.Debut > maintenant && r.CreeLe <= limite).Select(r => r.Id).ToListAsync(ct))
        {
            try
            {
                await DeciderAsync(id, true, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                journal.LogError(e, "Rendez-vous {Id} non accepté tout seul ; il reste à valider", id);
            }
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
        var numeros = new List<string>();
        if (NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var admin))
            numeros.Add(admin);
        if (await Remplacements.EnCoursAsync(db, horloge.GetUtcNow(), ct) is { } remplacant && remplacant.Telephone != admin)
            numeros.Add(remplacant.Telephone);
        if (numeros.Count == 0)
        {
            journal.LogWarning("Comptes:TelephoneGerant manquant : demande de rendez-vous {Id} visible seulement dans l'appli", id);
            return;
        }
        var demande = await db.RendezVous.AsNoTracking().Include(r => r.Client).Include(r => r.Service).SingleAsync(r => r.Id == id, ct);
        try
        {
            // Un seul envoi réussi suffit : la relance ne doit pas écrire deux fois à celui qui a déjà reçu l'alerte.
            Exception? echec = null;
            var partis = 0;
            foreach (var numero in numeros)
            {
                try
                {
                    await envoi.EnvoyerModeleAvecBoutonsAsync(numero, ModeleAlerte, "fr",
                        [$"{demande.Client.Nom ?? "Client"} ({demande.Client.Telephone})", DescriptionPourGerant(demande), Format(demande.Debut)],
                        [PrefixeValider + id, PrefixeRefuser + id], ct);
                    partis++;
                }
                catch (Exception e) when (!ct.IsCancellationRequested)
                {
                    echec = e;
                }
            }
            if (partis == 0 && echec is not null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(echec);
            // Alerte partie : la suivante attend le délai complet réglé par le gérant.
            var delai = await db.Reglages.AsNoTracking().Select(r => r.DelaiRelanceMinutes).SingleAsync(ct);
            var prochaine = horloge.GetUtcNow().AddMinutes(delai);
            await db.RendezVous.Where(r => r.Id == id).ExecuteUpdateAsync(r => r.SetProperty(x => x.ProchaineAlerteLe, prochaine), ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            journal.LogError(e, "Alerte de rendez-vous {Id} non envoyée au gérant ; nouvel essai dans quelques minutes", id);
        }
    }

    /// <summary>
    /// Ce qui occupe un type de poste : rendez-vous validés ou en attente, et voitures à l'atelier.
    /// </summary>
    private static async Task<List<Creneau>> OccupesAsync(AounAutoDbContext db, TypePoste poste, DateTimeOffset maintenant, CancellationToken ct,
        Guid? sauf = null)
    {
        var rdv = await db.RendezVous.AsNoTracking()
            .Where(r => r.Fin > maintenant && r.Id != sauf && (r.Statut == StatutRdv.EnAttente || r.Statut == StatutRdv.Valide))
            .Select(r => new { r.Service.Categorie, r.Debut, r.Fin }).ToListAsync(ct);
        return [.. rdv.Where(r => Postes.Pour(r.Categorie) == poste).Select(r => new Creneau(r.Debut, r.Fin)),
                .. await VoituresAsync(db, poste, maintenant, ct)];
    }

    /// <summary>
    /// Voitures reçues ou en cours, jusqu'à leur fin prévue. Si elle est dépassée, on ne sait pas quand le poste
    /// sera libre : il reste occupé jusqu'à la fin de la journée, sauf si le gérant donne une nouvelle durée.
    /// </summary>
    private static async Task<List<Creneau>> VoituresAsync(AounAutoDbContext db, TypePoste poste, DateTimeOffset maintenant, CancellationToken ct)
    {
        var demain = DateOnly.FromDateTime(HeureTunisie.De(maintenant).DateTime).AddDays(1);
        var finDeJournee = HeureTunisie.Le(demain, TimeOnly.MinValue);
        var voitures = await db.Passages.AsNoTracking()
            .Where(p => p.Poste == poste && (p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours))
            .Select(p => new { p.RecueLe, p.FinPrevueLe }).ToListAsync(ct);
        return voitures.Select(v => new Creneau(v.RecueLe, v.FinPrevueLe > maintenant ? v.FinPrevueLe : finDeJournee)).ToList();
    }

    private async Task<(Service? Service, string? Erreur)> TrouverServiceAsync(string nom, CancellationToken ct)
    {
        var cherche = TexteSimple.Simplifier(nom.Trim());
        var actifs = await db.Services.AsNoTracking().Where(s => s.Actif).ToListAsync(ct);
        var exact = actifs.Where(s => TexteSimple.Simplifier(s.Nom) == cherche).ToList();
        if (exact.Count == 1)
            return (exact[0], null);
        // Sinon le nom qui contient l'expression entière, et en dernier recours tous ses mots dans n'importe quel ordre.
        var proches = cherche.Length == 0 ? [] : actifs.Where(s => TexteSimple.Simplifier(s.Nom).Contains(cherche, StringComparison.Ordinal)).ToList();
        var mots = cherche.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (proches.Count == 0 && mots.Length > 0)
            proches = actifs.Where(s => mots.All(m => TexteSimple.Simplifier(s.Nom).Contains(m, StringComparison.Ordinal))).ToList();
        return proches.Count switch
        {
            1 => (proches[0], null),
            0 => (null, $"Service inconnu : « {nom} ». Services proposés : {string.Join(" ; ", actifs.Select(s => s.Nom))}."),
            _ => (null, $"Plusieurs services correspondent : {string.Join(" ; ", proches.Select(s => s.Nom))}. Demande au client lequel."),
        };
    }

    /// <summary>Le service, et pour une demande de l'appli le véhicule (même paramètre du modèle WhatsApp, rien à faire approuver).</summary>
    private static string DescriptionPourGerant(DemandeRdv demande) =>
        demande.Origine == OrigineRdv.Application && !string.IsNullOrWhiteSpace(demande.VehiculeDescription)
            ? $"{demande.Service.Nom} – {demande.VehiculeDescription} (appli)"
            : demande.Service.Nom;

    private static TimeSpan Duree(Service service) =>
        service.DureeMinutes is { } minutes ? TimeSpan.FromMinutes(minutes) : DureeParDefaut;
}
