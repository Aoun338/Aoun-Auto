using System.Text.Json;
using AounAuto.Tests.Infrastructure;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class GarageApiTests(BaseDeTestFixture baseDeTest)
{
    [Fact]
    public async Task Garage_horaires_et_fermeture()
    {
        var texte = await new ApiFactory(baseDeTest).CreateClient().GetStringAsync("/api/garage");
        var garage = JsonDocument.Parse(texte).RootElement;

        Assert.Equal("08:00", garage.GetProperty("ouverture").GetString());
        Assert.Equal("18:00", garage.GetProperty("fermeture").GetString());
        Assert.Equal(["Dimanche"], garage.GetProperty("joursFermeture").EnumerateArray().Select(j => j.GetString()!).ToArray());
        Assert.DoesNotContain("tauxTva", texte, StringComparison.OrdinalIgnoreCase);
    }
}
