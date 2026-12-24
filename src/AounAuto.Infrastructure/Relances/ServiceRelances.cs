using System.Globalization;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Relances;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Notifications;
using AounAuto.Infrastructure.RendezVous;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Relances;

/// <summary>Un entretien qui arrive à échéance. <paramref name="PassageId"/> est le passage qui l'a prévu.</summary>
/// <param name="PeutEcrire">Le client a accepté les offres : un rappel est un message marketing pour Meta. Sinon, on l'appelle.</param>
public sealed record EntretienDu(Guid PassageId, Guid ClientId, Guid VehiculeId, string? Client, string Telephone, string Immatriculation, string? Modele,
    int? ServiceId, string Prestation, Categorie Categorie, DateOnly FaitLe, DateOnly? Echeance, SourceEcheance Source, int? ProchainKilometrage,
    string? AFairePlusTard, bool PeutEcrire, string? Echec);

public sealed record RelanceFaite(Guid PassageId, string? Client, string Telephone, string Immatriculation, string Prestation, DateOnly? Echeance,
    EtatRelance Etat, DateTimeOffset Le, string? Par, string? Resultat, string? RendezVous);

public sealed record ApercuRelance(string Texte, DateTimeOffset? Creneau, string Canal);

/// <summary>
/// Agent Relances : trouve les entretiens qui arrivent à échéance, prépare le message avec un créneau libre, et transforme
/// la réponse du client en demande de rendez-vous. Le gérant valide toujours le rendez-vous.
/// </summary>
public sealed class ServiceRelances(AounAutoDbContext db, ServiceRendezVous rendezVous, MessagesClient messages, ServiceNotifications notifications,
    TimeProvider horloge)
{
    /// <summary>
    /// Modèle Meta à faire valider (Marketing), 3 boutons de réponse rapide « Réserver », « Autre jour », « STOP » :
    /// « Bonjour {{1}}, un entretien est à prévoir pour votre voiture {{2}} : {{3}}, vers le {{4}}. Créneau libre : {{5}}. »
    /// </summary>
    public const string Modele = "entretien_a_prevoir";
    public const string Prefixe = "relance:";
    private const string Reserver = "reserver", AutreJour = "autre", Stop = "stop";

    /// <summary>Après un message ou un appel, ce client est laissé tranquille, même si une autre prestation arrive à échéance.</summary>
    public const int JoursDeRepos = 30;

    /// <summary>Une échéance dépassée depuis plus longtemps ne part plus seule : la voiture a sans doute été entretenue ailleurs.</summary>
    public const int RetardMaximumAutomatique = 60;

    private const int AnneesHistorique = 4;

    /// <summary>Les entretiens à rappeler, le plus urgent d'abord ; en dernier ceux dont on ne connaît que le kilométrage.</summary>
    public async Task<List<EntretienDu>> ARappelerAsync(CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var jour = HeureTunisie.Jour(maintenant);
        var limite = jour.AddDays(await db.Reglages.AsNoTracking().Select(r => r.RelanceJoursAvant).SingleAsync(ct));
        var depuis = maintenant.AddYears(-AnneesHistorique);

        var visites = await db.Passages.AsNoTracking().Where(p => p.RecueLe >= depuis)
            .Select(p => new
            {
                p.Id, p.ClientId, p.VehiculeId, p.ServiceId, p.Etape, p.RecueLe, p.Vehicule.Immatriculation, p.Vehicule.Modele, p.Poste,
                CompteRendu = db.ComptesRendusMecanique.Where(c => c.PassageId == p.Id)
                    .Select(c => new { c.Kilometrage, c.ProchainKilometrage, c.ProchaineDate, c.AFairePlusTard }).FirstOrDefault(),
                Compteur = db.Inspections.Where(i => i.PassageId == p.Id).Select(i => i.Kilometrage).FirstOrDefault(),
            }).ToListAsync(ct);
        var rythmes = await db.RythmesEntretien.AsNoTracking().ToDictionaryAsync(r => r.ServiceId, r => r.Mois, ct);
        var services = await db.Services.AsNoTracking().ToDictionaryAsync(s => s.Id, ct);
        var relances = await db.RelancesEntretien.AsNoTracking().ToListAsync(ct);
        var parPassage = relances.ToDictionary(r => r.PassageId);
        var clientsEnRepos = relances.Where(r => r.Etat != EtatRelance.Ignoree && !r.Echouee(maintenant) && r.Le > maintenant.AddDays(-JoursDeRepos))
            .Select(r => r.ClientId).ToHashSet();
        var rdvs = (await db.RendezVous.AsNoTracking()
            .Where(r => r.Debut > maintenant && (r.Statut == StatutRdv.EnAttente || r.Statut == StatutRdv.Valide))
            .Select(r => new { r.ClientId, r.VehiculeId, r.Service.Categorie }).ToListAsync(ct)).ToLookup(r => r.ClientId);

        var dus = new List<EntretienDu>();
        // La voiture se reconnaît à sa plaque : si elle a changé de propriétaire, c'est le dernier venu qu'on prévient.
        foreach (var voiture in visites.GroupBy(v => Plaque(v.Immatriculation)))
        {
            if (voiture.Any(v => v.Etape is EtapePassage.Recue or EtapePassage.EnCours))
                continue; // elle est au garage : on en parle au comptoir
            var derniere = voiture.MaxBy(v => v.RecueLe)!;
            if (clientsEnRepos.Contains(derniere.ClientId))
                continue;
            var releves = voiture.Where(v => (v.CompteRendu?.Kilometrage ?? v.Compteur) is not null)
                .Select(v => new Releve(HeureTunisie.Jour(v.RecueLe), v.CompteRendu?.Kilometrage ?? v.Compteur!.Value)).ToList();
            var candidats = new List<EntretienDu>();
            // Travaux écrits à la main (sans service) : un groupe par poste.
            foreach (var parService in voiture.GroupBy(v => (v.ServiceId, Poste: v.ServiceId is null ? v.Poste : (TypePoste?)null)))
            {
                // Seule la dernière fois compte : une vidange plus récente efface l'échéance de la précédente.
                var v = parService.MaxBy(x => x.RecueLe)!;
                var relance = parPassage.GetValueOrDefault(v.Id);
                if (relance is not null && !relance.Echouee(maintenant))
                    continue;
                var fait = HeureTunisie.Jour(v.RecueLe);
                var echeance = CalculEcheance.Pour(fait, v.CompteRendu?.ProchaineDate, v.CompteRendu?.ProchainKilometrage, releves,
                    v.ServiceId is { } sid && rythmes.TryGetValue(sid, out var mois) ? mois : null);
                if (echeance is null || echeance.Date > limite)
                    continue;
                var service = v.ServiceId is { } s ? services.GetValueOrDefault(s) : null;
                var categorie = service?.Categorie ?? CategorieDe(v.Poste);
                if (rdvs[derniere.ClientId].Any(r => r.Categorie == categorie && (r.VehiculeId is null || r.VehiculeId == derniere.VehiculeId)))
                    continue; // il vient déjà
                candidats.Add(new EntretienDu(v.Id, derniere.ClientId, derniere.VehiculeId, null, "", derniere.Immatriculation, derniere.Modele,
                    service?.Id, CalculEcheance.NomCourt(service?.Nom), categorie, fait, echeance.Date, echeance.Source, v.CompteRendu?.ProchainKilometrage,
                    v.CompteRendu?.AFairePlusTard, false, relance is null ? null : relance.Resultat == RelanceEntretien.EnCours ? "envoi interrompu" : relance.Resultat));
            }
            // Un seul rappel par voiture : le plus urgent. Les autres viendront après le délai de repos.
            if (candidats.OrderBy(c => c.Echeance ?? DateOnly.MaxValue).FirstOrDefault() is { } premier)
                dus.Add(premier);
        }

        var ids = dus.Select(d => d.ClientId).Distinct().ToList();
        var clients = await db.Clients.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        return dus.Select(d => d with { Client = clients[d.ClientId].Nom, Telephone = clients[d.ClientId].Telephone, PeutEcrire = clients[d.ClientId].AccepteOffres })
            .OrderBy(d => d.Echeance ?? DateOnly.MaxValue).ThenBy(d => d.Immatriculation, StringComparer.Ordinal).ToList();
    }

    /// <summary>Ce qui a été fait depuis 60 jours, avec le rendez-vous que le client a pris depuis.</summary>
    public async Task<List<RelanceFaite>> FaitesAsync(CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var depuis = maintenant.AddDays(-60);
        var lignes = (await db.RelancesEntretien.AsNoTracking().Where(r => r.Le >= depuis).OrderByDescending(r => r.Le).Take(100)
            .Join(db.Clients, r => r.ClientId, c => c.Id, (r, c) => new { r, c })
            .Join(db.Vehicules, x => x.r.VehiculeId, v => v.Id, (x, v) => new { x.r, x.c, v.Immatriculation }).ToListAsync(ct))
            .Where(x => !x.r.Echouee(maintenant)).OrderByDescending(x => x.r.Le).ToList();
        var ids = lignes.Select(l => l.c.Id).ToList();
        var rdvs = await db.RendezVous.AsNoTracking().Include(r => r.Service)
            .Where(r => ids.Contains(r.ClientId) && r.CreeLe >= depuis && r.Statut != StatutRdv.Annule).ToListAsync(ct);
        var services = await db.Services.AsNoTracking().ToDictionaryAsync(s => s.Id, ct);
        return lignes.Select(l =>
        {
            var service = l.r.ServiceId is { } s ? services.GetValueOrDefault(s) : null;
            var rdv = l.r.Etat == EtatRelance.Ignoree ? null : rdvs.Where(r => r.ClientId == l.c.Id && r.CreeLe >= l.r.Le
                    && (service is null || r.Service.Categorie == service.Categorie) && (r.VehiculeId is null || r.VehiculeId == l.r.VehiculeId))
                .MinBy(r => r.CreeLe);
            return new RelanceFaite(l.r.PassageId, l.c.Nom, l.c.Telephone, l.Immatriculation, CalculEcheance.NomCourt(service?.Nom), l.r.Echeance, l.r.Etat,
                l.r.Le, l.r.Par, l.r.Resultat, rdv is null ? null : ServiceRendezVous.Format(rdv.Debut) + rdv.Statut switch
                {
                    StatutRdv.EnAttente => " (à valider)", StatutRdv.ARappeler => " (à rappeler)", _ => "",
                });
        }).ToList();
    }

    /// <summary>Le message tel qu'il partirait maintenant ; rien n'est envoyé.</summary>
    public async Task<ApercuRelance?> ApercuAsync(Guid passageId, CancellationToken ct)
    {
        if ((await ARappelerAsync(ct)).SingleOrDefault(e => e.PassageId == passageId) is not { } entretien)
            return null;
        var creneau = await CreneauAsync(entretien, ct);
        var parNotification = await db.AbonnementsPush.AnyAsync(a => a.ClientId == entretien.ClientId, ct);
        return new ApercuRelance(Texte(entretien, creneau) + (parNotification ? "" : FinWhatsApp(creneau)), creneau, parNotification ? "notification" : "WhatsApp");
    }

    /// <summary>Envoie un rappel. Null si cet entretien n'est plus à rappeler (déjà fait, rendez-vous pris…).</summary>
    public async Task<string?> EnvoyerAsync(Guid passageId, string? par, CancellationToken ct) =>
        (await ARappelerAsync(ct)).SingleOrDefault(e => e.PassageId == passageId) is { PeutEcrire: true } entretien
            ? await EnvoyerAsync(entretien, par, ct)
            : null;

    /// <summary>Envoie tous les rappels possibles, un client à la fois ; renvoie le nombre de messages partis et d'échecs.</summary>
    public async Task<(int Partis, int Echecs)> EnvoyerToutAsync(string? par, Func<EntretienDu, bool>? choisir, CancellationToken ct)
    {
        var (partis, echecs) = (0, 0);
        var clients = new HashSet<Guid>(); // deux voitures à échéance : un seul message aujourd'hui
        foreach (var e in (await ARappelerAsync(ct)).Where(e => e is { PeutEcrire: true, Echeance: not null } && (choisir is null || choisir(e))))
        {
            if (!clients.Add(e.ClientId))
                continue;
            if (await EnvoyerAsync(e, par, ct) is not { } resultat)
                continue;
            if (resultat.StartsWith("échec", StringComparison.Ordinal))
                echecs++;
            else
                partis++;
        }
        return (partis, echecs);
    }

    /// <summary>Chaque matin, si l'admin a choisi l'envoi automatique et que le garage est ouvert ce jour-là.</summary>
    public async Task ExecuterAsync(CancellationToken ct)
    {
        var jour = HeureTunisie.Jour(horloge.GetUtcNow());
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        if (!reglages.RelancesAutomatiques || reglages.JoursFermeture.Contains(jour.DayOfWeek))
            return;
        // Un envoi raté n'est pas répété chaque matin : il reste sur la page, avec la raison.
        await EnvoyerToutAsync(null, e => e.Echec is null && e.Echeance >= jour.AddDays(-RetardMaximumAutomatique), ct);
    }

    /// <summary>Le garage a appelé le client, ou ne veut pas de rappel pour cette échéance.</summary>
    public async Task<bool> ClasserAsync(Guid passageId, EtatRelance etat, string? par, CancellationToken ct) =>
        (await ARappelerAsync(ct)).SingleOrDefault(e => e.PassageId == passageId) is { } entretien
        && await NoterAsync(entretien, etat, par, null, null, ct);

    private async Task<string?> EnvoyerAsync(EntretienDu e, string? par, CancellationToken ct)
    {
        var creneau = await CreneauAsync(e, ct);
        // La trace est écrite avant l'envoi : l'index unique empêche un second message.
        if (!await NoterAsync(e, EtatRelance.Envoyee, par, RelanceEntretien.EnCours, creneau, ct))
            return null;
        var client = await db.Clients.AsNoTracking().SingleAsync(c => c.Id == e.ClientId, ct);
        string resultat;
        var atteints = await notifications.EnvoyerAuClientAsync(e.ClientId, new Notification("Entretien à prévoir", Texte(e, creneau), "/reserver"), ct);
        if (atteints > 0)
            resultat = "notification";
        else
        {
            var relance = await db.RelancesEntretien.AsNoTracking().Where(r => r.PassageId == e.PassageId).Select(r => r.Id).SingleAsync(ct);
            resultat = await messages.PrevenirAsync(client, Texte(e, creneau) + FinWhatsApp(creneau), Modele,
                [Nom(e), Voiture(e), e.Prestation, Date(e), creneau is { } c ? ServiceRendezVous.Format(c) : "à choisir avec vous"],
                AuteurMessage.Agent, ct, [$"{Prefixe}{Reserver}:{relance}", $"{Prefixe}{AutreJour}:{relance}", $"{Prefixe}{Stop}:{relance}"]);
        }
        var court = resultat.Length > RelanceEntretien.ResultatMaximum ? resultat[..RelanceEntretien.ResultatMaximum] : resultat;
        await db.RelancesEntretien.Where(r => r.PassageId == e.PassageId)
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.Resultat, court), CancellationToken.None);
        return court;
    }

    /// <summary>Faux si quelqu'un d'autre s'en est occupé au même moment.</summary>
    private async Task<bool> NoterAsync(EntretienDu e, EtatRelance etat, string? par, string? resultat, DateTimeOffset? creneau, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var ancienne = await db.RelancesEntretien.AsNoTracking().SingleOrDefaultAsync(r => r.PassageId == e.PassageId, ct);
        if (ancienne is not null)
        {
            if (!ancienne.Echouee(maintenant))
                return false;
            // Nouvel essai après un échec : une seule requête, donc un double appui n'envoie qu'un message.
            return await db.RelancesEntretien.Where(r => r.Id == ancienne.Id && r.Resultat == ancienne.Resultat && r.Le == ancienne.Le)
                .ExecuteUpdateAsync(r => r.SetProperty(x => x.Etat, etat).SetProperty(x => x.Par, par).SetProperty(x => x.Resultat, resultat)
                    .SetProperty(x => x.CreneauPropose, creneau).SetProperty(x => x.Le, maintenant), ct) == 1;
        }
        db.RelancesEntretien.Add(new RelanceEntretien
        {
            PassageId = e.PassageId, ClientId = e.ClientId, VehiculeId = e.VehiculeId, ServiceId = e.ServiceId, Echeance = e.Echeance,
            Etat = etat, Par = par, Resultat = resultat, CreneauPropose = creneau, Le = maintenant,
        });
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    /// <summary>
    /// Réponse du client à un bouton du modèle ; renvoie le texte à lui répondre, ou null si ce bouton n'est pas à lui.
    /// « Réserver » crée une demande que le gérant valide, comme toutes les autres.
    /// </summary>
    public async Task<string?> RepondreAuBoutonAsync(string charge, string telephone, CancellationToken ct)
    {
        var parties = charge.Split(':');
        if (parties.Length != 3 || !Guid.TryParse(parties[2], out var id)
            || await db.RelancesEntretien.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct) is not { } relance
            || await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == relance.ClientId && c.Telephone == telephone, ct) is not { } client)
            return null;
        if (parties[1] == Stop)
            return "C'est noté, vous ne recevrez plus de rappels ni d'offres.";

        var service = await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == relance.ServiceId && s.Actif, ct);
        if (service is null)
            return await PasserLaMainAsync(client.Id, "Veut un rendez-vous après un rappel d'entretien", ct);
        if (parties[1] == Reserver && relance.CreneauPropose is { } creneau)
        {
            var vehicule = await db.Vehicules.AsNoTracking().SingleOrDefaultAsync(v => v.Id == relance.VehiculeId, ct);
            var resultat = await rendezVous.DemanderEnLigneAsync(client.Id, service, creneau, d =>
            {
                (d.Origine, d.VehiculeId, d.VehiculeDescription, d.Immatriculation) = (OrigineRdv.WhatsApp, vehicule?.Id, vehicule?.Modele, vehicule?.Immatriculation);
                d.Commentaire = "Suite au rappel d'entretien";
            }, ct);
            if (resultat.Id is not null)
                return resultat.Statut == StatutRdv.Valide
                    ? $"Votre rendez-vous est déjà confirmé : {CalculEcheance.NomCourt(service.Nom)}, {ServiceRendezVous.Format(creneau)}."
                    : $"Votre demande est transmise au garage : {CalculEcheance.NomCourt(service.Nom)}, {ServiceRendezVous.Format(creneau)}. "
                      + "Vous recevrez un message ici dès que le gérant aura répondu.";
            if (!resultat.CreneauIndisponible)
                return await PasserLaMainAsync(client.Id, "Veut un rendez-vous après un rappel d'entretien", ct);
        }

        var libres = await rendezVous.ProposerAsync(service.Nom, null, ct);
        if (libres.Creneaux.Count == 0)
            return await PasserLaMainAsync(client.Id, "Veut un rendez-vous après un rappel d'entretien : aucun créneau libre", ct);
        return (parties[1] == Reserver ? "Ce créneau n'est plus disponible. " : "")
               + $"Créneaux libres pour {service.Nom} :\n" + string.Join('\n', libres.Creneaux.Select(c => "- " + ServiceRendezVous.Format(c)))
               + "\nLequel vous convient ? Vous pouvez aussi nous donner un autre jour.";
    }

    private async Task<string> PasserLaMainAsync(Guid clientId, string raison, CancellationToken ct)
    {
        await db.Conversations.Where(c => c.ClientId == clientId)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.Statut, StatutConversation.ATraiter).SetProperty(x => x.RaisonATraiter, raison), ct);
        return "Votre demande est transmise au garage, nous vous répondons très vite pour fixer l'heure.";
    }

    /// <summary>Un créneau libre près de l'échéance, différent de ceux proposés à d'autres clients depuis 3 jours.</summary>
    private async Task<DateTimeOffset?> CreneauAsync(EntretienDu e, CancellationToken ct)
    {
        if (e.ServiceId is not { } id || await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.Actif, ct) is not { } service)
            return null;
        var maintenant = horloge.GetUtcNow();
        var demain = HeureTunisie.Jour(maintenant).AddDays(1);
        var recents = maintenant.AddDays(-3);
        var deja = (await db.RelancesEntretien.AsNoTracking().Where(r => r.CreneauPropose > maintenant && r.Le > recents && r.PassageId != e.PassageId)
            .Select(r => r.CreneauPropose!.Value).ToListAsync(ct)).ToHashSet();
        // Quelques jours avant l'échéance si elle est à venir, sinon dès demain.
        var du = e.Echeance is { } echeance && echeance.AddDays(-3) > demain ? echeance.AddDays(-3) : demain;
        return await rendezVous.PremierLibreAsync(service, du, 14, deja, ct);
    }

    private string Texte(EntretienDu e, DateTimeOffset? creneau) =>
        $"Bonjour {Nom(e)}, un entretien est à prévoir pour votre voiture {Voiture(e)} : {e.Prestation}, vers le {Date(e)}."
        + (creneau is { } c ? $" Créneau libre : {ServiceRendezVous.Format(c)}." : "");

    private static string FinWhatsApp(DateTimeOffset? creneau) =>
        (creneau is null ? " Quel jour vous arrange ?" : " Répondez OUI pour le demander, ou donnez-nous un autre jour.")
        + " STOP pour ne plus recevoir de rappels.";

    private static string Nom(EntretienDu e) => string.IsNullOrWhiteSpace(e.Client) ? "cher client" : e.Client;

    private static string Voiture(EntretienDu e) => string.IsNullOrWhiteSpace(e.Modele) ? e.Immatriculation : $"{e.Modele} ({e.Immatriculation})";

    private string Date(EntretienDu e)
    {
        // Une échéance dépassée ou inconnue prend la date du jour : le client n'a pas à lire une date passée.
        var jour = HeureTunisie.Jour(horloge.GetUtcNow());
        return (e.Echeance is { } d && d > jour ? d : jour).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    private static string Plaque(string immatriculation) => immatriculation.Replace(" ", "").ToUpperInvariant();

    private static Categorie CategorieDe(TypePoste poste) => poste switch
    {
        TypePoste.Lavage => Categorie.Lavage,
        TypePoste.Detailing => Categorie.Detailing,
        _ => Categorie.Mecanique,
    };
}
