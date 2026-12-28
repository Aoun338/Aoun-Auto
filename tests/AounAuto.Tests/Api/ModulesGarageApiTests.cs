using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Agent;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Api;

/// <summary>Allumer et éteindre une activité ou un module pour tout le garage. La base est partagée : tout est rallumé après chaque test.</summary>
[Collection("Base")]
public sealed class ModulesGarageApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private readonly ApiFactory _api = new(baseDeTest);

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.FonctionsActivables.Where(f => f.Cle.StartsWith(ModulesGarage.PrefixeCle)).ExecuteDeleteAsync();
        await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.ControleQualiteObligatoire, false));
        await _api.DisposeAsync();
    }

    private Task<HttpClient> AdminAsync() => _api.ClientConnecteAsync(ApiFactory.TelephoneGerant);

    private static async Task RegleAsync(HttpClient admin, string cle, bool actif) =>
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/admin/modules/{cle}", new { actif })).StatusCode);

    private static async Task<string[]> TextesAsync(HttpClient client, string chemin, string champ) =>
        [.. (await client.GetFromJsonAsync<JsonElement>(chemin)).EnumerateArray().Select(e => e.GetProperty(champ).ToString())];

    private static object Voiture(string poste) => new
    {
        telephone = ApiFactory.NumeroAuHasard(), immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}",
        travaux = "Travaux", montantTtc = 50m, poste, dureeMinutes = 30,
    };

    [Fact]
    public async Task Eteindre_la_mecanique_garde_la_vidange_partout()
    {
        var admin = await AdminAsync();
        await RegleAsync(admin, "mecanique", false);

        var services = await TextesAsync(admin, "/api/catalogue/services", "categorie");
        Assert.DoesNotContain("Mecanique", services);
        Assert.Contains("Vidange", services);
        Assert.DoesNotContain("Mecanique", await TextesAsync(admin, "/api/gerant/catalogue/services", "categorie"));

        var prestations = (await admin.GetFromJsonAsync<JsonElement>("/api/prestations")).GetProperty("prestations").EnumerateArray()
            .ToDictionary(p => p.GetProperty("cle").GetString()!, p => p.GetProperty("reservable").GetBoolean());
        Assert.False(prestations.ContainsKey("mecanique-rapide"));
        Assert.True(prestations["vidange"]);

        var garage = await admin.GetFromJsonAsync<JsonElement>("/api/garage");
        Assert.Equal(["Lavage", "Detailing", "Vidange"], garage.GetProperty("activites").EnumerateArray().Select(a => a.GetString()));
        Assert.Equal("Vidange", garage.GetProperty("postes").EnumerateArray().Single(p => p.GetProperty("cle").GetString() == "Mecanique").GetProperty("nom").GetString());

        // Une vidange se reçoit toujours, sur le même poste.
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/gerant/passages", Voiture("Mecanique"))).StatusCode);

        await RegleAsync(admin, "mecanique", true);
        Assert.Contains("Mecanique", await TextesAsync(admin, "/api/catalogue/services", "categorie"));
    }

    [Fact]
    public async Task Un_garage_qui_ne_fait_que_du_lavage_n_a_plus_les_autres_postes()
    {
        var admin = await AdminAsync();
        foreach (var cle in new[] { "detailing", "vidange", "mecanique" })
            await RegleAsync(admin, cle, false);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/gerant/passages", Voiture("Mecanique"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/gerant/passages", Voiture("Lavage"))).StatusCode);
        Assert.DoesNotContain("acces-mecanique", await admin.GetFromJsonAsync<string[]>("/api/moi/modules") ?? []);
        var profils = (await admin.GetFromJsonAsync<JsonElement>("/api/admin/droits")).GetProperty("profils").EnumerateArray().Select(p => p.GetProperty("role").GetString());
        Assert.DoesNotContain("mecanicien", profils);

        // La dernière activité ne s'éteint pas.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/modules/lavage", new { actif = false })).StatusCode);
    }

    [Theory]
    [InlineData("caisse", "/api/caisse/2026-12-01", "caisse")]
    [InlineData("achats-stock", "/api/stock/consommations", "stock")]
    [InlineData("personnel", null, "personnel")]
    [InlineData("messages", "/api/gerant/conversations", "messages")]
    public async Task Un_module_eteint_se_ferme_meme_pour_l_admin_puis_revient(string cle, string? route, string droit)
    {
        var admin = await AdminAsync();
        if (route is not null)
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(route)).StatusCode);

        await RegleAsync(admin, cle, false);
        Assert.DoesNotContain(droit, await admin.GetFromJsonAsync<string[]>("/api/moi/modules") ?? []);
        if (route is not null)
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(route)).StatusCode);
        var proposes = (await admin.GetFromJsonAsync<JsonElement>("/api/admin/droits")).GetProperty("modules").EnumerateArray().Select(m => m.GetProperty("cle").GetString());
        Assert.DoesNotContain(droit, proposes);

        await RegleAsync(admin, cle, true);
        await RegleAsync(admin, cle, true); // double clic
        if (route is not null)
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(route)).StatusCode);
    }

    [Fact]
    public async Task Sans_rendez_vous_rien_ne_se_reserve_en_ligne()
    {
        var admin = await AdminAsync();
        var client = await _api.ClientConnecteAsync(ApiFactory.NumeroAuHasard());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/client/disponibilites?serviceId=1")).StatusCode);

        await RegleAsync(admin, "rendez-vous", false);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/client/disponibilites?serviceId=1")).StatusCode);
        var prestations = (await client.GetFromJsonAsync<JsonElement>("/api/prestations")).GetProperty("prestations").EnumerateArray().ToList();
        Assert.All(prestations, p => Assert.False(p.GetProperty("reservable").GetBoolean()));
        Assert.Contains(prestations, p => p.GetProperty("formules").GetArrayLength() > 0); // elles restent visibles

        await using var db = baseDeTest.CreerContexte();
        var garage = await db.ModulesGarageAsync(default);
        Assert.DoesNotContain(OutilsAgent.Pour(garage), o => o.Nom == OutilsAgent.DemanderRdv);
        Assert.DoesNotContain("demander_rdv", PromptAgent.Consignes("Garage", garage, DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task Sans_offres_le_client_n_a_plus_de_carte_et_ses_tampons_l_attendent()
    {
        var admin = await AdminAsync();
        var client = await _api.ClientConnecteAsync(ApiFactory.NumeroAuHasard());
        Assert.NotEmpty((await client.GetFromJsonAsync<JsonElement>("/api/client/accueil")).GetProperty("cartes").EnumerateArray());

        await RegleAsync(admin, "offres", false);
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/api/client/accueil")).GetProperty("cartes").EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/gerant/offres")).StatusCode);

        await RegleAsync(admin, "offres", true);
        Assert.NotEmpty((await client.GetFromJsonAsync<JsonElement>("/api/client/accueil")).GetProperty("cartes").EnumerateArray());
    }

    [Fact]
    public async Task Sans_controle_qualite_l_ancien_reglage_obligatoire_ne_bloque_pas_prete()
    {
        var admin = await AdminAsync();
        await using (var db = baseDeTest.CreerContexte())
            await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.ControleQualiteObligatoire, true));
        var id = (await (await admin.PostAsJsonAsync("/api/gerant/passages", Voiture("Lavage"))).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" })).StatusCode);

        await RegleAsync(admin, "qualite", false);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" })).StatusCode);
    }

    [Fact]
    public async Task Seul_l_admin_change_les_modules()
    {
        var admin = await AdminAsync();
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero);
        var comptoir = await _api.ClientConnecteAsync(numero);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PutAsJsonAsync("/api/admin/modules/caisse", new { actif = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync("/api/admin/modules/inconnu", new { actif = false })).StatusCode);
    }
}
