using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Comptes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record CompteDto(Guid Id, string Nom, string Telephone, string Role, bool Actif);

public sealed record NouveauCompte(string? Telephone, string? Nom);

public sealed record ChangementActif(bool Actif);

/// <summary>Comptes de l'équipe : l'admin (rôle gérant) crée les comptes « Comptoir » et peut les désactiver.</summary>
public static class ComptesEndpoints
{
    public static IEndpointRouteBuilder MapComptes(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant/comptes").RequireAuthorization("Gerant").WithTags("Comptes");

        groupe.MapGet("", async (UserManager<Utilisateur> utilisateurs, TimeProvider horloge, CancellationToken ct) =>
        {
            var admins = (await utilisateurs.GetUsersInRoleAsync(Roles.Gerant)).Select(u => u.Id).ToHashSet();
            var comptoirs = (await utilisateurs.GetUsersInRoleAsync(Roles.Employe)).Select(u => u.Id).ToHashSet();
            var maintenant = horloge.GetUtcNow();
            return (await utilisateurs.Users.AsNoTracking().Where(u => admins.Contains(u.Id) || comptoirs.Contains(u.Id)).ToListAsync(ct))
                .OrderBy(u => admins.Contains(u.Id) ? 0 : 1).ThenBy(u => u.NomAffiche)
                .Select(u => new CompteDto(u.Id, u.NomAffiche, u.UserName ?? "", admins.Contains(u.Id) ? "Admin" : "Comptoir",
                    u.LockoutEnd is null || u.LockoutEnd <= maintenant))
                .ToList();
        });

        groupe.MapPost("", async (NouveauCompte n, UserManager<Utilisateur> utilisateurs) =>
        {
            if (!NumeroTelephone.TryNormaliser(n.Telephone, out var telephone))
                return Results.BadRequest(new { erreur = "Numéro de téléphone tunisien invalide." });
            if (string.IsNullOrWhiteSpace(n.Nom))
                return Results.BadRequest(new { erreur = "Indiquez le nom de la personne." });
            if (await utilisateurs.FindByNameAsync(telephone) is not null)
                return Results.Conflict(new { erreur = "Ce numéro a déjà un compte." });

            var compte = new Utilisateur
            {
                UserName = telephone, PhoneNumber = telephone, PhoneNumberConfirmed = true, NomAffiche = n.Nom.Trim(), LockoutEnabled = true,
            };
            var creation = await utilisateurs.CreateAsync(compte);
            if (!creation.Succeeded)
                return Results.Conflict(new { erreur = "Ce numéro a déjà un compte." }); // création simultanée du même numéro
            await utilisateurs.AddToRoleAsync(compte, Roles.Employe);
            return Results.Created($"/api/gerant/comptes/{compte.Id}", new { compte.Id });
        });

        groupe.MapPut("/{id:guid}/actif", async (Guid id, ChangementActif c, UserManager<Utilisateur> utilisateurs) =>
        {
            var compte = await utilisateurs.FindByIdAsync(id.ToString());
            if (compte is null)
                return Results.NotFound();
            if (await utilisateurs.IsInRoleAsync(compte, Roles.Gerant))
                return Results.BadRequest(new { erreur = "Le compte admin ne peut pas être désactivé." });
            compte.LockoutEnabled = true;
            compte.LockoutEnd = c.Actif ? null : DateTimeOffset.MaxValue;
            await utilisateurs.UpdateAsync(compte);
            return Results.NoContent();
        });

        return app;
    }
}
