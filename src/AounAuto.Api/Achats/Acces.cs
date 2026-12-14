using System.Security.Claims;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Donnees;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Achats;

/// <summary>Exige un droit réglable par profil (voir <see cref="Droits"/>). L'admin l'a toujours.</summary>
public sealed class DroitRequirement(string droit) : IAuthorizationRequirement
{
    public string Droit { get; } = droit;
}

public sealed class DroitHandler(VerificationDroits droits) : AuthorizationHandler<DroitRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, DroitRequirement requirement)
    {
        if (await droits.AAsync(context.User, requirement.Droit))
            context.Succeed(requirement);
    }
}

/// <summary>Les droits de la personne connectée, lus en base à chaque requête (un changement de l'admin compte tout de suite).</summary>
public sealed class VerificationDroits(AounAutoDbContext db)
{
    public static string Politique(string droit) => "Droit:" + droit;

    public async Task<bool> AAsync(ClaimsPrincipal moi, string droit)
    {
        if (moi.IsInRole(Roles.Admin))
            return true;
        var roles = RolesDe(moi);
        return roles.Length > 0 && await db.DroitsProfil.AnyAsync(d => d.Droit == droit && roles.Contains(d.Role));
    }

    public async Task<HashSet<string>> TousAsync(ClaimsPrincipal moi)
    {
        if (moi.IsInRole(Roles.Admin))
            return Droits.Tous.Select(d => d.Cle).ToHashSet();
        var roles = RolesDe(moi);
        return (await db.DroitsProfil.AsNoTracking().Where(d => roles.Contains(d.Role)).Select(d => d.Droit).ToListAsync()).ToHashSet();
    }

    private static string[] RolesDe(ClaimsPrincipal moi) =>
        moi.FindAll("role").Select(c => c.Value).Where(r => r != Roles.Client).Distinct().ToArray();
}

public sealed record DroitDto(string Cle, string Module, string Nom, string Detail);
public sealed record ProfilDroitsDto(string Role, string Nom, List<string> Droits);
public sealed record AccesDto(List<DroitDto> Droits, List<ProfilDroitsDto> Profils);
public sealed record SaisieAcces(bool Autorise);

/// <summary>Page « Accès par profil » : l'admin accorde ou retire chaque droit à chaque profil.</summary>
public static class AccesEndpoints
{
    public static IEndpointRouteBuilder MapAcces(this IEndpointRouteBuilder app)
    {
        // Mes droits : pour que l'appli n'affiche que les écrans et boutons permis.
        app.MapGet("/api/acces/moi", async (VerificationDroits droits, ClaimsPrincipal moi) =>
            Results.Ok((await droits.TousAsync(moi)).Order().ToList())).RequireAuthorization().WithTags("Accès");

        var admin = app.MapGroup("/api/acces").RequireAuthorization("Admin").WithTags("Accès");

        admin.MapGet("", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var accordes = await db.DroitsProfil.AsNoTracking().ToListAsync(ct);
            return Results.Ok(new AccesDto(
                Droits.Tous.Select(d => new DroitDto(d.Cle, d.Module, d.Nom, d.Detail)).ToList(),
                Droits.ProfilsReglables().Select(r => new ProfilDroitsDto(r, NomProfil(r),
                    accordes.Where(a => a.Role == r).Select(a => a.Droit).Order().ToList())).ToList()));
        });

        admin.MapPut("/{role}/{droit}", async (string role, string droit, SaisieAcces s, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (!Droits.ProfilsReglables().Contains(role))
                return Results.BadRequest(new { erreur = "Ce profil ne se règle pas ici." });
            if (!Droits.Existe(droit))
                return Results.BadRequest(new { erreur = "Droit inconnu." });
            var existant = await db.DroitsProfil.SingleOrDefaultAsync(d => d.Role == role && d.Droit == droit, ct);
            if (s.Autorise && existant is null)
                db.DroitsProfil.Add(new DroitProfil { Role = role, Droit = droit });
            else if (!s.Autorise && existant is not null)
                db.DroitsProfil.Remove(existant);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Deux clics en même temps : la ligne existe déjà, le résultat voulu est atteint.
            }
            return Results.NoContent();
        });

        return app;
    }

    /// <summary>Nom affiché d'un profil (les profils ajoutés plus tard s'affichent par leur clé tant qu'ils n'ont pas de nom ici).</summary>
    public static string NomProfil(string role) => role switch
    {
        Roles.Gerant => "Gérant",
        Roles.Employe => "Comptoir",
        "lavagiste" => "Lavagiste",
        "mecanicien" => "Mécanicien",
        "apprenti" => "Apprenti",
        "qualite" => "Contrôle qualité",
        _ => role,
    };
}
