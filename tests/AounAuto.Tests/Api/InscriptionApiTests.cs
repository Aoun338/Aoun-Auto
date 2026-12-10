using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static AounAuto.Tests.Api.ApiFactory;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class InscriptionApiTests(BaseDeTestFixture baseDeTest)
{
    private static async Task<JsonElement> Connecter(HttpClient client, string telephone)
    {
        var code = await (await client.PostAsJsonAsync("/api/auth/code", new { telephone })).Content.ReadFromJsonAsync<ReponseCode>();
        var reponse = await client.PostAsJsonAsync("/api/auth/connexion", new { telephone, code = code!.CodeSimulation });
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        return await reponse.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Nouveau_numero_s_inscrit_et_devient_client()
    {
        using var factory = new ApiFactory(baseDeTest);
        var telephone = NumeroAuHasard();

        var connexion = await Connecter(factory.CreateClient(), telephone);

        Assert.Equal("client", Assert.Single(connexion.GetProperty("roles").EnumerateArray()).GetString());
        Assert.True(connexion.GetProperty("nomARenseigner").GetBoolean());
        await using var db = baseDeTest.CreerContexte();
        Assert.True(await db.Clients.AnyAsync(c => c.Telephone == telephone));
    }

    [Fact]
    public async Task Client_connu_par_atelier_retrouve_sa_fiche()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var telephone = NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone, nom = "Sami", immatriculation = "123 TU 4567", travaux = "Lavage", montantTtc = 20m, poste = "Lavage", dureeMinutes = 30,
        })).EnsureSuccessStatusCode();

        var connexion = await Connecter(factory.CreateClient(), telephone);

        Assert.False(connexion.GetProperty("nomARenseigner").GetBoolean());
        Assert.Equal("Sami", connexion.GetProperty("nom").GetString());
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(1, await db.Clients.CountAsync(c => c.Telephone == telephone));
    }

    [Fact]
    public async Task Limite_globale_nouveaux_numeros()
    {
        await using (var db = baseDeTest.CreerContexte())
            await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.LimiteCodesNouveauxParHeure, 2));
        try
        {
            using var factory = new ApiFactory(baseDeTest);
            var client = factory.CreateClient();
            for (var i = 0; i < 2; i++)
                Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/code", new { telephone = NumeroAuHasard() })).StatusCode);

            Assert.Equal(HttpStatusCode.TooManyRequests,
                (await client.PostAsJsonAsync("/api/auth/code", new { telephone = NumeroAuHasard() })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/code", new { telephone = TelephoneGerant })).StatusCode);
        }
        finally
        {
            await using var db = baseDeTest.CreerContexte();
            await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.LimiteCodesNouveauxParHeure, 30));
        }
    }

    [Fact]
    public async Task Nom_obligatoire_et_borne()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/client/nom", new { nom = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/client/nom", new { nom = new string('a', 61) })).StatusCode);

        var reponse = await client.PutAsJsonAsync("/api/client/nom", new { nom = "Amel" });
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var jeton = (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jeton").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        Assert.Equal("Amel", (await client.GetFromJsonAsync<JsonElement>("/api/auth/moi")).GetProperty("nom").GetString());
    }

    [Fact]
    public async Task Client_refuse_sur_routes_atelier()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/gerant/passages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/caisse/2026-12-09")).StatusCode);
    }

    [Fact]
    public async Task Comptoir_ne_peut_pas_utiliser_l_espace_client()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var telephone = NumeroAuHasard();
        await CreerComptoirAsync(admin, telephone);
        var comptoir = await factory.ClientConnecteAsync(telephone);

        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PutAsJsonAsync("/api/client/nom", new { nom = "X" })).StatusCode);
    }
}
