using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Comptes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record CompteDto(Guid Id, string Nom, string Telephone, string Role, bool Actif);

/// <summary>Role : « gerant » (chef d'atelier) ou « employe » (comptoir, par défaut).</summary>
public sealed record NouveauCompte(string? Telephone, string? Nom, string? Role = null);

public sealed record ChangementActif(bool Actif);

/// <summary>Comptes de l'équipe : l'admin crée les comptes « Gérant » et « Comptoir » et peut les désactiver.</summary>
public static class ComptesEndpoints
{
    public static IEndpointRouteBuilder MapComptes(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant/comptes").RequireAuthorization("Admin").WithTags("Comptes");

        groupe.MapGet("", async (UserManager<Utilisateur> utilisateurs, TimeProvider horloge, CancellationToken ct) =>
        {
            var admins = (await utilisateurs.GetUsersInRoleAsync(Roles.Admin)).Select(u => u.Id).ToHashSet();
            var gerants = (await utilisateurs.GetUsersInRoleAsync(Roles.Gerant)).Select(u => u.Id).ToHashSet();
            var comptoirs = (await utilisateurs.GetUsersInRoleAsync(Roles.Employe)).Select(u => u.Id).ToHashSet();
            var maintenant = horloge.GetUtcNow();
            int Rang(Guid id) => admins.Contains(id) ? 0 : gerants.Contains(id) ? 1 : 2;
            string Libelle(Guid id) => admins.Contains(id) ? "Admin" : gerants.Contains(id) ? "Gérant" : "Comptoir";
            return (await utilisateurs.Users.AsNoTracking()
                    .Where(u => admins.Contains(u.Id) || gerants.Contains(u.Id) || comptoirs.Contains(u.Id)).ToListAsync(ct))
                .OrderBy(u => Rang(u.Id)).ThenBy(u => u.NomAffiche)
                .Select(u => new CompteDto(u.Id, u.NomAffiche, u.UserName ?? "", Libelle(u.Id), u.LockoutEnd is null || u.LockoutEnd <= maintenant))
                .ToList();
        });

        groupe.MapPost("", async (NouveauCompte n, UserManager<Utilisateur> utilisateurs) =>
        {
            if (!NumeroTelephone.TryNormaliser(n.Telephone, out var telephone))
                return Results.BadRequest(new { erreur = "Numéro de téléphone tunisien invalide." });
            if (string.IsNullOrWhiteSpace(n.Nom))
                return Results.BadRequest(new { erreur = "Indiquez le nom de la personne." });
            var role = string.IsNullOrWhiteSpace(n.Role) ? Roles.Employe : n.Role.Trim().ToLowerInvariant();
            if (role != Roles.Gerant && role != Roles.Employe)
                return Results.BadRequest(new { erreur = "Choisissez Gérant ou Comptoir." });
            if (await utilisateurs.FindByNameAsync(telephone) is not null)
                return Results.Conflict(new { erreur = "Ce numéro a déjà un compte." });

            var compte = new Utilisateur
            {
                UserName = telephone, PhoneNumber = telephone, PhoneNumberConfirmed = true, NomAffiche = n.Nom.Trim(), LockoutEnabled = true,
            };
            var creation = await utilisateurs.CreateAsync(compte);
            if (!creation.Succeeded)
                return Results.Conflict(new { erreur = "Ce numéro a déjà un compte." }); // création simultanée du même numéro
            await utilisateurs.AddToRoleAsync(compte, role);
            return Results.Created($"/api/gerant/comptes/{compte.Id}", new { compte.Id });
        });

        groupe.MapPut("/{id:guid}/actif", async (Guid id, ChangementActif c, UserManager<Utilisateur> utilisateurs) =>
        {
            var compte = await utilisateurs.FindByIdAsync(id.ToString());
            if (compte is null)
                return Results.NotFound();
            if (await utilisateurs.IsInRoleAsync(compte, Roles.Admin))
                return Results.BadRequest(new { erreur = "Le compte admin ne peut pas être désactivé." });
            compte.LockoutEnabled = true;
            compte.LockoutEnd = c.Actif ? null : DateTimeOffset.MaxValue;
            await utilisateurs.UpdateAsync(compte);
            return Results.NoContent();
        });

        return app;
    }
}
