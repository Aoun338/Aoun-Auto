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
public class TarifsApiTests(BaseDeTestFixture baseDeTest)
{
    private static async Task<HttpClient> ClientGerant(ApiFactory factory)
    {
        var client = factory.CreateClient();
        var jeton = await ApiFactory.ConnecterAsync(client, ApiFactory.TelephoneGerant);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        return client;
    }

    private async Task ViderGrilleAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.Tarifs.ExecuteDeleteAsync();
    }

    [Fact]
    public async Task Categories_de_depart_sans_aucun_prix()
    {
        await ViderGrilleAsync();
        using var factory = new ApiFactory(baseDeTest);
        var client = factory.CreateClient();

        var categories = await client.GetFromJsonAsync<JsonElement[]>("/api/tarifs/categories");
        var grille = await client.GetFromJsonAsync<JsonElement>("/api/tarifs/grille");

        Assert.Equal(["Petite citadine", "Compacte", "Berline", "SUV", "Grand SUV / 4x4", "Utilitaire"],
            categories!.Select(c => c.GetProperty("nom").GetString()!).ToArray());
        var cellules = grille.GetProperty("services").EnumerateArray()
            .SelectMany(s => s.GetProperty("cellules").EnumerateArray()).ToList();
        Assert.NotEmpty(cellules);
        Assert.All(cellules, c => Assert.Equal(JsonValueKind.Null, c.GetProperty("prixTtc").ValueKind));
    }

    [Fact]
    public async Task Modeles_de_reference_avec_categorie_et_photo()
    {
        using var factory = new ApiFactory(baseDeTest);

        var modeles = await factory.CreateClient().GetFromJsonAsync<JsonElement[]>("/api/tarifs/modeles");

        var golf = modeles!.Single(m => m.GetProperty("modele").GetString() == "Golf 8");
        Assert.Equal(2, golf.GetProperty("categorieVehiculeId").GetInt32());
        Assert.Equal("img/vehicules/vw-golf-8", golf.GetProperty("photo").GetString());
        // 23 modèles ont une photo d'illustration (3 d'origine + 20 modèles courants), les autres une silhouette.
        Assert.Equal(23, modeles!.Count(m => m.GetProperty("photo").GetString() is not null));
    }

    [Fact]
    public async Task Prix_a_confirmer_puis_fixe_par_le_gerant()
    {
        await ViderGrilleAsync();
        using var factory = new ApiFactory(baseDeTest);
        var client = await ClientGerant(factory);
        try
        {
            var avant = await client.GetFromJsonAsync<JsonElement>("/api/tarifs/prix?serviceId=1&categorieId=3");
            Assert.Equal("AConfirmer", avant.GetProperty("statut").GetString());

            var reponse = await client.PutAsJsonAsync("/api/gerant/tarifs/1/3", new { prixTtc = 12.3456m, surDevis = false });
            Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);

            var apres = await client.GetFromJsonAsync<JsonElement>("/api/tarifs/prix?serviceId=1&categorieId=3");
            Assert.Equal("Prix", apres.GetProperty("statut").GetString());
            Assert.Equal(12.346m, apres.GetProperty("prixTtc").GetDecimal());
            var autre = await client.GetFromJsonAsync<JsonElement>("/api/tarifs/prix?serviceId=1&categorieId=2");
            Assert.Equal("AConfirmer", autre.GetProperty("statut").GetString());

            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/gerant/tarifs/1/3")).StatusCode);
            var efface = await client.GetFromJsonAsync<JsonElement>("/api/tarifs/prix?serviceId=1&categorieId=3");
            Assert.Equal("AConfirmer", efface.GetProperty("statut").GetString());
        }
        finally
        {
            await ViderGrilleAsync();
        }
    }

    [Fact]
    public async Task Cellule_sur_devis()
    {
        await ViderGrilleAsync();
        using var factory = new ApiFactory(baseDeTest);
        var client = await ClientGerant(factory);
        try
        {
            await client.PutAsJsonAsync("/api/gerant/tarifs/7/5", new { prixTtc = (decimal?)null, surDevis = true });

            var prix = await client.GetFromJsonAsync<JsonElement>("/api/tarifs/prix?serviceId=7&categorieId=5");
            Assert.Equal("SurDevis", prix.GetProperty("statut").GetString());
        }
        finally
        {
            await ViderGrilleAsync();
        }
    }

    [Fact]
    public async Task Prix_negatif_ou_absent_400()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = await ClientGerant(factory);

        var negatif = await client.PutAsJsonAsync("/api/gerant/tarifs/1/3", new { prixTtc = -1m, surDevis = false });
        var vide = await client.PutAsJsonAsync("/api/gerant/tarifs/1/3", new { prixTtc = (decimal?)null, surDevis = false });
        var inconnu = await client.PutAsJsonAsync("/api/gerant/tarifs/999/3", new { prixTtc = 10m, surDevis = false });

        Assert.Equal(HttpStatusCode.BadRequest, negatif.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, vide.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inconnu.StatusCode);
    }

    [Fact]
    public async Task Gerant_ajoute_et_desactive_une_categorie()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = await ClientGerant(factory);
        int? id = null;
        try
        {
            var reponse = await client.PostAsJsonAsync("/api/gerant/categories-vehicule", new { nom = "Monospace", silhouette = "suv" });
            Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
            id = (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
            var publiques = await client.GetFromJsonAsync<JsonElement[]>("/api/tarifs/categories");
            Assert.Contains(publiques!, c => c.GetProperty("nom").GetString() == "Monospace");

            var desactive = await client.PutAsJsonAsync($"/api/gerant/categories-vehicule/{id}",
                new { nom = "Monospace", silhouette = "suv", ordre = 7, actif = false });
            Assert.Equal(HttpStatusCode.NoContent, desactive.StatusCode);
            publiques = await client.GetFromJsonAsync<JsonElement[]>("/api/tarifs/categories");
            Assert.DoesNotContain(publiques!, c => c.GetProperty("nom").GetString() == "Monospace");
            var toutes = await client.GetFromJsonAsync<JsonElement[]>("/api/gerant/categories-vehicule");
            Assert.Contains(toutes!, c => c.GetProperty("nom").GetString() == "Monospace" && !c.GetProperty("actif").GetBoolean());
        }
        finally
        {
            if (id is not null)
            {
                await using var db = baseDeTest.CreerContexte();
                await db.CategoriesVehicule.Where(c => c.Id == id).ExecuteDeleteAsync();
            }
        }
    }

    [Fact]
    public async Task Employe_ne_modifie_pas_les_tarifs()
    {
        using var factory = new ApiFactory(baseDeTest);
        const string telephone = "+21699000013";
        using (var scope = factory.Services.CreateScope())
        {
            var utilisateurs = scope.ServiceProvider.GetRequiredService<UserManager<Utilisateur>>();
            if (await utilisateurs.FindByNameAsync(telephone) is null)
            {
                var employe = new Utilisateur { UserName = telephone, PhoneNumber = telephone, NomAffiche = "Comptoir tarifs" };
                await utilisateurs.CreateAsync(employe);
                await utilisateurs.AddToRoleAsync(employe, Roles.Employe);
            }
        }
        var client = factory.CreateClient();
        var jeton = await ApiFactory.ConnecterAsync(client, telephone);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jeton);

        var reponse = await client.PutAsJsonAsync("/api/gerant/tarifs/1/3", new { prixTtc = 10m, surDevis = false });

        Assert.Equal(HttpStatusCode.Forbidden, reponse.StatusCode);
    }
}
