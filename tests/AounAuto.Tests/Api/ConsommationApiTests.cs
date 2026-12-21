using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AounAuto.Domain.Catalogue;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>Fiches de consommation par service et sorties de stock vers une voiture. Produits et services au nom unique (base partagée).</summary>
[Collection("Base")]
public class ConsommationApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private readonly List<int> _services = [];

    public Task InitializeAsync() => Task.CompletedTask;

    /// <summary>Les services créés pour le test disparaissent (le catalogue est compté par d'autres tests).</summary>
    public async Task DisposeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.Services.Where(s => _services.Contains(s.Id)).ExecuteDeleteAsync();
    }

    private readonly DateOnly _jour = new DateOnly(2001, 1, 1).AddDays(Random.Shared.Next(0, 8000));
    private string Jour => _jour.ToString("yyyy-MM-dd");

    private ApiFactory Factory() => new(baseDeTest,
        new FakeTimeProvider(new DateTimeOffset(_jour.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) + TimeSpan.FromHours(13)))
    {
        Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice()),
    };

    private static string Unique(string nom) => nom + " " + Guid.NewGuid().ToString("N")[..8];

    private static async Task<Guid> Id(HttpResponseMessage reponse)
    {
        Assert.True(reponse.IsSuccessStatusCode, await reponse.Content.ReadAsStringAsync());
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private async Task<int> ServiceAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        var service = new Service { Categorie = Categorie.Lavage, Nom = Unique("Lavage test"), Actif = true, DureeMinutes = 30 };
        db.Services.Add(service);
        await db.SaveChangesAsync();
        _services.Add(service.Id);
        return service.Id;
    }

    private const int Suv = 4; // catégories de véhicule de départ : 1 à 6

    /// <summary>Produit en litres avec 2 L en stock, achetés 12 DT HT le litre (TVA 19 % : 14,280 DT TTC le litre).</summary>
    private async Task<Guid> ShampoingAsync(HttpClient admin)
    {
        var produit = await Id(await admin.PostAsJsonAsync("/api/stock/produits", new { nom = Unique("Shampoing"), categorieId = 4, unite = "Litre" }));
        var achat = new
        {
            fournisseurId = (Guid?)null, date = Jour, numeroFacture = (string?)null, categorieId = 4,
            lignes = new[] { new { produitId = (Guid?)produit, libelle = (string?)null, quantite = 2m, prixUnitaireHt = 12m, tauxTva = 19m, remise = 0m } },
            timbre = 0m, payePar = "Garage", modePaiement = "Carte", paye = true,
        };
        var formulaire = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(achat), Encoding.UTF8, "application/json"), "achat" } };
        await Id(await admin.PostAsync("/api/achats", formulaire));
        return produit;
    }

    private static async Task<Guid> PassageAsync(HttpClient client, int? serviceId, int categorieVehiculeId)
    {
        var reponse = await client.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = $"9{Random.Shared.Next(1000000, 9999999)}", nom = "Sami", immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}",
            modele = "Clio", travaux = "Lavage complet", poste = "Lavage", dureeMinutes = 30, serviceId, categorieVehiculeId,
        });
        return await Id(reponse);
    }

    private static async Task<decimal> QuantiteAsync(HttpClient client, Guid produit) =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/stock/produits/{produit}")).GetProperty("produit").GetProperty("quantite").GetDecimal();

    [Fact]
    public async Task La_fiche_sort_les_produits_quand_la_voiture_est_prete_avec_le_dosage_de_sa_categorie()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var service = await ServiceAsync();
        var shampoing = await ShampoingAsync(admin);
        const int suv = Suv;

        // 1 L pour 10 voitures, mais 0,2 L pour un SUV.
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/stock/consommations",
            new { serviceId = service, produitId = shampoing, quantiteParVoiture = 0.1m, note = "Dilution 1:10" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/stock/consommations",
            new { serviceId = service, produitId = shampoing, categorieVehiculeId = suv, quantiteParVoiture = 0.2m })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/stock/consommations",
            new { serviceId = service, produitId = shampoing, quantiteParVoiture = 0.5m })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/stock/consommations",
            new { serviceId = service, produitId = shampoing, categorieVehiculeId = 1, quantiteParVoiture = 0m })).StatusCode);

        var fiches = await admin.GetFromJsonAsync<JsonElement>("/api/stock/consommations");
        var fiche = fiches.GetProperty("services").EnumerateArray().Single(s => s.GetProperty("serviceId").GetInt32() == service);
        var generale = fiche.GetProperty("lignes").EnumerateArray().Single(l => l.GetProperty("categorieVehiculeId").ValueKind == JsonValueKind.Null);
        Assert.Equal(10m, generale.GetProperty("voituresParUnite").GetDecimal());
        Assert.Equal(1.428m, generale.GetProperty("coutParVoiture").GetDecimal());

        // Un SUV et une citadine passent à « prête » : 0,2 L puis 0,1 L sortent, une seule fois.
        var voitureSuv = await PassageAsync(admin, service, suv);
        var citadine = await PassageAsync(admin, service, 1);
        (await admin.PutAsJsonAsync($"/api/gerant/passages/{voitureSuv}/etape", new { etape = "Prete", montantTtc = 30m })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/gerant/passages/{citadine}/etape", new { etape = "Prete", montantTtc = 20m })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/gerant/passages/{citadine}/etape", new { etape = "Prete", montantTtc = 20m })).EnsureSuccessStatusCode();
        Assert.Equal(1.7m, await QuantiteAsync(admin, shampoing));

        var voiture = await admin.GetFromJsonAsync<JsonElement>($"/api/stock/voitures/{voitureSuv}");
        Assert.True(voiture.GetProperty("ficheAppliquee").GetBoolean());
        var sortie = voiture.GetProperty("sorties").EnumerateArray().Single();
        Assert.Equal("ConsommationPrestation", sortie.GetProperty("type").GetString());
        Assert.Equal(0.2m, sortie.GetProperty("quantite").GetDecimal());
        Assert.Equal(2.856m, voiture.GetProperty("coutProduits").GetDecimal());
        Assert.Equal(27.144m, voiture.GetProperty("marge").GetDecimal());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"/api/stock/voitures/{voitureSuv}/fiche", null)).StatusCode);

        // Une sortie annulée remet le produit en stock ; elle ne s'annule qu'une fois.
        var sortieId = sortie.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/stock/sorties/{sortieId}/annuler", new { motif = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/stock/sorties/{sortieId}/annuler", new { motif = "Pas lavée" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/stock/sorties/{sortieId}/annuler", new { motif = "Encore" })).StatusCode);
        Assert.Equal(1.9m, await QuantiteAsync(admin, shampoing));
        voiture = await admin.GetFromJsonAsync<JsonElement>($"/api/stock/voitures/{voitureSuv}");
        Assert.True(voiture.GetProperty("sorties").EnumerateArray().Single().GetProperty("annulee").GetBoolean());
        Assert.Equal(0m, voiture.GetProperty("coutProduits").GetDecimal());
    }

    [Fact]
    public async Task Le_comptoir_sort_un_produit_a_la_main_sans_voir_les_couts_et_jamais_plus_que_le_stock()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero);
        var comptoir = await factory.ClientConnecteAsync(numero);
        var shampoing = await ShampoingAsync(admin);
        var passage = await PassageAsync(comptoir, null, 1);

        Assert.Equal(HttpStatusCode.BadRequest, (await comptoir.PostAsJsonAsync($"/api/stock/voitures/{passage}/sorties",
            new { lignes = new[] { new { produitId = shampoing, quantite = 2.5m } } })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await comptoir.PostAsJsonAsync($"/api/stock/voitures/{passage}/sorties",
            new { lignes = new[] { new { produitId = shampoing, quantite = 0.5m } }, motif = "Tapis très sales" })).StatusCode);
        Assert.Equal(1.5m, await QuantiteAsync(admin, shampoing));

        var voiture = await comptoir.GetFromJsonAsync<JsonElement>($"/api/stock/voitures/{passage}");
        Assert.False(voiture.GetProperty("voitLesCouts").GetBoolean());
        Assert.Equal(JsonValueKind.Null, voiture.GetProperty("coutProduits").ValueKind);
        Assert.Equal(JsonValueKind.Null, voiture.GetProperty("sorties")[0].GetProperty("cout").ValueKind);

        // Pas de service : pas de fiche à appliquer. Le comptoir ne modifie pas les fiches.
        Assert.Equal(HttpStatusCode.BadRequest, (await comptoir.PostAsync($"/api/stock/voitures/{passage}/fiche", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.PostAsJsonAsync("/api/stock/consommations",
            new { serviceId = 1, produitId = shampoing, quantiteParVoiture = 0.1m })).StatusCode);
    }

    [Fact]
    public async Task Sans_sortie_automatique_la_fiche_se_sort_a_la_main_et_la_rupture_est_notee()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var service = await ServiceAsync();
        var shampoing = await ShampoingAsync(admin);
        (await admin.PostAsJsonAsync("/api/stock/consommations", new { serviceId = service, produitId = shampoing, quantiteParVoiture = 3m }))
            .EnsureSuccessStatusCode();
        var passage = await PassageAsync(admin, service, 1);
        try
        {
            (await admin.PutAsJsonAsync("/api/stock/consommations/automatique", new { active = false })).EnsureSuccessStatusCode();
            (await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete", montantTtc = 20m })).EnsureSuccessStatusCode();
            Assert.Equal(2m, await QuantiteAsync(admin, shampoing));
        }
        finally
        {
            (await admin.PutAsJsonAsync("/api/stock/consommations/automatique", new { active = true })).EnsureSuccessStatusCode();
        }

        // 3 L demandés, 2 L en stock : 2 L sortent et la sortie le dit.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/stock/voitures/{passage}/fiche", null)).StatusCode);
        Assert.Equal(0m, await QuantiteAsync(admin, shampoing));
        var sortie = (await admin.GetFromJsonAsync<JsonElement>($"/api/stock/voitures/{passage}")).GetProperty("sorties")[0];
        Assert.Equal(2m, sortie.GetProperty("quantite").GetDecimal());
        Assert.Contains("stock insuffisant", sortie.GetProperty("motif").GetString());

        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(service, (await db.Passages.SingleAsync(p => p.Id == passage)).ServiceId);
    }
}
