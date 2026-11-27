using System.Net;
using AounAuto.Tests.Infrastructure;

namespace AounAuto.Tests.Api;

/// <summary>L'API sert aussi l'appli PWA du gérant, sans masquer les routes /api.</summary>
[Collection("Base")]
public class HebergementWebTests(BaseDeTestFixture baseDeTest)
{
    [Fact]
    public async Task Accueil_sert_l_appli()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await factory.CreateClient().GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal("text/html", reponse.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Aoun Auto", await reponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Manifeste_pwa_disponible()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await factory.CreateClient().GetAsync("/manifest.webmanifest");

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
    }

    [Fact]
    public async Task Route_de_l_appli_renvoie_la_page()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await factory.CreateClient().GetAsync("/catalogue");

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal("text/html", reponse.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Api_inconnue_reste_404()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await factory.CreateClient().GetAsync("/api/inconnu");

        Assert.Equal(HttpStatusCode.NotFound, reponse.StatusCode);
    }
}
