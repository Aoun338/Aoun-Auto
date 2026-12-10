using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Garage;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AounAuto.Tests.Api.ApiFactory;
using static AounAuto.Tests.Api.AvantagesAtelierApiTests;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class EspaceClientApiTests(BaseDeTestFixture baseDeTest)
{
    private ApiFactory Factory() => new(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice()) };

    [Fact]
    public async Task Accueil_montre_carte_3_sur_5()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Carte());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        for (var i = 0; i < 3; i++)
            await VoitureAsync(admin, tel, TypePoste.Lavage, 20m);
        var client = await factory.ClientConnecteAsync(tel);

        var accueil = await client.GetFromJsonAsync<JsonElement>("/api/client/accueil");

        var carte = Assert.Single(accueil.GetProperty("cartes").EnumerateArray());
        Assert.Equal((3, 5, true, false), (carte.GetProperty("tampons").GetInt32(), carte.GetProperty("sur").GetInt32(),
            carte.GetProperty("inscrit").GetBoolean(), carte.GetProperty("complete").GetBoolean()));
    }

    [Fact]
    public async Task Accueil_montre_voiture_en_cours_et_visites()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, ApresDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        await VoitureAsync(admin, tel, TypePoste.Detailing, 180m);
        await VoitureAsync(admin, tel, TypePoste.Lavage, 20m, "Recue");
        var client = await factory.ClientConnecteAsync(tel);

        var accueil = await client.GetFromJsonAsync<JsonElement>("/api/client/accueil");

        var enCours = Assert.Single(accueil.GetProperty("enCours").EnumerateArray());
        Assert.Equal("Recue", enCours.GetProperty("etape").GetString());
        var visite = Assert.Single(accueil.GetProperty("visites").EnumerateArray());
        Assert.Equal((180m, "Detailing"), (visite.GetProperty("montant").GetDecimal(), visite.GetProperty("poste").GetString()));
        Assert.Equal(3, accueil.GetProperty("avantages").GetArrayLength());
        Assert.Equal("Ali", accueil.GetProperty("nom").GetString());
    }

    [Fact]
    public async Task Client_ne_voit_pas_un_autre_client()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var telA = NumeroAuHasard();
        var telB = NumeroAuHasard();
        await VoitureAsync(admin, telA, TypePoste.Lavage, 20m);
        var voitureB = await VoitureAsync(admin, telB, TypePoste.Mecanique, 99m);
        var clientA = await factory.ClientConnecteAsync(telA);

        var accueil = await clientA.GetFromJsonAsync<JsonElement>("/api/client/accueil");

        Assert.All(accueil.GetProperty("visites").EnumerateArray(), v => Assert.NotEqual(99m, v.GetProperty("montant").GetDecimal()));
        Assert.Single(accueil.GetProperty("visites").EnumerateArray());
        Assert.Equal(telA, (await clientA.GetFromJsonAsync<JsonElement>("/api/client/profil")).GetProperty("telephone").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await clientA.GetAsync($"/api/gerant/passages/{voitureB}/avantages")).StatusCode);
    }

    [Fact]
    public async Task Date_naissance_une_seule_fois()
    {
        using var factory = Factory();
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync("/api/client/profil", new { dateNaissance = "1900-01-01", accepteOffres = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.PutAsJsonAsync("/api/client/profil", new { dateNaissance = "1990-05-17", accepteOffres = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.PutAsJsonAsync("/api/client/profil", new { dateNaissance = "1990-05-17", accepteOffres = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PutAsJsonAsync("/api/client/profil", new { dateNaissance = "1991-05-17", accepteOffres = false })).StatusCode);

        var profil = await client.GetFromJsonAsync<JsonElement>("/api/client/profil");
        Assert.Equal("1990-05-17", profil.GetProperty("dateNaissance").GetString());
    }

    [Fact]
    public async Task Desinscription_offres()
    {
        using var factory = Factory();
        var tel = NumeroAuHasard();
        var client = await factory.ClientConnecteAsync(tel);
        (await client.PutAsJsonAsync("/api/client/profil", new { accepteOffres = true })).EnsureSuccessStatusCode();
        Assert.True((await client.GetFromJsonAsync<JsonElement>("/api/client/profil")).GetProperty("accepteOffres").GetBoolean());

        (await client.PutAsJsonAsync("/api/client/profil", new { accepteOffres = false })).EnsureSuccessStatusCode();

        await using var db = baseDeTest.CreerContexte();
        Assert.False((await db.Clients.SingleAsync(c => c.Telephone == tel)).AccepteOffres);
    }

    [Fact]
    public async Task Carte_complete_affichee()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Carte(max: 1));
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        await VoitureAsync(admin, NumeroAuHasard(), TypePoste.Lavage, 20m);
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());

        var carte = Assert.Single((await client.GetFromJsonAsync<JsonElement>("/api/client/accueil")).GetProperty("cartes").EnumerateArray());

        Assert.True(carte.GetProperty("complete").GetBoolean());
        Assert.False(carte.GetProperty("inscrit").GetBoolean());
    }
}
