using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Api;

/// <summary>Nom, couleurs et images du garage. La base est partagée : l'identité de départ est remise après chaque test.</summary>
[Collection("Base")]
public sealed class IdentiteApiTests(BaseDeTestFixture baseDeTest) : IAsyncLifetime
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private readonly ApiFactory _api = new(baseDeTest);

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.ImagesGarage.ExecuteDeleteAsync();
        await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.Nom, "Aoun Auto")
            .SetProperty(x => x.CouleurBarre, (string?)null).SetProperty(x => x.CouleurAction, (string?)null));
        await _api.DisposeAsync();
    }

    private Task<HttpClient> AdminAsync() => _api.ClientConnecteAsync(ApiFactory.TelephoneGerant);

    private static Task<HttpResponseMessage> EnvoyerAsync(HttpClient client, string cle, byte[] contenu)
    {
        var fichier = new ByteArrayContent(contenu);
        fichier.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return client.PostAsync($"/api/admin/identite/images/{cle}", new MultipartFormDataContent { { fichier, "image", "image" } });
    }

    private static async Task<JsonElement> IdentiteAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/garage")).GetProperty("identite");

    [Fact]
    public async Task Au_depart_l_identite_est_celle_d_Aoun_Auto()
    {
        var client = _api.CreateClient();
        var identite = await IdentiteAsync(client);
        Assert.True(identite.GetProperty("aounAuto").GetBoolean());
        Assert.Equal(JsonValueKind.Null, identite.GetProperty("couleurs").ValueKind);
        Assert.Empty(identite.GetProperty("images").EnumerateObject());
        Assert.Equal("image/png", (await client.GetAsync("/api/garage/icone")).Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Un_autre_garage_a_son_nom_ses_couleurs_et_ses_initiales()
    {
        var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync("/api/admin/identite",
            new { nom = " Kleen & Shine ", couleurBarre = "#0b3d2e", couleurAction = "#facc15" })).StatusCode);

        var garage = await admin.GetFromJsonAsync<JsonElement>("/api/garage");
        Assert.Equal("Kleen & Shine", garage.GetProperty("nom").GetString());
        var identite = garage.GetProperty("identite");
        Assert.False(identite.GetProperty("aounAuto").GetBoolean());
        Assert.Equal("#0B3D2E", identite.GetProperty("couleurs").GetProperty("barre").GetString());
        Assert.Equal("#0F172A", identite.GetProperty("couleurs").GetProperty("actionTexte").GetString()); // texte foncé sur jaune

        var icone = await admin.GetAsync("/api/garage/icone");
        Assert.Equal("image/svg+xml", icone.Content.Headers.ContentType?.MediaType);
        Assert.Contains(">KS<", await icone.Content.ReadAsStringAsync());
        Assert.Equal("Kleen & Shine", (await admin.GetFromJsonAsync<JsonElement>("/api/garage/manifeste-gestion")).GetProperty("name").GetString());

        var client = await _api.ClientConnecteAsync(ApiFactory.NumeroAuHasard());
        Assert.StartsWith("KS ", (await client.GetFromJsonAsync<JsonElement>("/api/client/carte")).GetProperty("numero").GetString());
    }

    [Theory]
    [InlineData("", null, null)]
    [InlineData("Kleen", "#FDE68A", null)] // barre trop claire
    [InlineData("Kleen", null, "red;}")]
    public async Task Saisie_refusee(string nom, string? couleurBarre, string? couleurAction) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await (await AdminAsync()).PutAsJsonAsync("/api/admin/identite", new { nom, couleurBarre, couleurAction })).StatusCode);

    [Fact]
    public async Task Une_image_se_remplace_puis_se_retire()
    {
        var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.OK, (await EnvoyerAsync(admin, "logo", Png)).StatusCode);
        var public_ = _api.CreateClient();
        var premiere = (await IdentiteAsync(public_)).GetProperty("images").GetProperty("logo").GetString()!;
        Assert.Equal(Png, await public_.GetByteArrayAsync(premiere));

        byte[] autre = [.. Png, 9];
        await EnvoyerAsync(admin, "logo", autre);
        var seconde = (await IdentiteAsync(public_)).GetProperty("images").GetProperty("logo").GetString()!;
        Assert.NotEqual(premiere, seconde); // l'ancienne image gardée par le navigateur ne ressert pas
        Assert.Equal(autre, await public_.GetByteArrayAsync(seconde));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync("/api/admin/identite/images/logo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await public_.GetAsync(seconde)).StatusCode);
    }

    [Fact]
    public async Task Seulement_une_image_seulement_par_l_admin()
    {
        var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await EnvoyerAsync(admin, "logo", "<svg onload='x'/>"u8.ToArray())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EnvoyerAsync(admin, "inconnu", Png)).StatusCode);
        var client = await _api.ClientConnecteAsync(ApiFactory.NumeroAuHasard());
        Assert.Equal(HttpStatusCode.Forbidden, (await EnvoyerAsync(client, "logo", Png)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/admin/identite", new { nom = "X" })).StatusCode);
    }
}
