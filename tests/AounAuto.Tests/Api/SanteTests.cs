using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AounAuto.Tests.Api;

public class SanteTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private sealed record Sante(string Statut);

    [Fact]
    public async Task Sante_repond_ok()
    {
        var client = factory.CreateClient();

        var reponse = await client.GetAsync("/sante");

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<Sante>();
        Assert.Equal("ok", corps!.Statut);
    }
}
