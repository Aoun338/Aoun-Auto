using System.Security.Claims;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Comptes;

namespace AounAuto.Api.Comptes;

public sealed record ProfilDto(string Role, string Nom);

public sealed record DroitsDto(List<ProfilDto> Profils, IReadOnlyList<ModuleAppli> Modules, Dictionary<string, string[]> Acces);

public sealed record ChangementDroit(bool Autorise);

/// <summary>L'admin ouvre ou ferme chaque module à chaque profil ; chacun lit ses propres modules pour son menu.</summary>
public static class DroitsEndpoints
{
    public static IEndpointRouteBuilder MapDroits(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/moi/modules", async (ClaimsPrincipal moi, ServiceDroits droits, CancellationToken ct) =>
            (await droits.ModulesAsync(moi.FindAll("role").Select(c => c.Value), ct)).Order().ToList())
            .RequireAuthorization().WithTags("Comptes");

        var admin = app.MapGroup("/api/admin/droits").RequireAuthorization("Admin").WithTags("Comptes");

        admin.MapGet("", async (ServiceDroits droits, CancellationToken ct) =>
        {
            var matrice = await droits.MatriceAsync(ct);
            return new DroitsDto(
                Roles.Equipe.Select(r => new ProfilDto(r, Roles.Libelle(r))).ToList(),
                Modules.Tous,
                Roles.Equipe.ToDictionary(r => r, r => (matrice.GetValueOrDefault(r) ?? []).Order().ToArray()));
        });

        admin.MapPut("/{role}/{module}", async (string role, string module, ChangementDroit c, ServiceDroits droits, CancellationToken ct) =>
        {
            if (!Roles.Equipe.Contains(role) || !Modules.Existe(module))
                return Results.BadRequest(new { erreur = "Profil ou module inconnu." });
            await droits.ChangerAsync(role, module, c.Autorise, ct);
            return Results.NoContent();
        });

        return app;
    }
}
