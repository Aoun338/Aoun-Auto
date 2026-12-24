using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Infrastructure.Relances;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

/// <summary>Contrôle technique et assurance : dates notées à la réception, client prévenu une fois avant chaque date.</summary>
[Collection("Base")]
public class PapiersApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    /// <summary>Mardi 1er décembre 2026, 9 h 10 en Tunisie.</summary>
    private readonly FakeTimeProvider _horloge = new(new DateTimeOffset(2026, 12, 1, 8, 10, 0, TimeSpan.Zero));
    private readonly EnvoiFactice _envoi = new();
    private readonly string _telephone = ApiFactory.NumeroAuHasard();
    private readonly string _plaque = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}";

    public async Task InitializeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.Passages.ExecuteDeleteAsync();
        await db.RappelsPapiers.ExecuteDeleteAsync();
        await db.Vehicules.ExecuteUpdateAsync(v => v.SetProperty(x => x.ControleTechniqueLe, (DateOnly?)null).SetProperty(x => x.AssuranceLe, (DateOnly?)null));
        await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.PapiersAutomatiques, true).SetProperty(x => x.PapiersJoursAvant, 15));
    }

    public Task DisposeAsync() => InitializeAsync();

    private ApiFactory Factory(IEnvoiWhatsApp? envoi = null) => new(baseDeTest, _horloge) { Remplacements = s => s.AddSingleton(envoi ?? _envoi) };

    private Task<HttpResponseMessage> ReceptionAsync(HttpClient admin, string? controle, string? assurance, string? telephone = null) =>
        admin.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = telephone ?? _telephone, nom = "Amira", immatriculation = _plaque, modele = "Clio", travaux = "Lavage", poste = "Lavage", dureeMinutes = 60,
            controleTechniqueLe = controle, assuranceLe = assurance,
        });

    private static async Task MatinAsync(ApiFactory factory)
    {
        using var portee = factory.Services.CreateScope();
        await portee.ServiceProvider.GetRequiredService<ServicePapiers>().ExecuterAsync(CancellationToken.None);
    }

    private static async Task<(List<JsonElement> Dus, List<JsonElement> Faits)> PageAsync(HttpClient client)
    {
        var page = await client.GetFromJsonAsync<JsonElement>("/api/gerant/relances");
        return (page.GetProperty("papiers").EnumerateArray().ToList(), page.GetProperty("papiersFaits").EnumerateArray().ToList());
    }

    [Fact]
    public async Task Le_client_est_prevenu_une_fois_quinze_jours_avant_meme_sans_accord_pour_les_offres()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        Assert.Equal(HttpStatusCode.Created, (await ReceptionAsync(admin, "2026-12-20", "2027-03-10")).StatusCode);

        await MatinAsync(factory); // 19 jours avant
        Assert.Empty(_envoi.Modeles);
        _horloge.Advance(TimeSpan.FromDays(4)); // 15 jours avant
        await MatinAsync(factory);
        await MatinAsync(factory);

        var message = Assert.Single(_envoi.Modeles);
        Assert.Equal((_telephone, ServicePapiers.Modele), (message.Telephone, message.Modele));
        Assert.Equal(["Amira", $"Clio ({_plaque})", "contrôle technique le 20/12/2026"], message.Parametres);
        var (dus, faits) = await PageAsync(admin);
        Assert.Empty(dus);
        Assert.Single(faits);

        _horloge.SetUtcNow(new DateTimeOffset(2027, 2, 25, 8, 0, 0, TimeSpan.Zero));
        await MatinAsync(factory);
        Assert.Equal("assurance le 10/03/2027", _envoi.Modeles[1].Parametres[2]);
    }

    [Fact]
    public async Task Deux_dates_proches_dans_un_seul_message()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await ReceptionAsync(admin, "2026-12-14", "2026-12-10");
        await MatinAsync(factory);
        Assert.Equal("assurance le 10/12/2026 et contrôle technique le 14/12/2026", Assert.Single(_envoi.Modeles).Parametres[2]);
    }

    [Fact]
    public async Task Dates_gardees_reprises_et_verifiees()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        Assert.Equal(HttpStatusCode.BadRequest, (await ReceptionAsync(admin, "2026-11-30", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ReceptionAsync(admin, null, "2036-12-01")).StatusCode);
        await ReceptionAsync(admin, "2027-05-01", null);
        await ReceptionAsync(admin, null, "2027-06-01"); // la première date reste

        var connus = await admin.GetFromJsonAsync<JsonElement>(
            $"/api/gerant/passages/papiers?telephone={Uri.EscapeDataString(_telephone)}&immatriculation={Uri.EscapeDataString(_plaque.ToLowerInvariant())}");
        Assert.Equal(("2027-05-01", "2027-06-01"), (connus.GetProperty("controleTechniqueLe").GetString(), connus.GetProperty("assuranceLe").GetString()));
    }

    [Fact]
    public async Task Stop_arrete_les_rappels_jusqu_a_une_nouvelle_date()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await ReceptionAsync(admin, "2026-12-10", null);
        using (var portee = factory.Services.CreateScope())
            await portee.ServiceProvider.GetRequiredService<ReceptionWhatsApp>()
                .EnregistrerAsync(_telephone, null, $"wamid.{Guid.NewGuid():N}", "Stop", _horloge.GetUtcNow(), CancellationToken.None);
        await ReceptionAsync(admin, "2026-12-10", null); // même date reprise : pas un nouvel accord
        await MatinAsync(factory);
        Assert.Empty(_envoi.Modeles);
        Assert.Empty(_envoi.Envoyes);

        await ReceptionAsync(admin, "2026-12-11", null);
        await MatinAsync(factory);
        Assert.Contains("11/12/2026", Assert.Single(_envoi.Envoyes).Texte); // il vient d'écrire : texte libre
    }

    [Fact]
    public async Task Voiture_vendue_l_ancien_proprietaire_n_est_plus_prevenu()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await ReceptionAsync(admin, "2026-12-10", null);
        _horloge.Advance(TimeSpan.FromHours(1));
        await ReceptionAsync(admin, null, null, ApiFactory.NumeroAuHasard());
        await MatinAsync(factory);
        Assert.Empty(_envoi.Modeles);
    }

    [Fact]
    public async Task Envoi_rate_reste_a_traiter_et_le_garage_peut_appeler()
    {
        using var factory = Factory(new EnvoiEnPanne());
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await ReceptionAsync(admin, "2026-12-10", null);
        await MatinAsync(factory);

        var du = Assert.Single((await PageAsync(admin)).Dus);
        Assert.StartsWith("échec", du.GetProperty("echec").GetString());
        var url = $"/api/gerant/relances/papiers/{du.GetProperty("vehiculeId").GetGuid()}/classer";
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync(url, new { etat = "Appelee" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(url, new { etat = "Appelee" })).StatusCode);
        Assert.Empty((await PageAsync(admin)).Dus);
    }

    [Fact]
    public async Task L_admin_coupe_l_envoi_et_change_le_delai_puis_envoie_a_la_main_une_seule_fois()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        await ReceptionAsync(admin, "2026-12-25", null);
        object Corps(int jours) => new { automatiques = false, joursAvant = 14, papiersAutomatiques = false, papiersJoursAvant = jours };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/relances", Corps(0))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync("/api/admin/relances", Corps(30))).StatusCode);
        await MatinAsync(factory);
        Assert.Empty(_envoi.Modeles);

        var id = Assert.Single((await PageAsync(admin)).Dus).GetProperty("vehiculeId").GetGuid();
        var reponses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => admin.PostAsJsonAsync($"/api/gerant/relances/papiers/{id}/envoyer", new { })));
        Assert.Single(reponses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(_envoi.Modeles);
    }
}
