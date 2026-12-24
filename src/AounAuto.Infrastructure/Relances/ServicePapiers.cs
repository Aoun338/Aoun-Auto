using System.Globalization;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Relances;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Notifications;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Relances;

public sealed record PapierAEcheance(TypePapier Type, DateOnly Date);

/// <summary>Une voiture dont un papier arrive à sa date. <paramref name="Echec"/> : le message n'est pas parti.</summary>
public sealed record PapiersDus(Guid VehiculeId, Guid ClientId, string? Client, string Telephone, string Immatriculation, string? Modele,
    List<PapierAEcheance> Papiers, string? Echec);

public sealed record PapierFait(Guid Id, string? Client, string Telephone, string Immatriculation, TypePapier Type, DateOnly Echeance, EtatRelance Etat,
    DateTimeOffset Le, string? Par, string? Resultat);

/// <summary>
/// Prévient le client avant la fin de son contrôle technique et de son assurance. Les dates viennent du formulaire de réception :
/// le client les donne pour être prévenu, l'accord pour les offres n'est donc pas demandé en plus. « STOP » arrête ces rappels.
/// </summary>
public sealed class ServicePapiers(AounAutoDbContext db, MessagesClient messages, ServiceNotifications notifications, TimeProvider horloge)
{
    /// <summary>
    /// Modèle Meta à faire valider (Marketing) :
    /// « Bonjour {{1}}, votre voiture {{2}} a une échéance proche : {{3}}. Pensez à la renouveler à temps. Répondez STOP pour ne plus recevoir ces rappels. »
    /// </summary>
    public const string Modele = "papiers_voiture";

    public async Task<List<PapiersDus>> DusAsync(CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var jour = HeureTunisie.Jour(maintenant);
        var limite = jour.AddDays(await db.Reglages.AsNoTracking().Select(r => r.PapiersJoursAvant).SingleAsync(ct));
        var voitures = await db.Vehicules.AsNoTracking().Include(v => v.Client)
            .Where(v => !v.Client.RefuseRappels
                        && ((v.ControleTechniqueLe >= jour && v.ControleTechniqueLe <= limite) || (v.AssuranceLe >= jour && v.AssuranceLe <= limite))).ToListAsync(ct);
        if (voitures.Count == 0)
            return [];

        var ids = voitures.Select(v => v.Id).ToList();
        var traces = await db.RappelsPapiers.AsNoTracking().Where(r => ids.Contains(r.VehiculeId) && r.Echeance >= jour).ToListAsync(ct);
        // Voiture vendue : la même plaque est revenue depuis avec un autre client, l'ancien propriétaire n'est plus prévenu.
        var plaques = voitures.Select(v => Plaque(v.Immatriculation)).ToList();
        var dernieres = (await db.Vehicules.AsNoTracking().Where(v => plaques.Contains(v.Immatriculation.Replace(" ", "").ToUpper()))
            .Select(v => new { v.Id, v.Immatriculation, Le = db.Passages.Where(p => p.VehiculeId == v.Id).Max(p => (DateTimeOffset?)p.RecueLe) }).ToListAsync(ct))
            .GroupBy(v => Plaque(v.Immatriculation)).ToDictionary(g => g.Key, g => g.MaxBy(v => v.Le ?? DateTimeOffset.MinValue)!.Id);

        var dus = new List<PapiersDus>();
        foreach (var v in voitures.Where(v => dernieres[Plaque(v.Immatriculation)] == v.Id))
        {
            string? echec = null;
            var papiers = new List<PapierAEcheance>();
            foreach (var (type, date) in new[] { (TypePapier.ControleTechnique, v.ControleTechniqueLe), (TypePapier.Assurance, v.AssuranceLe) })
            {
                if (date is not { } d || d < jour || d > limite)
                    continue;
                var trace = traces.SingleOrDefault(t => t.VehiculeId == v.Id && t.Type == type && t.Echeance == d);
                if (trace is not null && !trace.Echoue(maintenant))
                    continue;
                if (trace is not null)
                    echec = trace.Resultat == RelanceEntretien.EnCours ? "envoi interrompu" : trace.Resultat;
                papiers.Add(new PapierAEcheance(type, d));
            }
            if (papiers.Count > 0)
                dus.Add(new PapiersDus(v.Id, v.ClientId, v.Client.Nom, v.Client.Telephone, v.Immatriculation, v.Modele, papiers.OrderBy(p => p.Date).ToList(), echec));
        }
        return dus.OrderBy(d => d.Papiers[0].Date).ThenBy(d => d.Immatriculation, StringComparer.Ordinal).ToList();
    }

    /// <summary>Ce qui a été fait depuis 60 jours.</summary>
    public async Task<List<PapierFait>> FaitsAsync(CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var depuis = maintenant.AddDays(-60);
        return (await db.RappelsPapiers.AsNoTracking().Where(r => r.Le >= depuis).OrderByDescending(r => r.Le).Take(100)
                .Join(db.Vehicules.Include(v => v.Client), r => r.VehiculeId, v => v.Id, (r, v) => new { r, v.Immatriculation, v.Client.Nom, v.Client.Telephone }).ToListAsync(ct))
            .Where(x => !x.r.Echoue(maintenant)).OrderByDescending(x => x.r.Le)
            .Select(x => new PapierFait(x.r.Id, x.Nom, x.Telephone, x.Immatriculation, x.r.Type, x.r.Echeance, x.r.Etat, x.r.Le, x.r.Par, x.r.Resultat)).ToList();
    }

    /// <summary>Chaque matin, si l'admin n'a pas coupé l'envoi. Un envoi raté n'est pas répété : il reste sur la page, avec la raison.</summary>
    public async Task ExecuterAsync(CancellationToken ct)
    {
        if (!await db.Reglages.AsNoTracking().Select(r => r.PapiersAutomatiques).SingleAsync(ct))
            return;
        foreach (var d in (await DusAsync(ct)).Where(d => d.Echec is null))
            await EnvoyerAsync(d, null, ct);
    }

    /// <summary>Envoie le rappel d'une voiture ; null s'il n'est plus à faire.</summary>
    public async Task<string?> EnvoyerAsync(Guid vehiculeId, string? par, CancellationToken ct) =>
        (await DusAsync(ct)).SingleOrDefault(d => d.VehiculeId == vehiculeId) is { } du ? await EnvoyerAsync(du, par, ct) : null;

    /// <summary>Le garage a appelé le client, ou ne veut pas de rappel pour ces dates.</summary>
    public async Task<bool> ClasserAsync(Guid vehiculeId, EtatRelance etat, string? par, CancellationToken ct) =>
        (await DusAsync(ct)).SingleOrDefault(d => d.VehiculeId == vehiculeId) is { } du && (await NoterAsync(du, etat, par, null, ct)).Count > 0;

    private async Task<string?> EnvoyerAsync(PapiersDus du, string? par, CancellationToken ct)
    {
        // La trace est écrite avant l'envoi : l'index unique empêche un second message.
        var pris = await NoterAsync(du, EtatRelance.Envoyee, par, RelanceEntretien.EnCours, ct);
        if (pris.Count == 0)
            return null;
        var client = await db.Clients.AsNoTracking().SingleAsync(c => c.Id == du.ClientId, ct);
        var nom = string.IsNullOrWhiteSpace(du.Client) ? "cher client" : du.Client;
        var voiture = string.IsNullOrWhiteSpace(du.Modele) ? du.Immatriculation : $"{du.Modele} ({du.Immatriculation})";
        var echeances = string.Join(" et ", pris.Select(p => $"{Papiers.Nom(p.Papier.Type)} le {p.Papier.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}"));
        var texte = $"Bonjour {nom}, votre voiture {voiture} a une échéance proche : {echeances}. Pensez à la renouveler à temps.";
        var resultat = await notifications.EnvoyerAuClientAsync(du.ClientId, new Notification("Papiers de votre voiture", texte, "/"), ct) > 0
            ? "notification"
            : await messages.PrevenirAsync(client, texte + " Répondez STOP pour ne plus recevoir ces rappels.", Modele, [nom, voiture, echeances], AuteurMessage.Agent, ct);
        var court = resultat.Length > RelanceEntretien.ResultatMaximum ? resultat[..RelanceEntretien.ResultatMaximum] : resultat;
        var ids = pris.Select(p => p.Id).ToList();
        await db.RappelsPapiers.Where(r => ids.Contains(r.Id)).ExecuteUpdateAsync(r => r.SetProperty(x => x.Resultat, court), CancellationToken.None);
        return court;
    }

    /// <summary>Écrit la trace de chaque papier ; ne renvoie que ceux dont personne d'autre ne s'occupait au même moment.</summary>
    private async Task<List<(Guid Id, PapierAEcheance Papier)>> NoterAsync(PapiersDus du, EtatRelance etat, string? par, string? resultat, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var pris = new List<(Guid, PapierAEcheance)>();
        foreach (var p in du.Papiers)
        {
            var ancien = await db.RappelsPapiers.AsNoTracking().SingleOrDefaultAsync(r => r.VehiculeId == du.VehiculeId && r.Type == p.Type && r.Echeance == p.Date, ct);
            if (ancien is not null)
            {
                // Nouvel essai après un échec : une seule requête, donc un double appui n'envoie qu'un message.
                if (ancien.Echoue(maintenant)
                    && await db.RappelsPapiers.Where(r => r.Id == ancien.Id && r.Resultat == ancien.Resultat && r.Le == ancien.Le)
                        .ExecuteUpdateAsync(r => r.SetProperty(x => x.Etat, etat).SetProperty(x => x.Par, par).SetProperty(x => x.Resultat, resultat)
                            .SetProperty(x => x.Le, maintenant), ct) == 1)
                    pris.Add((ancien.Id, p));
                continue;
            }
            var trace = new RappelPapier { VehiculeId = du.VehiculeId, Type = p.Type, Echeance = p.Date, Etat = etat, Par = par, Resultat = resultat, Le = maintenant };
            db.RappelsPapiers.Add(trace);
            try
            {
                await db.SaveChangesAsync(ct);
                pris.Add((trace.Id, p));
            }
            catch (DbUpdateException)
            {
                // Écrite par quelqu'un d'autre entre-temps.
            }
            db.ChangeTracker.Clear();
        }
        return pris;
    }

    private static string Plaque(string immatriculation) => immatriculation.Replace(" ", "").ToUpperInvariant();
}
