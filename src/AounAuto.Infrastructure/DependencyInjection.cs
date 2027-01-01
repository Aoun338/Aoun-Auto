using AounAuto.Infrastructure.Agent;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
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
        services.AddMemoryCache();
        services.AddScoped<ServiceDroits>();
        services.AddScoped<Travail.AlerteResponsables>();
        services.AddSingleton<EmetteurJeton>();

        // WhatsApp : envoi réel seulement si la simulation est coupée et les jetons présents.
        services.AddOptions<OptionsWhatsApp>().BindConfiguration("WhatsApp");
        services.AddHttpClient<EnvoiWhatsAppMeta>();
        services.AddSingleton<EnvoiWhatsAppSimulation>();
        services.AddSingleton<FileMessagesEntrants>();
        services.AddScoped<ReceptionWhatsApp>();
        services.AddScoped<MessagesClient>();
        services.AddScoped<ServiceRendezVous>();
        services.AddScoped<Caisse.ServiceCorrections>();
        services.AddScoped<Offres.ServiceOffres>();
        services.AddScoped<Offres.ServiceAnniversaires>();
        services.AddScoped<Offres.ServicePromos>();

        // Notifications du navigateur (Web Push) et carte fidélité Google Wallet.
        services.AddScoped<Notifications.ClesVapid>();
        services.AddHttpClient<Notifications.ServiceNotifications>(http => http.Timeout = TimeSpan.FromSeconds(15));
        services.AddOptions<Wallet.OptionsGoogleWallet>().BindConfiguration("GoogleWallet");
        services.AddHttpClient<Wallet.GoogleWallet>(http => http.Timeout = TimeSpan.FromSeconds(20));
        services.AddSingleton<Wallet.FileMisesAJourWallet>();
        services.AddHostedService<Wallet.MiseAJourWallet>();

        // Agent WhatsApp : outils, boucle, traitement en arrière-plan.
        services.AddOptions<OptionsAgent>().BindConfiguration("Agent");
        services.AddHttpClient<ModeleOllama>(http => http.Timeout = TimeSpan.FromMinutes(2));
        services.AddSingleton<ModeleClaude>();
        services.AddScoped<IModeleAgent>(sp =>
            string.Equals(sp.GetRequiredService<IOptions<OptionsAgent>>().Value.Modele, "claude", StringComparison.OrdinalIgnoreCase)
                ? sp.GetRequiredService<ModeleClaude>()
                : sp.GetRequiredService<ModeleOllama>());
        services.AddScoped<OutilsAgent>();
        services.AddScoped<AgentWhatsApp>();
        services.AddHostedService<TraitementConversations>();
        services.AddSingleton<IRechercheFiche, RechercheFicheClaude>();
        services.AddSingleton<FileRecherches>();
        services.AddHostedService<TraitementRecherches>();
        services.AddScoped<IEnvoiWhatsApp>(sp =>
            sp.GetRequiredService<IOptions<OptionsWhatsApp>>().Value.EnvoiReel
                ? sp.GetRequiredService<EnvoiWhatsAppMeta>()
                : sp.GetRequiredService<EnvoiWhatsAppSimulation>());
        return services;
    }
}
