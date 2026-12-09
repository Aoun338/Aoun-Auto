using System.Net;
using System.Net.Http.Json;
using AounAuto.Tests.Infrastructure;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class SanteTests(BaseDeTestFixture baseDeTest)
{
    private sealed record Sante(string Statut);

    [Fact]
    public async Task Sante_repond_ok()
    {
        var client = new ApiFactory(baseDeTest).CreateClient();

        var reponse = await client.GetAsync("/sante");

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var corps = await reponse.Content.ReadFromJsonAsync<Sante>();
        Assert.Equal("ok", corps!.Statut);
    }
}
