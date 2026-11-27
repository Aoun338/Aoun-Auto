using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AounAuto.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AounAutoDbContext>(options => options.UseNpgsql(connectionString));
        services.TryAddSingleton(TimeProvider.System);

        // Comptes : pas de mot de passe, connexion par code envoyé au téléphone.
        services.AddIdentityCore<Utilisateur>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AounAutoDbContext>();
        services.AddScoped<ServiceConnexion>();
        services.AddSingleton<EmetteurJeton>();
        return services;
    }
}
