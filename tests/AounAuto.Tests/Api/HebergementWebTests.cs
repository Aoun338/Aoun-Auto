using System.Net;
using System.Text.RegularExpressions;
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
        Assert.Contains("blazor.webassembly.js", await reponse.Content.ReadAsStringAsync());
    }

    /// <summary>Un nom de fichier provisoire (#[.{fingerprint}]) n'est pas remplacé à la publication : l'appli resterait sur « chargement… ».</summary>
    [Fact]
    public async Task Scripts_de_la_page_existent()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = factory.CreateClient();

        var page = await client.GetStringAsync("/");

        Assert.DoesNotContain("#[.{", page);
        var scripts = Regex.Matches(page, "<script src=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Contains("_framework/blazor.webassembly.js", scripts);
        foreach (var script in scripts)
        {
            var reponse = await client.GetAsync("/" + script);
            Assert.True(reponse.IsSuccessStatusCode, $"{script} : {(int)reponse.StatusCode}");
            Assert.Contains("javascript", reponse.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task Manifeste_pwa_disponible()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await factory.CreateClient().GetAsync("/api/garage/manifeste-gestion");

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
