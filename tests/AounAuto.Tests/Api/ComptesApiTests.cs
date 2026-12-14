using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class ComptesApiTests(BaseDeTestFixture baseDeTest)
{
    private ApiFactory Factory() => new(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiFactice()) };

    [Fact]
    public async Task Admin_cree_un_comptoir_qui_se_connecte()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();

        await ApiFactory.CreerComptoirAsync(admin, numero, "Amine");

        var client = factory.CreateClient();
        var code = await (await client.PostAsJsonAsync("/api/auth/code", new { telephone = numero }))
            .Content.ReadFromJsonAsync<ApiFactory.ReponseCode>();
        var connexion = await (await client.PostAsJsonAsync("/api/auth/connexion", new { telephone = numero, code = code!.CodeSimulation }))
            .Content.ReadFromJsonAsync<ApiFactory.ReponseConnexion>();
        Assert.Equal(["employe"], connexion!.Roles);
        Assert.Equal("Amine", connexion.Nom);

        var comptes = await admin.GetFromJsonAsync<JsonElement>("/api/gerant/comptes");
        var compte = comptes.EnumerateArray().Single(c => c.GetProperty("telephone").GetString() == numero);
        Assert.Equal("Comptoir", compte.GetProperty("role").GetString());
        Assert.True(compte.GetProperty("actif").GetBoolean());
    }

    [Fact]
    public async Task Comptoir_voit_l_atelier_mais_pas_le_catalogue()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero);
        var comptoir = await factory.ClientConnecteAsync(numero);

        Assert.Equal(HttpStatusCode.OK, (await comptoir.GetAsync("/api/gerant/passages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/gerant/catalogue/services")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/gerant/comptes")).StatusCode);
    }

    [Fact]
    public async Task Numero_deja_inscrit_409()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);

        var reponse = await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = ApiFactory.TelephoneGerant, nom = "Double" });

        Assert.Equal(HttpStatusCode.Conflict, reponse.StatusCode);
    }

    [Fact]
    public async Task Compte_invalide_400()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = "123", nom = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = ApiFactory.NumeroAuHasard(), nom = " " })).StatusCode);
    }

    [Fact]
    public async Task Compte_desactive_refuse_meme_avec_jeton()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        var id = await ApiFactory.CreerComptoirAsync(admin, numero);
        var comptoir = await factory.ClientConnecteAsync(numero);

        var desactivation = await admin.PutAsJsonAsync($"/api/gerant/comptes/{id}/actif", new { actif = false });

        Assert.Equal(HttpStatusCode.NoContent, desactivation.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/gerant/passages")).StatusCode);
        var code = await (await factory.CreateClient().PostAsJsonAsync("/api/auth/code", new { telephone = numero }))
            .Content.ReadFromJsonAsync<ApiFactory.ReponseCode>();
        Assert.Null(code!.CodeSimulation);

        await admin.PutAsJsonAsync($"/api/gerant/comptes/{id}/actif", new { actif = true });
        Assert.Equal(HttpStatusCode.OK, (await comptoir.GetAsync("/api/gerant/passages")).StatusCode);
    }

    [Fact]
    public async Task Admin_ne_peut_pas_se_desactiver()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var comptes = await admin.GetFromJsonAsync<JsonElement>("/api/gerant/comptes");
        var id = comptes.EnumerateArray().Single(c => c.GetProperty("telephone").GetString() == ApiFactory.TelephoneGerant)
            .GetProperty("id").GetGuid();

        var reponse = await admin.PutAsJsonAsync($"/api/gerant/comptes/{id}/actif", new { actif = false });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Comptoir_ne_peut_pas_annuler_un_paiement()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero);
        var comptoir = await factory.ClientConnecteAsync(numero);
        var creation = await comptoir.PostAsJsonAsync("/api/gerant/passages", new
        {
            telephone = ApiFactory.NumeroAuHasard(), immatriculation = "200 TU 1", travaux = "Lavage", montantTtc = 20m, poste = "Lavage", dureeMinutes = 30,
        });
        var id = (await creation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await comptoir.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });
        await comptoir.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Payee" });

        var reponse = await comptoir.PutAsJsonAsync($"/api/gerant/passages/{id}/etape", new { etape = "Prete" });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Admin_cree_un_gerant()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();

        var creation = await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom = "Sami", role = "gerant" });

        Assert.Equal(HttpStatusCode.Created, creation.StatusCode);
        var client = factory.CreateClient();
        var code = await (await client.PostAsJsonAsync("/api/auth/code", new { telephone = numero }))
            .Content.ReadFromJsonAsync<ApiFactory.ReponseCode>();
        var connexion = await (await client.PostAsJsonAsync("/api/auth/connexion", new { telephone = numero, code = code!.CodeSimulation }))
            .Content.ReadFromJsonAsync<ApiFactory.ReponseConnexion>();
        Assert.Equal(["gerant"], connexion!.Roles);
        var comptes = await admin.GetFromJsonAsync<JsonElement>("/api/gerant/comptes");
        Assert.Equal("Gérant", comptes.EnumerateArray().Single(c => c.GetProperty("telephone").GetString() == numero).GetProperty("role").GetString());
        Assert.Equal("Admin", comptes.EnumerateArray().First().GetProperty("role").GetString());
    }

    [Fact]
    public async Task Role_inconnu_400()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);

        var reponse = await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = ApiFactory.NumeroAuHasard(), nom = "X", role = "admin" });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Gerant_voit_la_journee_mais_pas_les_prix_ni_les_comptes()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        (await admin.PostAsJsonAsync("/api/gerant/comptes", new { telephone = numero, nom = "Sami", role = "gerant" })).EnsureSuccessStatusCode();
        var gerant = await factory.ClientConnecteAsync(numero);

        Assert.Equal(HttpStatusCode.OK, (await gerant.GetAsync("/api/gerant/rdv")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gerant.GetAsync("/api/gerant/conversations")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gerant.GetAsync("/api/gerant/passages")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gerant.GetAsync("/api/caisse/demandes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.GetAsync("/api/gerant/tarifs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.GetAsync("/api/gerant/catalogue/services")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.GetAsync("/api/gerant/reglages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.GetAsync("/api/gerant/comptes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.GetAsync("/api/gerant/offres")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gerant.PostAsync($"/api/gerant/demandes/{Guid.NewGuid()}/accepter", null)).StatusCode);
    }

    [Fact]
    public async Task Comptoir_ne_voit_pas_les_rendez_vous()
    {
        using var factory = Factory();
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var numero = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, numero);
        var comptoir = await factory.ClientConnecteAsync(numero);

        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/gerant/rdv")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/gerant/conversations")).StatusCode);
    }

    [Fact]
    public async Task Proprietaire_ancien_gerant_devient_admin_au_demarrage()
    {
        using var factory = Factory();
        _ = factory.CreateClient(); // démarre l'application
        var numero = ApiFactory.NumeroAuHasard();
        using (var scope = factory.Services.CreateScope())
        {
            var utilisateurs = scope.ServiceProvider.GetRequiredService<UserManager<Utilisateur>>();
            var ancien = new Utilisateur { UserName = numero, PhoneNumber = numero, PhoneNumberConfirmed = true, NomAffiche = "Ancien" };
            Assert.True((await utilisateurs.CreateAsync(ancien)).Succeeded);
            await utilisateurs.AddToRoleAsync(ancien, Roles.Gerant);
        }
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Comptes:TelephoneGerant"] = numero }).Build();

        await InitialisationComptes.InitialiserAsync(factory.Services, configuration);

        using var verif = factory.Services.CreateScope();
        var gestion = verif.ServiceProvider.GetRequiredService<UserManager<Utilisateur>>();
        Assert.Equal([Roles.Admin], await gestion.GetRolesAsync((await gestion.FindByNameAsync(numero))!));
    }
}
