using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Garage;

public sealed record ModuleGarageDto(string Cle, string Nom, string Description, string Groupe, bool Actif);

public sealed record ChangementModule(bool Actif);

/// <summary>Page « Modules du garage » : l'admin allume ou éteint une activité ou un module pour tout le monde.</summary>
public static class ModulesGarageEndpoints
{
    public static IEndpointRouteBuilder MapModulesGarage(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin/modules").RequireAuthorization("Admin").WithTags("Admin");

        admin.MapGet("", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var etat = await db.ModulesGarageAsync(ct);
            return ModulesGarage.Tous.Select(e => new ModuleGarageDto(e.Cle, e.Nom, e.Description, e.Groupe, etat.Actif(e.Cle))).ToList();
        });

        admin.MapPut("/{cle}", async (string cle, ChangementModule c, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (!ModulesGarage.Existe(cle))
                return Results.NotFound(new { erreur = "Module inconnu." });
            if ((await db.ModulesGarageAsync(ct)).Avec(cle, c.Actif).Categories.Length == 0)
                return Results.BadRequest(new { erreur = "Gardez au moins une activité : lavage, detailing, vidange ou mécanique." });

            var cleBase = ModulesGarage.PrefixeCle + cle;
            // Une seule requête : un double clic n'ajoute pas deux lignes.
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "FeatureFlags" ("Cle", "Active") VALUES ({cleBase}, {c.Actif})
                ON CONFLICT ("Cle") DO UPDATE SET "Active" = EXCLUDED."Active"
                """, ct);
            return Results.NoContent();
        });

        return app;
    }

    /// <summary>Ferme ces routes quand le module est éteint pour le garage (celles qui n'ont pas d'accès par profil).</summary>
    public static RouteGroupBuilder AvecModule(this RouteGroupBuilder groupe, string cle)
    {
        groupe.AddEndpointFilter(async (contexte, suite) =>
        {
            var http = contexte.HttpContext;
            return await http.RequestServices.GetRequiredService<AounAutoDbContext>().ModuleActifAsync(cle, http.RequestAborted)
                ? await suite(contexte)
                : Results.Json(new { erreur = "Ce module est éteint pour ce garage (page « Modules du garage »)." }, statusCode: StatusCodes.Status403Forbidden);
        });
        return groupe;
    }
}
