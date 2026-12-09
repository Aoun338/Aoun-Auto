using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using static AounAuto.Tests.Api.ApiFactory;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class AuthApiTests(BaseDeTestFixture baseDeTest)
{
    private static Task<HttpResponseMessage> DemanderCode(HttpClient client, string telephone) =>
        client.PostAsJsonAsync("/api/auth/code", new { telephone });

    private static Task<HttpResponseMessage> Connexion(HttpClient client, string telephone, string? code) =>
        client.PostAsJsonAsync("/api/auth/connexion", new { telephone, code });

    private static async Task<string> CodeRecu(HttpClient client, string telephone) =>
        (await (await DemanderCode(client, telephone)).Content.ReadFromJsonAsync<ReponseCode>())!.CodeSimulation!;

    [Fact]
    public async Task Gerant_recoit_code_puis_jeton()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = factory.CreateClient();

        var code = await CodeRecu(client, "99 000 001");
        Assert.Matches("^[0-9]{6}$", code);

        var reponse = await Connexion(client, "99 000 001", code);
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var connexion = await reponse.Content.ReadFromJsonAsync<ReponseConnexion>();
        Assert.False(string.IsNullOrEmpty(connexion!.Jeton));
        Assert.Equal(["gerant"], connexion.Roles);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", connexion.Jeton);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/moi")).StatusCode);
    }

    [Fact]
    public async Task Code_utilisable_une_seule_fois()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = factory.CreateClient();
        var code = await CodeRecu(client, TelephoneGerant);

        Assert.Equal(HttpStatusCode.OK, (await Connexion(client, TelephoneGerant, code)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Connexion(client, TelephoneGerant, code)).StatusCode);
    }

    [Fact]
    public async Task Code_expire_apres_5_minutes()
    {
        var horloge = new FakeTimeProvider(DateTimeOffset.UtcNow);
        using var factory = new ApiFactory(baseDeTest, horloge);
        var client = factory.CreateClient();
        var code = await CodeRecu(client, TelephoneGerant);

        horloge.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));

        Assert.Equal(HttpStatusCode.Unauthorized, (await Connexion(client, TelephoneGerant, code)).StatusCode);
    }

    [Fact]
    public async Task Cinq_essais_faux_invalident_le_code()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = factory.CreateClient();
        var code = await CodeRecu(client, TelephoneGerant);
        var faux = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Connexion(client, TelephoneGerant, faux)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Connexion(client, TelephoneGerant, code)).StatusCode);
    }

    [Fact]
    public async Task Essais_en_parallele_ne_depassent_pas_cinq()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = factory.CreateClient();
        var code = await CodeRecu(client, TelephoneGerant);
        var faux = code == "000000" ? "111111" : "000000";

        await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => Connexion(client, TelephoneGerant, faux)));

        await using var db = baseDeTest.CreerContexte();
        var dernier = await db.CodesConnexion.Where(c => c.Telephone == TelephoneGerant)
            .OrderByDescending(c => c.ExpireLe).FirstAsync();
        Assert.True(dernier.Essais <= 5, $"{dernier.Essais} essais enregistrés");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Connexion(client, TelephoneGerant, code)).StatusCode);
    }

    [Fact]
    public async Task Numero_inconnu_meme_reponse_sans_code()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = factory.CreateClient();

        var reponse = await DemanderCode(client, "+21699999999");

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Null((await reponse.Content.ReadFromJsonAsync<ReponseCode>())!.CodeSimulation);
        await using var db = baseDeTest.CreerContexte();
        Assert.False(await db.CodesConnexion.AnyAsync(c => c.Telephone == "+21699999999"));
    }

    [Fact]
    public async Task Numero_invalide_400()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await DemanderCode(factory.CreateClient(), "1234");

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Quatrieme_demande_en_10_minutes_refusee()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await DemanderCode(client, "+21699000002")).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await DemanderCode(client, "+21699000002")).StatusCode);
    }

    [Fact]
    public async Task Hors_simulation_le_code_part_sur_WhatsApp_et_pas_dans_la_reponse()
    {
        var envoi = new EnvoiFactice();
        using var factory = new ApiFactory(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(envoi) };
        var client = factory.WithWebHostBuilder(b => b.UseSetting("Connexion:Simulation", "false")).CreateClient();

        var reponse = await (await DemanderCode(client, TelephoneGerant)).Content.ReadFromJsonAsync<ReponseCode>();
        Assert.Null(reponse!.CodeSimulation);
        var (telephone, modele, code) = Assert.Single(envoi.Codes);
        Assert.Equal(TelephoneGerant, telephone);
        Assert.Equal("code_connexion", modele);
        Assert.Equal(HttpStatusCode.OK, (await Connexion(client, TelephoneGerant, code)).StatusCode);

        // Numéro inconnu : rien n'est envoyé, et la réponse est la même.
        var inconnu = await (await DemanderCode(client, "+21699000077")).Content.ReadFromJsonAsync<ReponseCode>();
        Assert.Equal(reponse.Message, inconnu!.Message);
        Assert.Single(envoi.Codes);
    }

    [Fact]
    public async Task Hors_simulation_une_panne_WhatsApp_ne_change_pas_la_reponse()
    {
        using var factory = new ApiFactory(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(new EnvoiEnPanne()) };
        var client = factory.WithWebHostBuilder(b => b.UseSetting("Connexion:Simulation", "false")).CreateClient();

        var reponse = await DemanderCode(client, TelephoneGerant);
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Null((await reponse.Content.ReadFromJsonAsync<ReponseCode>())!.CodeSimulation);
    }
}
