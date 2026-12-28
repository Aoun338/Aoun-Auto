using System.Net.Http.Json;
using AounAuto.Infrastructure.Agent;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Api;

/// <summary>L'API branchée sur la base PostgreSQL jetable des tests, en mode simulation.</summary>
public sealed class ApiFactory(BaseDeTestFixture baseDeTest, TimeProvider? horloge = null) : WebApplicationFactory<Program>
{
    public const string TelephoneGerant = "+21699000001";
    public const string SecretAppWhatsApp = "secret-app-de-test";
    public const string JetonVerificationWhatsApp = "verif-de-test";
    public const string ReponseAgentTest = "Réponse de l'agent de test.";

    /// <summary>Remplacements de services pour un test (modèle d'agent factice, etc.).</summary>
    public Action<IServiceCollection>? Remplacements { get; init; }

    /// <summary>Dossier des photos d'inspection ; un dossier temporaire propre au test par défaut.</summary>
    public string DossierPhotos { get; init; } = Path.Combine(Path.GetTempPath(), "aoun-photos-" + Guid.NewGuid().ToString("N"));

    /// <summary>L'agent reprend au démarrage les messages sans réponse (base partagée : coupé par défaut).</summary>
    public bool RepriseAuDemarrage { get; init; }

    public bool DureesJetonReelles { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:AounAuto", baseDeTest.ConnectionString);
        builder.UseSetting("Connexion:Simulation", "true");
        builder.UseSetting("Jwt:Cle", "cle-de-test-uniquement-pour-les-tests-0123456789");
        builder.UseSetting("Comptes:TelephoneGerant", TelephoneGerant);
        builder.UseSetting("Comptes:NomGerant", "Gérant test");
        // Jetons longs : les tests de la caisse se placent sur des jours passés avec une horloge factice.
        if (!DureesJetonReelles)
        {
            builder.UseSetting("Jwt:DureeJours", "36500");
            builder.UseSetting("Jwt:DureeJoursAdmin", "36500");
        }
        builder.UseSetting("Agent:RepriseAuDemarrage", RepriseAuDemarrage ? "true" : "false"); // base partagée entre les tests
        builder.UseSetting("Hangfire:Actif", "false"); // la relance est testée directement
        builder.UseSetting("WhatsApp:Simulation", "true");
        builder.UseSetting("Photos:Dossier", DossierPhotos);
        builder.UseSetting("WhatsApp:SecretApp", SecretAppWhatsApp);
        builder.UseSetting("WhatsApp:JetonVerification", JetonVerificationWhatsApp);
        builder.ConfigureTestServices(services =>
        {
            if (horloge is not null)
                services.AddSingleton(horloge);
            // Jamais de vrai modèle d'IA dans les tests.
            services.AddSingleton<IModeleAgent>(new ModeleFactice(_ => ModeleFactice.Texte(ReponseAgentTest)));
            Remplacements?.Invoke(services);
        });
    }

    public sealed record ReponseCode(string Message, string? CodeSimulation);
    public sealed record ReponseConnexion(string Jeton, string Nom, string[] Roles);

    /// <summary>Client HTTP connecté avec ce numéro.</summary>
    public async Task<HttpClient> ClientConnecteAsync(string telephone)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", await ConnecterAsync(client, telephone));
        return client;
    }

    /// <summary>L'admin crée un compte comptoir ; renvoie son id.</summary>
    public static async Task<Guid> CreerComptoirAsync(HttpClient admin, string telephone, string nom = "Comptoir test")
    {
        var reponse = await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone, nom });
        reponse.EnsureSuccessStatusCode();
        return (await reponse.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("id").GetGuid();
    }

    /// <summary>Numéro tunisien au hasard (format E.164).</summary>
    public static string NumeroAuHasard() => $"+2169{Random.Shared.Next(1000000, 9999999)}";

    /// <summary>Demande un code puis se connecte ; renvoie le jeton.</summary>
    public static async Task<string> ConnecterAsync(HttpClient client, string telephone)
    {
        var code = await (await client.PostAsJsonAsync("/api/auth/code", new { telephone }))
            .Content.ReadFromJsonAsync<ReponseCode>();
        var reponse = await client.PostAsJsonAsync("/api/auth/connexion", new { telephone, code = code!.CodeSimulation });
        reponse.EnsureSuccessStatusCode();
        return (await reponse.Content.ReadFromJsonAsync<ReponseConnexion>())!.Jeton;
    }
}
