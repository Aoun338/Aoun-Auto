using AounAuto.Infrastructure.Agent;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.Extensions.Options;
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

        // WhatsApp : envoi réel seulement si la simulation est coupée et les jetons présents.
        services.AddOptions<OptionsWhatsApp>().BindConfiguration("WhatsApp");
        services.AddHttpClient<EnvoiWhatsAppMeta>();
        services.AddSingleton<EnvoiWhatsAppSimulation>();
        services.AddSingleton<FileMessagesEntrants>();
        services.AddScoped<ReceptionWhatsApp>();

        // Agent WhatsApp : outils, boucle, traitement en arrière-plan.
        services.AddScoped<OutilsAgent>();
        services.AddScoped<AgentWhatsApp>();
        services.AddHostedService<TraitementConversations>();
        services.AddScoped<IEnvoiWhatsApp>(sp =>
            sp.GetRequiredService<IOptions<OptionsWhatsApp>>().Value.EnvoiReel
                ? sp.GetRequiredService<EnvoiWhatsAppMeta>()
                : sp.GetRequiredService<EnvoiWhatsAppSimulation>());
        return services;
    }
}
