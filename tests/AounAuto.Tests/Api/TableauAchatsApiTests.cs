using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AounAuto.Domain.Catalogue;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>Tableau de bord des achats et exports. Un jour au hasard pour ne pas compter les achats des autres tests (base partagée).</summary>
[Collection("Base")]
public class TableauAchatsApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private readonly List<int> _services = [];
    private readonly DateOnly _jour = new DateOnly(2001, 1, 1).AddDays(Random.Shared.Next(0, 8000));
    private string Jour => _jour.ToString("yyyy-MM-dd");

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.Services.Where(s => _services.Contains(s.Id)).ExecuteDeleteAsync();
    }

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

    private async Task<Guid> AchatAsync(HttpClient admin, Guid? produit, decimal quantite, decimal prixHt, decimal tva, string payePar, string mode,
        bool paye = true, bool rembourser = false)
    {
        var achat = new
        {
            fournisseurId = (Guid?)null, date = Jour, numeroFacture = (string?)null, categorieId = 4,
            lignes = new[] { new { produitId = produit, libelle = produit is null ? "Chiffons" : null, quantite, prixUnitaireHt = prixHt, tauxTva = tva, remise = 0m } },
            timbre = 0m, payePar, modePaiement = mode, paye, demanderRemboursement = rembourser,
        };
        var formulaire = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(achat), Encoding.UTF8, "application/json"), "achat" } };
        return await Id(await admin.PostAsync("/api/achats", formulaire));
    }

    [Fact]
    public async Task Le_tableau_de_bord_et_les_exports_donnent_les_chiffres_de_la_periode()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);

        // 2 L de shampoing à 14,280 DT TTC, des chiffons payés de sa poche par le propriétaire, une facture à payer, un achat annulé.
        var shampoing = await Id(await admin.PostAsJsonAsync("/api/stock/produits", new { nom = Unique("Shampoing"), categorieId = 4, unite = "Litre" }));
        await AchatAsync(admin, shampoing, 2m, 12m, 19m, "Garage", "Carte");
        await AchatAsync(admin, null, 1m, 10m, 19m, "Proprietaire", "EspecesHorsCaisse", rembourser: true);
        await AchatAsync(admin, null, 1m, 100m, 0m, "Garage", "Virement", paye: false);
        var annule = await AchatAsync(admin, null, 1m, 50m, 0m, "Garage", "Carte");
        Assert.True((await admin.PostAsJsonAsync($"/api/achats/{annule}/annuler", new { motif = "Saisi deux fois" })).IsSuccessStatusCode);

        // Une voiture du service sort 0,1 L de shampoing (1,428 DT).
        int service;
        await using (var db = baseDeTest.CreerContexte())
        {
            var s = new Service { Categorie = Categorie.Lavage, Nom = Unique("Lavage tableau"), Actif = true, DureeMinutes = 30 };
            db.Services.Add(s);
            await db.SaveChangesAsync();
            _services.Add(service = s.Id);
        }
        (await admin.PostAsJsonAsync("/api/stock/consommations", new { serviceId = service, produitId = shampoing, quantiteParVoiture = 0.1m }))
            .EnsureSuccessStatusCode();
        var passage = await Id(await admin.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = $"9{Random.Shared.Next(1000000, 9999999)}", nom = "Sami", immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}",
            modele = "Clio", travaux = "Lavage", poste = "Lavage", dureeMinutes = 30, serviceId = service, categorieVehiculeId = 1,
        }));
        (await admin.PutAsJsonAsync($"/api/gerant/passages/{passage}/etape", new { etape = "Prete", montantTtc = 20m })).EnsureSuccessStatusCode();

        var t = await admin.GetFromJsonAsync<JsonElement>($"/api/achats/tableau-de-bord?du={Jour}&au={Jour}");
        Assert.Equal(140.46m, t.GetProperty("totalTtc").GetDecimal());
        Assert.Equal(3, t.GetProperty("nombreAchats").GetInt32());
        Assert.Equal(1, t.GetProperty("annules").GetInt32());
        Assert.True(t.GetProperty("facturesAPayer").GetDecimal() >= 100m);
        var payeurs = t.GetProperty("parPayeur").EnumerateArray().ToDictionary(x => x.GetProperty("nom").GetString()!, x => x.GetProperty("montant").GetDecimal());
        Assert.Equal(128.56m, payeurs["Garage"]);
        Assert.Equal(11.9m, payeurs["Propriétaire (de sa poche)"]);
        var remboursements = t.GetProperty("remboursements");
        Assert.Equal(1, remboursements.GetProperty("demandes").GetInt32());
        Assert.Equal(11.9m, remboursements.GetProperty("montantDemande").GetDecimal());
        Assert.Equal(28.56m, t.GetProperty("stock").GetProperty("entrees").GetDecimal());
        Assert.Equal(1.428m, t.GetProperty("stock").GetProperty("sortiesVoitures").GetDecimal());
        var produit = t.GetProperty("produitsConsommes").EnumerateArray().Single();
        Assert.Equal(0.1m, produit.GetProperty("quantite").GetDecimal());
        var parService = t.GetProperty("consommationParService").EnumerateArray().Single();
        Assert.Equal(1, parService.GetProperty("voitures").GetInt32());
        Assert.Equal(1.428m, parService.GetProperty("coutMoyen").GetDecimal());

        // Excel : une feuille par liste, l'achat annulé reste visible.
        var excel = await admin.GetAsync($"/api/achats/export/excel?du={Jour}&au={Jour}");
        Assert.Equal(HttpStatusCode.OK, excel.StatusCode);
        Assert.Equal($"achats-{Jour}-au-{Jour}.xlsx", excel.Content.Headers.ContentDisposition?.FileNameStar ?? excel.Content.Headers.ContentDisposition?.FileName);
        using (var classeur = new XLWorkbook(await excel.Content.ReadAsStreamAsync()))
        {
            Assert.Equal(["Résumé", "Achats", "Lignes", "Règlements", "Remboursements", "Stock (aujourd'hui)", "Mouvements de stock", "Journal"],
                classeur.Worksheets.Select(f => f.Name));
            var achats = classeur.Worksheet("Achats");
            Assert.Equal(5, achats.LastRowUsed()!.RowNumber());
            Assert.Contains(achats.Column(18).CellsUsed(), c => c.GetString() == "Annulé");
            Assert.Equal(1, classeur.Worksheet("Remboursements").LastRowUsed()!.RowNumber() - 1);
        }

        // PDF : un vrai fichier PDF.
        var pdf = await admin.GetAsync($"/api/achats/export/pdf?du={Jour}&au={Jour}");
        Assert.True(pdf.IsSuccessStatusCode, await pdf.Content.ReadAsStringAsync());
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        var octets = await pdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", Encoding.ASCII.GetString(octets, 0, 4));
    }

    [Fact]
    public async Task Le_tableau_de_bord_demande_l_acces_tous_les_achats_et_une_periode_valable()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero);
        var comptoir = await factory.ClientConnecteAsync(numero);

        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/achats/tableau-de-bord")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/achats/export/excel")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"/api/achats/tableau-de-bord?du={Jour}&au={_jour.AddDays(-1):yyyy-MM-dd}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"/api/achats/export/pdf?du={_jour.AddDays(-500):yyyy-MM-dd}&au={Jour}")).StatusCode);

        // Sans dates : du 1er du mois à aujourd'hui.
        var t = await admin.GetFromJsonAsync<JsonElement>("/api/achats/tableau-de-bord");
        Assert.Equal(new DateOnly(_jour.Year, _jour.Month, 1).ToString("yyyy-MM-dd"), t.GetProperty("du").GetString());
        Assert.Equal(Jour, t.GetProperty("au").GetString());
    }
}
