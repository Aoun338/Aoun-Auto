using AounAuto.Domain.Comptes;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Infrastructure.Comptes;

/// <summary>
/// Crée les rôles et le compte admin (Comptes:TelephoneGerant, le propriétaire) s'ils n'existent pas.
/// Avant la séparation admin / gérant, le propriétaire avait le rôle « gerant » : il passe au rôle « admin ».
/// </summary>
public static class InitialisationComptes
{
    public static async Task InitialiserAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in Roles.Tous)
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole<Guid>(role));

        if (!NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var telephone))
            return;

        var utilisateurs = scope.ServiceProvider.GetRequiredService<UserManager<Utilisateur>>();
        if (await utilisateurs.FindByNameAsync(telephone) is { } existant)
        {
            await PasserAdminAsync(utilisateurs, existant);
            return;
        }

        var admin = new Utilisateur
        {
            UserName = telephone,
            PhoneNumber = telephone,
            PhoneNumberConfirmed = true,
            NomAffiche = configuration["Comptes:NomGerant"] ?? "Admin",
        };
        var creation = await utilisateurs.CreateAsync(admin);
        if (!creation.Succeeded)
            throw new InvalidOperationException(string.Join("; ", creation.Errors.Select(e => e.Description)));
        await utilisateurs.AddToRoleAsync(admin, Roles.Admin);
    }

    /// <summary>Le numéro du propriétaire a toujours le rôle admin, et lui seul (ni gérant, ni comptoir, ni client).</summary>
    private static async Task PasserAdminAsync(UserManager<Utilisateur> utilisateurs, Utilisateur proprietaire)
    {
        var actuels = await utilisateurs.GetRolesAsync(proprietaire);
        var enTrop = actuels.Where(r => r != Roles.Admin).ToList();
        if (enTrop.Count > 0)
            await utilisateurs.RemoveFromRolesAsync(proprietaire, enTrop);
        if (!actuels.Contains(Roles.Admin))
            await utilisateurs.AddToRoleAsync(proprietaire, Roles.Admin);
        if (proprietaire.LockoutEnd is not null)
        {
            proprietaire.LockoutEnd = null; // l'admin ne peut pas être bloqué
            await utilisateurs.UpdateAsync(proprietaire);
        }
    }
}
