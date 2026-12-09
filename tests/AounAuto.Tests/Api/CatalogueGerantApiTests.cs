using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class CatalogueGerantApiTests(BaseDeTestFixture baseDeTest)
{
    private static async Task<HttpClient> ClientGerant(ApiFactory factory)
    {
        var client = factory.CreateClient();
        var jeton = await ApiFactory.ConnecterAsync(client, ApiFactory.TelephoneGerant);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        return client;
    }

    [Fact]
    public async Task Sans_jeton_401()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await factory.CreateClient().GetAsync("/api/gerant/reglages");

        Assert.Equal(HttpStatusCode.Unauthorized, reponse.StatusCode);
    }

    [Fact]
    public async Task Employe_403()
    {
        using var factory = new ApiFactory(baseDeTest);
        const string telephone = "+21699000003";
        using (var scope = factory.Services.CreateScope())
        {
            var utilisateurs = scope.ServiceProvider.GetRequiredService<UserManager<Utilisateur>>();
            if (await utilisateurs.FindByNameAsync(telephone) is null)
            {
                var employe = new Utilisateur { UserName = telephone, PhoneNumber = telephone, NomAffiche = "Employé test" };
                await utilisateurs.CreateAsync(employe);
                await utilisateurs.AddToRoleAsync(employe, Roles.Employe);
            }
        }
        var client = factory.CreateClient();
        var jeton = await ApiFactory.ConnecterAsync(client, telephone);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jeton);

        var reponse = await client.GetAsync("/api/gerant/reglages");

        Assert.Equal(HttpStatusCode.Forbidden, reponse.StatusCode);
    }

    [Fact]
    public async Task Gerant_modifie_prix_visible_publiquement()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = await ClientGerant(factory);
        try
        {
            var reponse = await client.PutAsJsonAsync("/api/gerant/catalogue/services/2",
                new { nom = "Lavage complet (intérieur + extérieur)", dureeMinutes = 60, prixTtc = 38.500m, actif = true, ordre = 2 });
            Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);

            var texte = await client.GetStringAsync("/api/catalogue/services");
            Assert.Contains("\"prixTtc\":38.500", texte);
        }
        finally
        {
            await using var db = baseDeTest.CreerContexte();
            await db.Services.Where(s => s.Id == 2).ExecuteUpdateAsync(s => s.SetProperty(x => x.PrixTtc, 35.000m));
        }
    }

    [Fact]
    public async Task Gerant_desactive_service()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = await ClientGerant(factory);
        try
        {
            var reponse = await client.PutAsJsonAsync("/api/gerant/catalogue/services/3",
                new { nom = "Lavage premium (complet + cire + pneus brillants)", dureeMinutes = 90, prixTtc = 60m, actif = false, ordre = 3 });
            Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);

            var publics = await client.GetFromJsonAsync<JsonElement[]>("/api/catalogue/services");
            Assert.DoesNotContain(publics!, s => s.GetProperty("id").GetInt32() == 3);
            var tous = await client.GetFromJsonAsync<JsonElement[]>("/api/gerant/catalogue/services");
            Assert.Contains(tous!, s => s.GetProperty("id").GetInt32() == 3 && !s.GetProperty("actif").GetBoolean());
        }
        finally
        {
            await using var db = baseDeTest.CreerContexte();
            await db.Services.Where(s => s.Id == 3).ExecuteUpdateAsync(s => s.SetProperty(x => x.Actif, true));
        }
    }

    [Fact]
    public async Task Prix_negatif_400()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = await ClientGerant(factory);

        var reponse = await client.PutAsJsonAsync("/api/gerant/catalogue/services/1",
            new { nom = "Lavage simple extérieur", dureeMinutes = 30, prixTtc = -5m, actif = true, ordre = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Option_prix_et_pourcentage_400()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = await ClientGerant(factory);

        var reponse = await client.PutAsJsonAsync("/api/gerant/catalogue/options/1",
            new { nom = "Désodorisation", prixFixe = 10m, pourcentageSupplement = 5m, actif = true });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Fermeture_avant_ouverture_400()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = await ClientGerant(factory);
        var reglages = await client.GetFromJsonAsync<JsonElement>("/api/gerant/reglages");
        var modifie = JsonSerializer.Deserialize<Dictionary<string, object?>>(reglages.GetRawText())!;
        modifie["ouverture"] = "18:00";
        modifie["fermeture"] = "08:00";

        var reponse = await client.PutAsJsonAsync("/api/gerant/reglages", modifie);

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }
}
