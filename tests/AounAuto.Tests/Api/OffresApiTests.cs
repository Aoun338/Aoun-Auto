using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Api;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Offres;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AounAuto.Tests.Api.ApiFactory;
using static AounAuto.Tests.Api.AvantagesAtelierApiTests;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class OffresApiTests(BaseDeTestFixture baseDeTest)
{
    private readonly EnvoiFactice _envoi = new();

    private ApiFactory Factory() => new(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };

    private static object NouvelleCampagne(string nom = "Aïd API") => new
    {
        nom, description = "−15 % sur tout", declencheur = "Campagne", cadeau = "Remise", pourcentage = 15m, quantite = 1,
        debutLe = DateTimeOffset.UtcNow.AddDays(-1), finLe = DateTimeOffset.UtcNow.AddDays(5),
    };

    private static async Task<int> CreerAsync(HttpClient admin, object offre)
    {
        var reponse = await admin.PostAsJsonAsync("/api/gerant/offres", offre);
        Assert.Equal(HttpStatusCode.Created, reponse.StatusCode);
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<Client> ClientAsync(bool accepte)
    {
        var client = new Client { Telephone = NumeroAuHasard(), Nom = "Nour", CreeLe = DateTimeOffset.UtcNow, AccepteOffres = accepte };
        await using var db = baseDeTest.CreerContexte();
        db.Clients.Add(client);
        await db.SaveChangesAsync();
        return client;
    }

    [Fact]
    public async Task Comptoir_et_client_refuses_sur_offres()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        await CreerComptoirAsync(admin, tel);
        var comptoir = await factory.ClientConnecteAsync(tel);
        var client = await factory.ClientConnecteAsync(NumeroAuHasard());

        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/gerant/offres")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/gerant/offres")).StatusCode);
    }

    [Fact]
    public async Task Creer_et_activer_une_campagne()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest);
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);

        var id = await CreerAsync(admin, NouvelleCampagne());
        var liste = (await admin.GetFromJsonAsync<List<JsonElement>>("/api/gerant/offres"))!;
        Assert.Equal("Brouillon", liste.Single(o => o.GetProperty("id").GetInt32() == id).GetProperty("etat").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/gerant/offres/{id}/etat", new { etat = "Active" })).StatusCode);

        var passage = await VoitureAsync(admin, NumeroAuHasard(), TypePoste.Mecanique, 100m, "Recue");
        Assert.Contains((await admin.GetFromJsonAsync<List<JsonElement>>($"/api/gerant/passages/{passage}/avantages"))!,
            a => a.GetProperty("offreId").GetInt32() == id);
        await using var db = baseDeTest.CreerContexte();
        await db.Offres.Where(o => o.Id == id).ExecuteUpdateAsync(o => o.SetProperty(x => x.Etat, EtatOffre.Terminee));
    }

    [Fact]
    public async Task Validation_des_offres()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/gerant/offres", new
        {
            nom = "Carte", declencheur = "CumulPassages", posteDeclencheur = "Lavage", nombrePassages = 1, cadeau = "PassageOffert",
            posteCadeau = "Lavage", quantite = 1,
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/gerant/offres", new
        {
            nom = "Remise", declencheur = "Campagne", cadeau = "Remise", pourcentage = 150m, quantite = 1,
        })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/gerant/offres", new
        {
            nom = "", declencheur = "Anniversaire", cadeau = "PassageOffert", posteCadeau = "Lavage", quantite = 1,
        })).StatusCode);
        var sansDates = await CreerAsync(admin, new { nom = "Promo sans dates", declencheur = "Campagne", cadeau = "Remise", pourcentage = 10m, quantite = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/gerant/offres/{sansDates}/etat", new { etat = "Active" })).StatusCode);
    }

    [Fact]
    public async Task Offre_utilisee_type_verrouille()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Campagne());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var id = offres.Offres[0].Id;
        var passage = await VoitureAsync(admin, NumeroAuHasard(), TypePoste.Lavage, 40m, "Recue");
        (await admin.PostAsJsonAsync($"/api/gerant/passages/{passage}/avantage", new { reference = $"offre:{id}" })).EnsureSuccessStatusCode();

        var changement = await admin.PutAsJsonAsync($"/api/gerant/offres/{id}", new
        {
            nom = "Aïd test", declencheur = "Campagne", cadeau = "Remise", pourcentage = 50m, quantite = 1,
            debutLe = offres.Offres[0].DebutLe, finLe = offres.Offres[0].FinLe,
        });
        Assert.Equal(HttpStatusCode.Conflict, changement.StatusCode);

        var renomme = await admin.PutAsJsonAsync($"/api/gerant/offres/{id}", new
        {
            nom = "Aïd 2027", declencheur = "Campagne", cadeau = "Remise", pourcentage = 15m, quantite = 1,
            debutLe = offres.Offres[0].DebutLe, finLe = offres.Offres[0].FinLe,
        });
        Assert.Equal(HttpStatusCode.NoContent, renomme.StatusCode);
        var liste = (await admin.GetFromJsonAsync<List<JsonElement>>("/api/gerant/offres"))!.Single(o => o.GetProperty("id").GetInt32() == id);
        Assert.True(liste.GetProperty("utilisee").GetBoolean());
        Assert.Equal(1, liste.GetProperty("bonsUtilises").GetInt32());
    }

    [Fact]
    public async Task Apercu_compte_seulement_les_accords()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Campagne());
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        await using (var db = baseDeTest.CreerContexte())
            await db.Clients.ExecuteUpdateAsync(c => c.SetProperty(x => x.AccepteOffres, false));
        await ClientAsync(accepte: true);
        await ClientAsync(accepte: true);
        await ClientAsync(accepte: false);

        var apercu = await admin.GetFromJsonAsync<JsonElement>($"/api/gerant/offres/{offres.Offres[0].Id}/envoi");

        Assert.Equal(2, apercu.GetProperty("destinataires").GetInt32());
        Assert.Equal(0.045m, apercu.GetProperty("coutEstimeUsd").GetDecimal());
    }

    [Fact]
    public async Task Envoi_une_fois_par_client()
    {
        // Fin à minuit (heure de Tunis), exclue : le message annonce la veille comme dernier jour.
        var dernierJour = AounAuto.Domain.RendezVous.HeureTunisie.Jour(DateTimeOffset.UtcNow).AddDays(10);
        var aid = Campagne();
        aid.FinLe = AounAuto.Domain.RendezVous.HeureTunisie.DebutJourUtc(dernierJour.AddDays(1));
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, aid);
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        await using (var db = baseDeTest.CreerContexte())
            await db.Clients.ExecuteUpdateAsync(c => c.SetProperty(x => x.AccepteOffres, false));
        var oui = await ClientAsync(accepte: true);
        var non = await ClientAsync(accepte: false);
        var brouillon = await CreerAsync(admin, NouvelleCampagne("Pas active"));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync($"/api/gerant/offres/{brouillon}/envoi", null)).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var envoi = scope.ServiceProvider.GetRequiredService<EnvoiPromo>();
            await envoi.ExecuterAsync(offres.Offres[0].Id, CancellationToken.None);
            await envoi.ExecuterAsync(offres.Offres[0].Id, CancellationToken.None);
        }

        var (_, modele, parametres) = Assert.Single(_envoi.Modeles, m => m.Telephone == oui.Telephone);
        Assert.Equal("offre_promo", modele);
        Assert.Equal("Nour", parametres[0]);
        Assert.Equal(dernierJour.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture), parametres[3]);
        Assert.DoesNotContain(_envoi.Modeles, m => m.Telephone == non.Telephone);
        Assert.Equal(0, (await admin.GetFromJsonAsync<JsonElement>($"/api/gerant/offres/{offres.Offres[0].Id}/envoi"))
            .GetProperty("destinataires").GetInt32());
    }

    [Fact]
    public async Task Stop_desinscrit()
    {
        using var factory = Factory();
        var client = await ClientAsync(accepte: true);

        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ReceptionWhatsApp>()
                .EnregistrerAsync(client.Telephone, null, $"wamid.{Guid.NewGuid():N}", " Stop ", DateTimeOffset.UtcNow, CancellationToken.None);

        await using var db = baseDeTest.CreerContexte();
        Assert.False((await db.Clients.SingleAsync(c => c.Id == client.Id)).AccepteOffres);
    }

    [Fact]
    public async Task Admin_corrige_date_naissance()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(TelephoneGerant);
        var tel = NumeroAuHasard();
        var client = await factory.ClientConnecteAsync(tel);
        (await client.PutAsJsonAsync("/api/client/profil", new { dateNaissance = "1990-05-17", accepteOffres = false })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/gerant/clients/{Uri.EscapeDataString(tel)}/date-naissance",
            new { dateNaissance = "1991-05-17" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/gerant/clients/{Uri.EscapeDataString(tel)}/date-naissance",
            new { dateNaissance = "1991-05-17" })).StatusCode);

        Assert.Equal("1991-05-17", (await client.GetFromJsonAsync<JsonElement>("/api/client/profil")).GetProperty("dateNaissance").GetString());
    }
}
