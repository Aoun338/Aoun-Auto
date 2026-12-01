using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class RendezVousApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private readonly EnvoiFactice _envoi = new();

    public async Task InitializeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.RendezVous.ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => InitializeAsync();

    private ApiFactory Factory() => new(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };

    private async Task<Guid> Demande()
    {
        await using var db = baseDeTest.CreerContexte();
        var maintenant = DateTimeOffset.UtcNow;
        var debut = maintenant.AddDays(2);
        var client = new Client { Telephone = $"+2169{Random.Shared.Next(1000000, 9999999)}", Nom = "Amira", CreeLe = maintenant };
        db.Conversations.Add(new Conversation { Client = client, DernierMessageLe = maintenant, DernierMessageClientLe = maintenant });
        var rdv = new DemandeRdv { Client = client, ServiceId = 2, Debut = debut, Fin = debut.AddHours(1), CreeLe = maintenant };
        db.RendezVous.Add(rdv);
        await db.SaveChangesAsync();
        return rdv.Id;
    }

    private async Task<StatutRdv> Statut(Guid id)
    {
        await using var db = baseDeTest.CreerContexte();
        return (await db.RendezVous.AsNoTracking().SingleAsync(r => r.Id == id)).Statut;
    }

    private static string Bouton(string de, string charge) => JsonSerializer.Serialize(new
    {
        entry = new[]
        {
            new
            {
                changes = new[]
                {
                    new
                    {
                        value = new
                        {
                            messages = new[]
                            {
                                new
                                {
                                    from = de,
                                    id = $"wamid.{Guid.NewGuid():N}",
                                    timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(),
                                    type = "button",
                                    button = new { payload = charge, text = "Valider" },
                                },
                            },
                        },
                    },
                },
            },
        },
    });

    private static async Task<HttpClient> ClientGerant(ApiFactory factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await ApiFactory.ConnecterAsync(client, ApiFactory.TelephoneGerant));
        return client;
    }

    [Theory]
    [InlineData("rdv:valider:", StatutRdv.Valide)]
    [InlineData("rdv:refuser:", StatutRdv.ARappeler)]
    public async Task Bouton_du_gerant_decide_et_previent(string prefixe, StatutRdv attendu)
    {
        var id = await Demande();
        using var factory = Factory();

        var reponse = await WebhookApiTests.PosterAsync(factory.CreateClient(),
            Bouton(ApiFactory.TelephoneGerant.TrimStart('+'), prefixe + id));

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal(attendu, await Statut(id));
        Assert.Equal(2, _envoi.Envoyes.Count); // le client, puis l'accusé au gérant
        Assert.Equal(ApiFactory.TelephoneGerant, _envoi.Envoyes[1].Telephone);
    }

    [Fact]
    public async Task Bouton_d_un_autre_numero_ignore()
    {
        var id = await Demande();
        using var factory = Factory();

        await WebhookApiTests.PosterAsync(factory.CreateClient(), Bouton("21698123456", "rdv:valider:" + id));

        Assert.Equal(StatutRdv.EnAttente, await Statut(id));
        Assert.Empty(_envoi.Envoyes);
    }

    [Fact]
    public async Task Liste_puis_validation_dans_l_appli_puis_conflit()
    {
        var id = await Demande();
        using var factory = Factory();
        var client = await ClientGerant(factory);

        var liste = await client.GetFromJsonAsync<JsonElement[]>("/api/gerant/rdv");
        Assert.Equal("EnAttente", liste!.Single(r => r.GetProperty("id").GetGuid() == id).GetProperty("statut").GetString());

        var validation = await client.PostAsync($"/api/gerant/rdv/{id}/valider", null);
        Assert.Equal(HttpStatusCode.OK, validation.StatusCode);
        Assert.Equal("texte", (await validation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("envoiWhatsApp").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/gerant/rdv/{id}/refuser", null)).StatusCode);
        Assert.Equal(StatutRdv.Valide, await Statut(id));
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/gerant/rdv/{Guid.NewGuid()}/valider", null)).StatusCode);
    }

    [Fact]
    public async Task Sans_jeton_401()
    {
        using var factory = Factory();

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/gerant/rdv")).StatusCode);
    }
}
