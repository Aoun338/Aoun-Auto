using System.Security.Claims;
using System.Threading.RateLimiting;
using AounAuto.Diagnostic.Api;
using AounAuto.Diagnostic.Donnees;
using AounAuto.Diagnostic.IA;
using AounAuto.Diagnostic.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace AounAuto.Diagnostic;

public static class DependencyInjection
{
    /// <summary>
    /// Ajoute le module Diagnostic : sa base (schéma « diagnostic », historique de migrations à part), le modèle d'IA
    /// choisi par « Diagnostic:Fournisseur », les services et la limite d'appels IA par compte.
    /// </summary>
    public static IServiceCollection AddDiagnostic(this IServiceCollection services, string connexion, IConfiguration configuration)
    {
        services.Configure<OptionsDiagnostic>(configuration.GetSection("Diagnostic"));
        services.TryAddSingleton(TimeProvider.System);
        services.AddDbContext<DiagnosticDbContext>(o => o.UseNpgsql(connexion,
            n => n.MigrationsHistoryTable(DiagnosticDbContext.TableHistorique, DiagnosticDbContext.Schema)));
        services.AddScoped<IGarageCourant, GarageDepuisReglages>();

        services.AddHttpClient("diagnostic-ollama", c => c.Timeout = TimeSpan.FromMinutes(5));
        services.AddHttpClient("diagnostic-comparaison", c => c.Timeout = TimeSpan.FromMinutes(5));
        services.AddHttpClient(EtatOllama.ClientHttp, c => c.Timeout = TimeSpan.FromSeconds(3));
        services.AddScoped<EtatOllama>();
        services.AddScoped<IModeleDiagnostic>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<OptionsDiagnostic>>();
            return options.Value.Fournisseur.Trim().ToLowerInvariant() switch
            {
                "ollama" => new ModeleOllamaDiagnostic(sp.GetRequiredService<IHttpClientFactory>().CreateClient("diagnostic-ollama"), options),
                "claude" => new ModeleClaudeDiagnostic(options, sp.GetRequiredService<IConfiguration>()),
                _ => new ModeleSimulation(),
            };
        });

        services.AddScoped<ServiceIA>();
        services.AddScoped<ServiceConnaissances>();
        services.AddScoped<ServiceIdentite>();
        services.AddScoped<ServiceDossiers>();
        services.AddScoped<BancComparaison>();

        var appelsParHeure = Math.Max(1, configuration.GetValue("Diagnostic:AppelsParHeure", 30));
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(DiagnosticEndpoints.PolitiqueLimite, http => RateLimitPartition.GetFixedWindowLimiter(
                http.User.FindFirstValue("name") ?? http.Connection.RemoteIpAddress?.ToString() ?? "anonyme",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = appelsParHeure, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
        });
        return services;
    }

    /// <summary>Crée ou met à jour les tables du module.</summary>
    public static async Task MigrerDiagnosticAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DiagnosticDbContext>().Database.MigrateAsync(ct);
    }
}
