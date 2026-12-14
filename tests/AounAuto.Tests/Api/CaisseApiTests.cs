using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>
/// Chaque test se place sur un jour passé que personne d'autre n'utilise (la base est partagée),
/// à 14:00 heure de Tunis, avec une horloge factice.
/// </summary>
[Collection("Base")]
public class CaisseApiTests(BaseDeTestFixture baseDeTest)
{
    private readonly DateOnly _jour = new DateOnly(2001, 1, 1).AddDays(Random.Shared.Next(0, 8000));
    private FakeTimeProvider? _horloge;

    private string Jour => _jour.ToString("yyyy-MM-dd");

    private ApiFactory Factory(TimeSpan? heureUtc = null)
    {
        _horloge = new FakeTimeProvider(new DateTimeOffset(_jour.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) + (heureUtc ?? TimeSpan.FromHours(13)));
        return new ApiFactory(baseDeTest, _horloge) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice()) };
    }

    private static async Task<Guid> VoitureAsync(HttpClient client, string poste, decimal montant, string etape = "Payee")
    {
        var creation = await client.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = ApiFactory.NumeroAuHasard(), nom = "Ali", immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}",
            travaux = "Travaux", montantTtc = montant, poste, dureeMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, creation.StatusCode);
        var id = (await creation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        if (etape is "Prete" or "Payee")
            (await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" })).EnsureSuccessStatusCode();
        if (etape == "Payee")
            (await client.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" })).EnsureSuccessStatusCode();
        return id;
    }

    private static Task<HttpResponseMessage> AjouterDepense(HttpClient client, string jour, string libelle, decimal montant, string colonne) =>
        client.PostAsJsonAsync($"/api/caisse/{jour}/depenses", new { libelle, montant, colonne });

    private async Task<JsonElement> Caisse(HttpClient client, string? jour = null)
    {
        var reponse = await client.GetAsync($"/api/caisse/{jour ?? Jour}");
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        return await reponse.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static decimal D(JsonElement e, params string[] chemin) =>
        chemin.Aggregate(e, (x, p) => x.GetProperty(p)).GetDecimal();

    private async Task<HttpClient> ComptoirAsync(ApiFactory factory, HttpClient admin)
    {
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero);
        return await factory.ClientConnecteAsync(numero);
    }

    [Fact]
    public async Task Resume_du_jour_par_service()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await VoitureAsync(admin, "Lavage", 20m);
        await VoitureAsync(admin, "Detailing", 500m);
        await VoitureAsync(admin, "Mecanique", 120m);
        await AjouterDepense(admin, Jour, "Produits", 35.5m, "Lavage");
        await AjouterDepense(admin, Jour, "Pièce", 80m, "Mecanique");
        await AjouterDepense(admin, Jour, "Électricité", 25m, "Commun");

        var caisse = await Caisse(admin);

        Assert.Equal(520m, D(caisse, "resume", "lavageDetailing", "recettes"));
        Assert.Equal(484.5m, D(caisse, "resume", "lavageDetailing", "benefice"));
        Assert.Equal(40m, D(caisse, "resume", "mecanique", "benefice"));
        Assert.Equal(-25m, D(caisse, "resume", "commun", "benefice"));
        Assert.Equal(499.5m, D(caisse, "resume", "benefice"));
        Assert.Equal(102.185m, D(caisse, "resume", "tvaIncluse"));
        Assert.Equal(3, caisse.GetProperty("recettes").GetArrayLength());
        Assert.Equal(3, caisse.GetProperty("depenses").GetArrayLength());
        Assert.False(caisse.GetProperty("fermee").GetBoolean());
        Assert.True(caisse.GetProperty("modifiableParComptoir").GetBoolean());
    }

    [Fact]
    public async Task Voiture_prete_non_payee_dans_a_encaisser()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await VoitureAsync(admin, "Lavage", 45m, "Prete");

        var caisse = await Caisse(admin);

        var ligne = caisse.GetProperty("aEncaisser").EnumerateArray().Single(a => a.GetProperty("passageId").GetGuid() == id);
        Assert.Equal(45m, ligne.GetProperty("montant").GetDecimal());
        Assert.Equal(0, caisse.GetProperty("recettes").GetArrayLength());
    }

    [Fact]
    public async Task Payee_a_23h30_utc_compte_le_lendemain_a_tunis()
    {
        using var factory = Factory(TimeSpan.FromHours(23.5));
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await VoitureAsync(admin, "Mecanique", 60m);

        Assert.Equal(0, (await Caisse(admin)).GetProperty("recettes").GetArrayLength());
        Assert.Equal(60m, D(await Caisse(admin, _jour.AddDays(1).ToString("yyyy-MM-dd")), "resume", "totalRecettes"));
    }

    [Fact]
    public async Task Comptoir_ajoute_depense_du_jour()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);

        var reponse = await AjouterDepense(comptoir, Jour, "Éponges", 12m, "Lavage");

        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        var id = (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent,
            (await comptoir.PutAsJsonAsync($"/api/caisse/depenses/{id}", new { libelle = "Éponges x2", montant = 24m, colonne = "Lavage" })).StatusCode);
        Assert.Equal(24m, D(await Caisse(comptoir), "resume", "lavageDetailing", "depenses"));
        Assert.Equal(HttpStatusCode.NoContent, (await comptoir.DeleteAsync($"/api/caisse/depenses/{id}")).StatusCode);
    }

    [Fact]
    public async Task Comptoir_depense_jour_passe_403()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);
        var hier = _jour.AddDays(-1).ToString("yyyy-MM-dd");

        var reponse = await AjouterDepense(comptoir, hier, "Oubli", 10m, "Commun");

        Assert.Equal(HttpStatusCode.Forbidden, reponse.StatusCode);
        Assert.False((await Caisse(comptoir, hier)).GetProperty("modifiableParComptoir").GetBoolean());
        Assert.Equal(HttpStatusCode.Created, (await AjouterDepense(admin, hier, "Oubli", 10m, "Commun")).StatusCode);
    }

    [Fact]
    public async Task Comptoir_depense_apres_fermeture_403()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptoir = await ComptoirAsync(factory, admin);
        var avant = await AjouterDepense(comptoir, Jour, "Café", 5m, "Commun");
        var id = (await avant.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await comptoir.PostAsync($"/api/caisse/{Jour}/fermeture", null)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await AjouterDepense(comptoir, Jour, "Café", 5m, "Commun")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.DeleteAsync($"/api/caisse/depenses/{id}")).StatusCode);
    }

    [Fact]
    public async Task Admin_modifie_depense_jour_ferme()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var creation = await AjouterDepense(admin, Jour, "Loyer", 300m, "Commun");
        var id = (await creation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await admin.PostAsync($"/api/caisse/{Jour}/fermeture", null)).EnsureSuccessStatusCode();

        var reponse = await admin.PutAsJsonAsync($"/api/caisse/depenses/{id}", new { libelle = "Loyer", montant = 250m, colonne = "Commun" });

        Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);
        var caisse = await Caisse(admin);
        Assert.Equal(-250m, D(caisse, "resume", "benefice"));
        Assert.Equal(-300m, D(caisse, "aLaFermeture", "benefice"));
        Assert.Equal(50m, D(caisse, "ecartDepuisFermeture"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task Depense_montant_nul_ou_negatif_400(decimal montant)
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);

        var reponse = await AjouterDepense(admin, Jour, "Erreur", montant, "Lavage");

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal(0, (await Caisse(admin)).GetProperty("depenses").GetArrayLength());
    }

    [Fact]
    public async Task Fermeture_enregistre_les_totaux()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await VoitureAsync(admin, "Detailing", 500m);
        await AjouterDepense(admin, Jour, "Cire", 40m, "Detailing");

        var reponse = await admin.PostAsync($"/api/caisse/{Jour}/fermeture", null);

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var caisse = await reponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(caisse.GetProperty("fermee").GetBoolean());
        Assert.Equal(460m, D(caisse, "aLaFermeture", "benefice"));
        Assert.Equal(0m, D(caisse, "ecartDepuisFermeture"));
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(500m, (await db.CloturesCaisse.SingleAsync(c => c.Jour == _jour)).RecettesDetailing);
    }

    [Fact]
    public async Task Fermeture_en_double_une_seule_cloture()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);

        var reponses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => admin.PostAsync($"/api/caisse/{Jour}/fermeture", null)));

        Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(reponses.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(1, await db.CloturesCaisse.CountAsync(c => c.Jour == _jour));
    }

    [Fact]
    public async Task Payee_apres_fermeture_compte_jour_j_avec_ecart()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await VoitureAsync(admin, "Lavage", 45m, "Prete");
        (await admin.PostAsync($"/api/caisse/{Jour}/fermeture", null)).EnsureSuccessStatusCode();
        _horloge!.Advance(TimeSpan.FromHours(1));

        (await admin.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" })).EnsureSuccessStatusCode();

        var caisse = await Caisse(admin);
        Assert.Equal(45m, D(caisse, "resume", "totalRecettes"));
        Assert.Equal(45m, D(caisse, "ecartDepuisFermeture"));
    }

    [Fact]
    public async Task Paiement_et_depense_egaux_apres_fermeture_restent_visibles()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await VoitureAsync(admin, "Lavage", 45m, "Prete");
        (await admin.PostAsync($"/api/caisse/{Jour}/fermeture", null)).EnsureSuccessStatusCode();
        _horloge!.Advance(TimeSpan.FromHours(1));

        (await admin.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" })).EnsureSuccessStatusCode();
        await AjouterDepense(admin, Jour, "Produits", 45m, "Lavage");

        var caisse = await Caisse(admin);
        Assert.Equal(0m, D(caisse, "ecartDepuisFermeture"));
        Assert.True(caisse.GetProperty("modifieApresFermeture").GetBoolean());
    }

    [Fact]
    public async Task Changement_de_poste_apres_fermeture_visible()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await VoitureAsync(admin, "Lavage", 45m);
        (await admin.PostAsync($"/api/caisse/{Jour}/fermeture", null)).EnsureSuccessStatusCode();

        (await admin.PutAsJsonAsync($"/api/gerant/passages/{id}/correction", new { montantTtc = 45m, poste = "Mecanique" })).EnsureSuccessStatusCode();

        Assert.True((await Caisse(admin)).GetProperty("modifieApresFermeture").GetBoolean());
    }

    [Fact]
    public async Task Correction_voiture_montant_arrondi_a_zero_400()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var id = await VoitureAsync(admin, "Lavage", 45m);

        var reponse = await admin.PutAsJsonAsync($"/api/gerant/passages/{id}/correction", new { montantTtc = 0.0004m, poste = "Lavage" });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Jour_futur_400()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var demain = _jour.AddDays(1).ToString("yyyy-MM-dd");

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"/api/caisse/{demain}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AjouterDepense(admin, demain, "x", 1m, "Commun")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"/api/caisse/{demain}/fermeture", null)).StatusCode);
    }

    [Fact]
    public async Task Caisse_affiche_remises_du_jour()
    {
        var remise = AvantagesAtelierApiTests.Campagne();
        (remise.DebutLe, remise.FinLe, remise.Pourcentage) = (null, null, 20m);
        await using var offres = await AvantagesAtelierApiTests.OffresIsolees.CreerAsync(baseDeTest, remise, AvantagesAtelierApiTests.ApresDetailing());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var tel = ApiFactory.NumeroAuHasard();
        var detailing = await AvantagesAtelierApiTests.VoitureAsync(admin, tel, AounAuto.Domain.Garage.TypePoste.Detailing, 180m, "Recue");
        (await admin.PostAsJsonAsync($"/api/gerant/passages/{detailing}/avantage", new { reference = $"offre:{offres.Offres[0].Id}" })).EnsureSuccessStatusCode();
        await AvantagesAtelierApiTests.AvancerAsync(admin, detailing, "Payee");
        var lavage = await AvantagesAtelierApiTests.VoitureAsync(admin, tel, AounAuto.Domain.Garage.TypePoste.Lavage, 20m, "Recue");
        var bon = (await admin.GetFromJsonAsync<List<JsonElement>>($"/api/gerant/passages/{lavage}/avantages"))!
            .First(a => a.GetProperty("ref").GetString()!.StartsWith("bon:")).GetProperty("ref").GetString();
        (await admin.PostAsJsonAsync($"/api/gerant/passages/{lavage}/avantage", new { reference = bon })).EnsureSuccessStatusCode();
        await AvantagesAtelierApiTests.AvancerAsync(admin, lavage, "Payee");

        var caisse = await Caisse(admin);

        Assert.Equal(56.000m, D(caisse, "totalRemises"));
        var recettes = caisse.GetProperty("recettes").EnumerateArray().ToList();
        Assert.Equal(144m, recettes.Sum(r => r.GetProperty("montant").GetDecimal()));
        var recetteDetailing = recettes.Single(r => r.GetProperty("passageId").GetGuid() == detailing);
        Assert.Equal("Aïd test", recetteDetailing.GetProperty("avantage").GetString());
        Assert.Equal(180m, recetteDetailing.GetProperty("montantAvantRemise").GetDecimal());
    }
}
