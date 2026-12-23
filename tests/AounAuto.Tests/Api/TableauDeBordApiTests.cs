using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>
/// Chaque test se place le 10 d'un mois entre 1950 et 1990 : les tests de la caisse utilisent les jours à partir de 2001,
/// donc ce mois n'a que les données du test. Deux tests n'ont jamais le même mois, ni deux mois qui se suivent
/// (le mois d'avant doit être vide) : un tirage au hasard tombait parfois deux fois sur le même.
/// </summary>
[Collection("Base")]
public class TableauDeBordApiTests(BaseDeTestFixture baseDeTest)
{
    private static int _tests;
    private readonly DateOnly _jour = new DateOnly(1950, 1, 10).AddMonths(2 * Interlocked.Increment(ref _tests));

    private ApiFactory Factory() => new(baseDeTest,
        new FakeTimeProvider(new DateTimeOffset(_jour.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) + TimeSpan.FromHours(13)))
    {
        Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice()),
    };

    private static async Task VoitureAsync(HttpClient client, string poste, decimal montant)
    {
        var creation = await client.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = ApiFactory.NumeroAuHasard(), nom = "Ali", immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}",
            travaux = "Travaux", montantTtc = montant, poste, dureeMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, creation.StatusCode);
        var id = (await creation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" })).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" })).EnsureSuccessStatusCode();
    }

    private static async Task DepenseAsync(HttpClient client, DateOnly jour, decimal montant, string colonne) =>
        (await client.PostAsJsonAsync($"/api/caisse/{jour:yyyy-MM-dd}/depenses", new { libelle = "Dépense", montant, colonne }))
        .EnsureSuccessStatusCode();

    private static decimal D(JsonElement e, params string[] chemin) => chemin.Aggregate(e, (x, p) => x.GetProperty(p)).GetDecimal();

    [Fact]
    public async Task Mois_en_cours_par_service_avec_jours_non_fermes()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await VoitureAsync(admin, "Lavage", 20m);
        await VoitureAsync(admin, "Detailing", 500m);
        await VoitureAsync(admin, "Mecanique", 120m);
        await DepenseAsync(admin, _jour, 80m, "Mecanique");
        var le3 = _jour.AddDays(-7);
        await DepenseAsync(admin, le3, 40m, "Commun");

        var reponse = await admin.GetAsync("/api/admin/tableau-de-bord?periode=mois");

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var t = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Mois", t.GetProperty("periode").GetString());
        Assert.Equal(new DateOnly(_jour.Year, _jour.Month, 1), t.GetProperty("du").Deserialize<DateOnly>());
        Assert.Equal(_jour, t.GetProperty("au").Deserialize<DateOnly>());
        Assert.Equal(640m, D(t, "bilan", "totalRecettes"));
        Assert.Equal(120m, D(t, "bilan", "totalDepenses"));
        Assert.Equal(520m, D(t, "bilan", "benefice"));
        Assert.Equal(40m, D(t, "bilan", "depensesCommunes"));
        Assert.Equal(3, t.GetProperty("bilan").GetProperty("nombreVoitures").GetInt32());
        var services = t.GetProperty("bilan").GetProperty("services").EnumerateArray().ToList();
        Assert.Equal(["Lavage", "Detailing", "Mécanique"], services.Select(s => s.GetProperty("nom").GetString()));
        Assert.Equal(40m, D(services[2], "benefice"));
        Assert.Equal(3, t.GetProperty("nouveauxClients").GetInt32());
        // Mois d'avant vide : pas d'évolution en pour cent.
        Assert.Equal(0m, D(t, "precedente", "totalRecettes"));
        Assert.Equal(JsonValueKind.Null, t.GetProperty("precedente").GetProperty("evolutionRecettes").ValueKind);
        // Le 3 a une dépense mais pas de fermeture ; aujourd'hui n'est pas compté.
        Assert.Equal([le3], t.GetProperty("aValider").GetProperty("joursNonFermes").Deserialize<List<DateOnly>>());
    }

    [Fact]
    public async Task Jour_d_avant_compare()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await VoitureAsync(admin, "Lavage", 30m);

        var t = await admin.GetFromJsonAsync<JsonElement>($"/api/admin/tableau-de-bord?periode=Jour&jour={_jour:yyyy-MM-dd}");

        Assert.Equal(30m, D(t, "bilan", "totalRecettes"));
        Assert.Equal(_jour.AddDays(-1), t.GetProperty("precedente").GetProperty("du").Deserialize<DateOnly>());
    }

    [Fact]
    public async Task Periode_inconnue_ou_jour_futur_refuses()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/admin/tableau-de-bord?periode=annee")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.GetAsync($"/api/admin/tableau-de-bord?jour={_jour.AddDays(1):yyyy-MM-dd}")).StatusCode);
    }

    [Fact]
    public async Task Reserve_a_l_admin()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom = "Sami", role = "gerant" })).EnsureSuccessStatusCode();
        var gerant = await factory.ClientConnecteAsync(numero);

        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.GetAsync("/api/admin/tableau-de-bord")).StatusCode);
    }
}
