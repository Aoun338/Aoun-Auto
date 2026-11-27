using AounAuto.Domain.Atelier;
using AounAuto.Domain.Messagerie;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Infrastructure;

[Collection("Base")]
public class AtelierDonneesTests(BaseDeTestFixture baseDeTest)
{
    [Fact]
    public async Task Immatriculation_unique_par_client()
    {
        await using var db = baseDeTest.CreerContexte();
        var client = new Client { Telephone = $"+2169{Random.Shared.Next(1000000, 9999999)}", CreeLe = DateTimeOffset.UtcNow };
        db.Clients.Add(client);
        db.Vehicules.Add(new Vehicule { Client = client, Immatriculation = "123 TU 4567" });
        db.Vehicules.Add(new Vehicule { Client = client, Immatriculation = "123 TU 4567" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public void Etapes_en_francais()
    {
        Assert.Equal("prête", EtapesFrancais.Nom(EtapePassage.Prete));
        Assert.Equal("en cours", EtapesFrancais.Nom(EtapePassage.EnCours));
    }
}
