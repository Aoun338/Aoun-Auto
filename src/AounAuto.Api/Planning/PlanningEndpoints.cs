using System.Security.Claims;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Planning;
using Hangfire;

namespace AounAuto.Api.Planning;

/// <summary>Un rendez-vous ou une voiture, et la personne choisie ; <see cref="EmployeId"/> null = laisser l'appli répartir.</summary>
public sealed record ChoixPersonne(Guid? RdvId, Guid? PassageId, Guid? EmployeId);

/// <summary>Planning de l'atelier : qui fait quelle voiture, travaux sans personne, créneaux libérés.</summary>
public static class PlanningEndpoints
{
    public static IEndpointRouteBuilder MapPlanning(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant/planning").RequireAuthorization(AccesModuleHandler.Politique(Modules.Planning)).WithTags("Planning de l'atelier");

        // La répartition est refaite avant l'affichage : une absence notée à l'instant est déjà prise en compte.
        groupe.MapGet("/{jour}", async (DateOnly jour, ServicePlanningAtelier planning, TimeProvider horloge, CancellationToken ct) =>
        {
            if (jour <= HeureTunisie.Jour(horloge.GetUtcNow()).AddDays(CalculCreneaux.JoursMaximum))
                await planning.MettreAJourAsync(jour, ct);
            return await planning.LireAsync(jour, ct);
        });

        groupe.MapPut("/personne", async (ChoixPersonne c, ServicePlanningAtelier planning, ClaimsPrincipal moi, CancellationToken ct) =>
            await planning.ChoisirAsync(c.RdvId, c.PassageId, c.EmployeId, moi.FindFirstValue("name"), ct) is { } erreur
                ? Results.BadRequest(new { erreur })
                : Results.NoContent());
        return app;
    }
}

/// <summary>Tâche Hangfire, chaque minute : pas de nouvel essai, la minute suivante s'en charge.</summary>
public sealed class RepartitionDuPlanning(ServicePlanningAtelier planning)
{
    [AutomaticRetry(Attempts = 0)]
    public Task ExecuterAsync(CancellationToken ct) => planning.MettreAJourAVenirAsync(ct);
}
