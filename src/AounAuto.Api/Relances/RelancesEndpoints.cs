using System.Security.Claims;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Relances;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Relances;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Relances;

public sealed record RythmeDto(int ServiceId, string Service, Categorie Categorie, int? Mois);

public sealed record RelancesDto(List<EntretienDu> ARappeler, List<RelanceFaite> Faites, bool Automatiques, int JoursAvant, decimal CoutMessageUsd,
    List<RythmeDto> Rythmes, List<PapiersDus> Papiers, List<PapierFait> PapiersFaits, bool PapiersAutomatiques, int PapiersJoursAvant);

public sealed record SaisieRythme(int ServiceId, int? Mois);

/// <summary>Papiers = contrôle technique et assurance ; null = réglage inchangé.</summary>
public sealed record SaisieReglagesRelances(bool Automatiques, int JoursAvant, List<SaisieRythme>? Rythmes, bool? PapiersAutomatiques = null, int? PapiersJoursAvant = null);

public sealed record ClassementRelance(EtatRelance Etat);

/// <summary>Relances d'entretien : la liste à rappeler, l'envoi, et les réglages de l'admin.</summary>
public static class RelancesEndpoints
{
    public static IEndpointRouteBuilder MapRelances(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant/relances").RequireAuthorization(AccesModuleHandler.Politique(Modules.Relances)).WithTags("Relances d'entretien");

        groupe.MapGet("", async (AounAutoDbContext db, ServiceRelances relances, ServicePapiers papiers, CancellationToken ct) =>
        {
            var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
            var rythmes = await db.RythmesEntretien.AsNoTracking().ToDictionaryAsync(r => r.ServiceId, r => r.Mois, ct);
            var services = await db.Services.AsNoTracking().Where(s => s.Actif).ToListAsync(ct);
            return new RelancesDto(await relances.ARappelerAsync(ct), await relances.FaitesAsync(ct), reglages.RelancesAutomatiques, reglages.RelanceJoursAvant,
                reglages.CoutMessageMarketingUsd,
                services.OrderByDescending(s => s.Categorie).ThenBy(s => s.Ordre)
                    .Select(s => new RythmeDto(s.Id, CalculEcheance.NomCourt(s.Nom), s.Categorie, rythmes.TryGetValue(s.Id, out var mois) ? mois : null)).ToList(),
                await papiers.DusAsync(ct), await papiers.FaitsAsync(ct), reglages.PapiersAutomatiques, reglages.PapiersJoursAvant);
        });

        groupe.MapGet("/{passageId:guid}/apercu", async (Guid passageId, ServiceRelances relances, CancellationToken ct) =>
            await relances.ApercuAsync(passageId, ct) is { } apercu
                ? Results.Ok(apercu with { Creneau = apercu.Creneau is { } c ? HeureTunisie.De(c) : null })
                : DejaTraite());

        groupe.MapPost("/{passageId:guid}/envoyer", async (Guid passageId, ServiceRelances relances, ClaimsPrincipal moi, CancellationToken ct) =>
            await relances.EnvoyerAsync(passageId, Nom(moi), ct) is { } resultat ? Results.Ok(new { envoiWhatsApp = resultat }) : DejaTraite());

        groupe.MapPost("/envoyer", async (ServiceRelances relances, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var (partis, echecs) = await relances.EnvoyerToutAsync(Nom(moi), null, ct);
            return Results.Ok(new { partis, echecs });
        });

        groupe.MapPost("/{passageId:guid}/classer", async (Guid passageId, ClassementRelance c, ServiceRelances relances, ClaimsPrincipal moi, CancellationToken ct) =>
            c.Etat is not (EtatRelance.Appelee or EtatRelance.Ignoree)
                ? Results.BadRequest(new { erreur = "Choix inconnu." })
                : await relances.ClasserAsync(passageId, c.Etat, Nom(moi), ct) ? Results.NoContent() : DejaTraite());

        groupe.MapPost("/papiers/{vehiculeId:guid}/envoyer", async (Guid vehiculeId, ServicePapiers papiers, ClaimsPrincipal moi, CancellationToken ct) =>
            await papiers.EnvoyerAsync(vehiculeId, Nom(moi), ct) is { } resultat ? Results.Ok(new { envoiWhatsApp = resultat }) : DejaTraite());

        groupe.MapPost("/papiers/{vehiculeId:guid}/classer", async (Guid vehiculeId, ClassementRelance c, ServicePapiers papiers, ClaimsPrincipal moi, CancellationToken ct) =>
            c.Etat is not (EtatRelance.Appelee or EtatRelance.Ignoree)
                ? Results.BadRequest(new { erreur = "Choix inconnu." })
                : await papiers.ClasserAsync(vehiculeId, c.Etat, Nom(moi), ct) ? Results.NoContent() : DejaTraite());

        app.MapPut("/api/admin/relances", async (SaisieReglagesRelances s, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (s.JoursAvant is < 0 or > 60 || s.PapiersJoursAvant is < 1 or > 60)
                return Results.BadRequest(new { erreur = "Le rappel part au plus 60 jours avant l'échéance (au moins 1 jour pour le contrôle technique et l'assurance)." });
            var rythmes = (s.Rythmes ?? []).Where(r => r.Mois is not null).DistinctBy(r => r.ServiceId).ToList();
            if (rythmes.Any(r => r.Mois is < 1 or > RythmeEntretien.MoisMaximum))
                return Results.BadRequest(new { erreur = $"Le rythme se donne en mois, de 1 à {RythmeEntretien.MoisMaximum}." });
            var ids = rythmes.Select(r => r.ServiceId).ToList();
            if (await db.Services.CountAsync(x => ids.Contains(x.Id), ct) != ids.Count)
                return Results.BadRequest(new { erreur = "Prestation inconnue : rechargez la page." });
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.RelancesAutomatiques, s.Automatiques).SetProperty(x => x.RelanceJoursAvant, s.JoursAvant)
                .SetProperty(x => x.PapiersAutomatiques, x => s.PapiersAutomatiques ?? x.PapiersAutomatiques)
                .SetProperty(x => x.PapiersJoursAvant, x => s.PapiersJoursAvant ?? x.PapiersJoursAvant), ct);
            // Seulement les prestations affichées : une prestation masquée du catalogue garde son rythme.
            var affichees = (s.Rythmes ?? []).Select(r => r.ServiceId).ToList();
            await db.RythmesEntretien.Where(r => affichees.Contains(r.ServiceId)).ExecuteDeleteAsync(ct);
            db.RythmesEntretien.AddRange(rythmes.Select(r => new RythmeEntretien { ServiceId = r.ServiceId, Mois = r.Mois!.Value }));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("Admin").WithTags("Relances d'entretien");
        return app;
    }

    private static string? Nom(ClaimsPrincipal moi) => moi.FindFirstValue("name") is { Length: > 100 } n ? n[..100] : moi.FindFirstValue("name");

    private static IResult DejaTraite() =>
        Results.Conflict(new { erreur = "Ce rappel n'est plus à faire : déjà envoyé, rendez-vous pris, ou client qui n'accepte pas les messages." });
}

/// <summary>Tâche Hangfire du matin. Pas de nouvel essai : les envois déjà faits sont notés, le lendemain rattrape les autres.</summary>
public sealed class RelancesDuJour(ServiceRelances relances)
{
    [AutomaticRetry(Attempts = 0)]
    public Task ExecuterAsync(CancellationToken ct) => relances.ExecuterAsync(ct);
}

/// <summary>Tâche Hangfire du matin : contrôle technique et assurance qui arrivent à leur date.</summary>
public sealed class PapiersDuJour(ServicePapiers papiers)
{
    [AutomaticRetry(Attempts = 0)]
    public Task ExecuterAsync(CancellationToken ct) => papiers.ExecuterAsync(ct);
}
