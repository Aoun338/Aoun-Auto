using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class CatalogueApiTests(BaseDeTestFixture baseDeTest)
{
    private HttpClient Client() => new ApiFactory(baseDeTest).CreateClient();

    [Fact]
    public async Task Services_actifs_tries()
    {
        var services = await Client().GetFromJsonAsync<JsonElement[]>("/api/catalogue/services");

        Assert.Equal(11, services!.Length);
        Assert.Equal("Lavage simple extérieur", services[0].GetProperty("nom").GetString());
        Assert.Equal(20.000m, services[0].GetProperty("prixTtc").GetDecimal());
        Assert.Equal("Lavage", services[0].GetProperty("categorie").GetString());
    }

    [Fact]
    public async Task Service_desactive_absent()
    {
        await using var db = baseDeTest.CreerContexte();
        await db.Services.Where(s => s.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(x => x.Actif, false));
        try
        {
            var services = await Client().GetFromJsonAsync<JsonElement[]>("/api/catalogue/services");

            Assert.Equal(10, services!.Length);
            Assert.DoesNotContain(services, s => s.GetProperty("id").GetInt32() == 1);
        }
        finally
        {
            await db.Services.Where(s => s.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(x => x.Actif, true));
        }
    }

    [Fact]
    public async Task Sur_devis_renvoie_null_pas_zero()
    {
        var services = await Client().GetFromJsonAsync<JsonElement[]>("/api/catalogue/services");

        var autres = services!.Single(s => s.GetProperty("nom").GetString() == "Autres travaux");
        Assert.Equal(JsonValueKind.Null, autres.GetProperty("prixTtc").ValueKind);
        Assert.True(autres.GetProperty("surDevis").GetBoolean());
    }

    [Fact]
    public async Task Options_supplement_suv_en_pourcentage()
    {
        var options = await Client().GetFromJsonAsync<JsonElement[]>("/api/catalogue/options");

        var suv = options!.Single(o => o.GetProperty("nom").GetString() == "Supplément SUV / 4x4");
        Assert.Equal(JsonValueKind.Null, suv.GetProperty("prixFixe").ValueKind);
        Assert.Equal(20m, suv.GetProperty("pourcentageSupplement").GetDecimal());
    }
}
