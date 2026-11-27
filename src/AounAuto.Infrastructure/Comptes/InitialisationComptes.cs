using AounAuto.Domain.Comptes;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Infrastructure.Comptes;

/// <summary>Crée les rôles et le compte du gérant (Comptes:TelephoneGerant) s'ils n'existent pas.</summary>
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
        if (await utilisateurs.FindByNameAsync(telephone) is not null)
            return;

        var gerant = new Utilisateur
        {
            UserName = telephone,
            PhoneNumber = telephone,
            PhoneNumberConfirmed = true,
            NomAffiche = configuration["Comptes:NomGerant"] ?? "Gérant",
        };
        var creation = await utilisateurs.CreateAsync(gerant);
        if (!creation.Succeeded)
            throw new InvalidOperationException(string.Join("; ", creation.Errors.Select(e => e.Description)));
        await utilisateurs.AddToRoleAsync(gerant, Roles.Gerant);
    }
}
