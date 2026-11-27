using System.Net.Http.Json;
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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:AounAuto", baseDeTest.ConnectionString);
        builder.UseSetting("Connexion:Simulation", "true");
        builder.UseSetting("Jwt:Cle", "cle-de-test-uniquement-pour-les-tests-0123456789");
        builder.UseSetting("Comptes:TelephoneGerant", TelephoneGerant);
        builder.UseSetting("Comptes:NomGerant", "Gérant test");
        if (horloge is not null)
            builder.ConfigureTestServices(services => services.AddSingleton(horloge));
    }

    public sealed record ReponseCode(string Message, string? CodeSimulation);
    public sealed record ReponseConnexion(string Jeton, string Nom, string[] Roles);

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
