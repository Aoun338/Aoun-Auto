using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Avis;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Avis;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class AvisApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private const string LienGoogle = "https://g.page/r/test/review";
    private static readonly DateOnly Jour = new(2028, 3, 15);
    private readonly EnvoiFactice _envoi = new();

    public Task InitializeAsync() => Task.CompletedTask;

    /// <summary>La base est partagée : un avis bas laissé là deviendrait une décision dans les tests de la page du matin.</summary>
    public async Task DisposeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.DemandesAvis.ExecuteDeleteAsync();
    }

    /// <summary>API à 10 h (Tunis) le jour donné ; sans horloge factice quand il faut se connecter.</summary>
    private WebApplicationFactory<Program> Factory(DateOnly? jour = null, string? origine = "https://client.test/") =>
        new ApiFactory(baseDeTest, jour is { } j ? new FakeTimeProvider(new DateTimeOffset(j.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero)) : null)
        {
            Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi),
        }.WithWebHostBuilder(b => b.UseSetting("SiteClient:Origine", origine));

    private async Task ReglerAsync(bool actif = true, int jours = 30)
    {
        await using var db = baseDeTest.CreerContexte();
        await db.ReglagesAvis.ExecuteUpdateAsync(r => r.SetProperty(x => x.Actif, actif).SetProperty(x => x.LienGoogle, LienGoogle)
            .SetProperty(x => x.JoursEntreDemandes, jours).SetProperty(x => x.NoteAlerte, 3));
    }

    private async Task<Client> ClientAsync(bool refuse = false)
    {
        var client = new Client { Telephone = ApiFactory.NumeroAuHasard(), Nom = "Rim", CreeLe = DateTimeOffset.UtcNow, RefuseDemandesAvis = refuse };
        await using var db = baseDeTest.CreerContexte();
        db.Clients.Add(client);
        await db.SaveChangesAsync();
        return client;
    }

    private async Task<Guid> VisiteAsync(Client client, DateTimeOffset payeeLe, EtapePassage etape = EtapePassage.Payee)
    {
        await using var db = baseDeTest.CreerContexte();
        var passage = new Passage
        {
            ClientId = client.Id, Travaux = "Lavage", Etape = etape, MontantTtc = 20, RecueLe = payeeLe.AddHours(-2), FinPrevueLe = payeeLe,
            PayeeLe = etape == EtapePassage.Payee ? payeeLe : null,
            Vehicule = new Vehicule { ClientId = client.Id, Immatriculation = $"{Random.Shared.Next(100, 999)} TU {Random.Shared.Next(1000, 9999)}", Modele = "Golf 8" },
        };
        db.Passages.Add(passage);
        await db.SaveChangesAsync();
        return passage.Id;
    }

    /// <summary>Demande déjà envoyée, prête à recevoir une réponse.</summary>
    private async Task<DemandeAvis> DemandeAsync(DateTimeOffset? le = null)
    {
        var client = await ClientAsync();
        var quand = le ?? DateTimeOffset.UtcNow;
        var demande = new DemandeAvis
        {
            ClientId = client.Id, PassageId = await VisiteAsync(client, quand.AddDays(-1)), Jeton = DemandeAvis.NouveauJeton(), DemandeLe = quand, Resultat = "modele",
        };
        await using var db = baseDeTest.CreerContexte();
        db.DemandesAvis.Add(demande);
        await db.SaveChangesAsync();
        return demande;
    }

    private static DateTimeOffset A(DateOnly jour, int heureUtc) => new(jour.ToDateTime(new TimeOnly(heureUtc, 0)), TimeSpan.Zero);

    private static async Task ExecuterAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ServiceAvis>().DemanderAsync(CancellationToken.None);
    }

    private IEnumerable<IReadOnlyList<string>> Demandes(Client client) =>
        _envoi.Modeles.Where(m => m.Telephone == client.Telephone && m.Modele == "demande_avis").Select(m => m.Parametres);

    [Fact]
    public async Task Lendemain_une_seule_demande_avec_le_lien()
    {
        await ReglerAsync();
        await using var factory = Factory(Jour);
        var client = await ClientAsync();
        await VisiteAsync(client, A(Jour.AddDays(-1), 9));
        var derniere = await VisiteAsync(client, A(Jour.AddDays(-1), 16));

        await ExecuterAsync(factory);
        await ExecuterAsync(factory);

        var parametres = Assert.Single(Demandes(client));
        await using var db = baseDeTest.CreerContexte();
        var demande = await db.DemandesAvis.SingleAsync(d => d.ClientId == client.Id);
        Assert.Equal(derniere, demande.PassageId);
        Assert.Equal("Rim", parametres[0]);
        Assert.Equal("14/03", parametres[1]);
        Assert.Equal($"https://client.test/avis/{demande.Jeton}", parametres[3]);
    }

    [Fact]
    public async Task Pas_de_demande_sans_raison()
    {
        await ReglerAsync();
        await using var factory = Factory(Jour);
        var stop = await ClientAsync(refuse: true);
        await VisiteAsync(stop, A(Jour.AddDays(-1), 9));
        var aujourdhui = await ClientAsync();
        await VisiteAsync(aujourdhui, A(Jour, 8));
        var ancien = await ClientAsync();
        await VisiteAsync(ancien, A(Jour.AddDays(-5), 9));
        var prete = await ClientAsync();
        await VisiteAsync(prete, A(Jour.AddDays(-1), 9), EtapePassage.Prete);

        await ExecuterAsync(factory);

        foreach (var client in new[] { stop, aujourdhui, ancien, prete })
            Assert.Empty(Demandes(client));
    }

    [Fact]
    public async Task Client_fidele_pas_sollicite_a_chaque_visite()
    {
        await ReglerAsync();
        var client = await ClientAsync();
        foreach (var decalage in new[] { 0, 7, 40 })
        {
            await using var factory = Factory(Jour.AddDays(decalage));
            await VisiteAsync(client, A(Jour.AddDays(decalage - 1), 9));
            await ExecuterAsync(factory);
        }
        Assert.Equal(2, Demandes(client).Count()); // la visite de la semaine suivante ne compte pas
    }

    [Theory]
    [InlineData(false, "https://client.test")]
    [InlineData(true, "")]
    public async Task Coupe_ou_sans_adresse_rien_ne_part(bool actif, string origine)
    {
        await ReglerAsync(actif);
        await using var factory = Factory(Jour, origine);
        var client = await ClientAsync();
        await VisiteAsync(client, A(Jour.AddDays(-1), 9));

        await ExecuterAsync(factory);

        Assert.Empty(Demandes(client));
        await using var db = baseDeTest.CreerContexte();
        Assert.False(await db.DemandesAvis.AnyAsync(d => d.ClientId == client.Id));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    public async Task Lien_google_pour_toutes_les_notes_et_alerte_si_basse(int note, bool alerte)
    {
        await ReglerAsync();
        await using var factory = Factory();
        var http = factory.CreateClient();
        var demande = await DemandeAsync();

        var avant = await http.GetFromJsonAsync<JsonElement>($"/api/avis/{demande.Jeton}");
        Assert.Equal(JsonValueKind.Null, avant.GetProperty("lienGoogle").ValueKind);
        for (var i = 0; i < 2; i++) // un double envoi ne prévient qu'une fois
        {
            var reponse = await http.PutAsJsonAsync($"/api/avis/{demande.Jeton}", new { note, commentaire = "Jantes\nà revoir" });
            reponse.EnsureSuccessStatusCode();
            Assert.Equal(LienGoogle, (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lienGoogle").GetString());
        }

        var alertes = _envoi.Modeles.Where(m => m.Modele == "alerte_avis_client").ToList();
        Assert.Equal(alerte ? 1 : 0, alertes.Count);
        if (alerte)
            Assert.Equal((ApiFactory.TelephoneGerant, note.ToString()), (alertes[0].Telephone, alertes[0].Parametres[1]));
    }

    [Fact]
    public async Task Lien_inconnu_expire_ou_note_invalide()
    {
        await using var factory = Factory();
        var http = factory.CreateClient();
        var ouverte = await DemandeAsync();
        var expiree = await DemandeAsync(DateTimeOffset.UtcNow.AddDays(-31));

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/api/avis/inconnu")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.PutAsJsonAsync("/api/avis/inconnu", new { note = 5 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync($"/api/avis/{ouverte.Jeton}", new { note = 6 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await http.PutAsJsonAsync($"/api/avis/{ouverte.Jeton}", new { note = 5, commentaire = new string('a', 1001) })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await http.PutAsJsonAsync($"/api/avis/{expiree.Jeton}", new { note = 5 })).StatusCode);
    }

    [Fact]
    public async Task Gerant_suit_un_avis_bas_et_le_client_ne_voit_pas_la_note_interne()
    {
        await ReglerAsync();
        await using var factory = Factory();
        var demande = await DemandeAsync();
        var http = factory.CreateClient();
        (await http.PutAsJsonAsync($"/api/avis/{demande.Jeton}", new { note = 2 })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/gerant/avis")).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", await ApiFactory.ConnecterAsync(http, ApiFactory.TelephoneGerant));

        async Task<JsonElement> AvisAsync() => (await http.GetFromJsonAsync<JsonElement>("/api/gerant/avis")).GetProperty("avis").EnumerateArray()
            .Single(a => a.GetProperty("id").GetGuid() == demande.Id);
        async Task<int> CompteurAsync() => (await http.GetFromJsonAsync<JsonElement>("/api/admin/tableau-de-bord"))
            .GetProperty("aValider").GetProperty("avisATraiter").GetInt32();

        Assert.True((await AvisAsync()).GetProperty("aTraiter").GetBoolean());
        var avant = await CompteurAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync($"/api/gerant/avis/{demande.Id}/suivi", new { suivi = " " })).StatusCode);
        (await http.PutAsJsonAsync($"/api/gerant/avis/{demande.Id}/suivi", new { suivi = "Appelé, jantes reprises" })).EnsureSuccessStatusCode();

        Assert.False((await AvisAsync()).GetProperty("aTraiter").GetBoolean());
        Assert.Equal(avant - 1, await CompteurAsync());
        Assert.DoesNotContain("jantes", await http.GetStringAsync($"/api/avis/{demande.Jeton}"));
        Assert.Equal(HttpStatusCode.Conflict, (await http.PutAsJsonAsync($"/api/avis/{demande.Jeton}", new { note = 5 })).StatusCode);
    }

    [Fact]
    public async Task Reglages_reserves_a_l_admin_et_lien_google_verifie()
    {
        await using var factory = Factory();
        var http = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/admin/avis/reglages")).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", await ApiFactory.ConnecterAsync(http, ApiFactory.TelephoneGerant));

        Task<HttpResponseMessage> Regler(string? lien, int jours = 30) =>
            http.PutAsJsonAsync("/api/admin/avis/reglages", new { actif = true, lienGoogle = lien, joursEntreDemandes = jours, noteAlerte = 3 });

        Assert.Equal(HttpStatusCode.BadRequest, (await Regler("https://exemple.com/avis")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Regler("https://faux-google.com/avis")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Regler(LienGoogle, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Regler("https://search.google.com/local/writereview?placeid=abc")).StatusCode);
    }

    [Theory]
    [InlineData("STOP", true)]
    [InlineData("stop offres", false)]
    public async Task Stop_arrete_les_demandes(string texte, bool refuse)
    {
        await using var factory = Factory();
        var client = await ClientAsync();
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ReceptionWhatsApp>()
                .EnregistrerAsync(client.Telephone, null, $"wamid.{Guid.NewGuid():N}", texte, DateTimeOffset.UtcNow, CancellationToken.None);

        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(refuse, await db.Clients.Where(c => c.Id == client.Id).Select(c => c.RefuseDemandesAvis).SingleAsync());
    }
}
