using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Offres;
using AounAuto.Tests.Infrastructure;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class OffresPubliquesApiTests(BaseDeTestFixture baseDeTest)
{
    private static Offre Campagne(string nom, EtatOffre etat, int debut = -1, int fin = 5, int? maxClients = null) => new()
    {
        Nom = nom, Etat = etat, Declencheur = TypeDeclencheur.Campagne, Cadeau = TypeCadeau.Remise, Pourcentage = 15m, MaxClients = maxClients,
        DebutLe = DateTimeOffset.UtcNow.AddDays(debut), FinLe = DateTimeOffset.UtcNow.AddDays(fin), CreeLe = DateTimeOffset.UtcNow,
    };

    [Fact]
    public async Task Visiteur_voit_seulement_les_offres_actives_en_cours_avec_des_places()
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        var visible = Campagne($"{id} visible", EtatOffre.Active);
        var complete = Campagne($"{id} complète", EtatOffre.Active, maxClients: 1);
        Offre[] offres =
        [
            visible, complete, Campagne($"{id} brouillon", EtatOffre.Brouillon), Campagne($"{id} pause", EtatOffre.EnPause),
            Campagne($"{id} future", EtatOffre.Active, debut: 1), Campagne($"{id} passée", EtatOffre.Active, debut: -5, fin: -1),
        ];
        var client = new Client { Telephone = ApiFactory.NumeroAuHasard(), Nom = "Nour", CreeLe = DateTimeOffset.UtcNow };
        await using var db = baseDeTest.CreerContexte();
        db.Offres.AddRange(offres);
        db.Clients.Add(client);
        await db.SaveChangesAsync();
        var participation = new Participation { OffreId = complete.Id, ClientId = client.Id, InscritLe = DateTimeOffset.UtcNow };
        db.Participations.Add(participation);
        await db.SaveChangesAsync();

        try
        {
            using var factory = new ApiFactory(baseDeTest);
            var liste = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/offres");
            var miennes = liste.EnumerateArray().Where(o => o.GetProperty("nom").GetString()!.StartsWith(id)).ToList();

            var seule = Assert.Single(miennes);
            Assert.Equal(visible.Nom, seule.GetProperty("nom").GetString());
            Assert.Equal("Campagne", seule.GetProperty("declencheur").GetString());
            Assert.Equal(15m, seule.GetProperty("pourcentage").GetDecimal());
            Assert.False(seule.TryGetProperty("participants", out _));
        }
        finally
        {
            // Base partagée : une campagne active changerait les avantages vus par les autres tests.
            db.Participations.Remove(participation);
            await db.SaveChangesAsync();
            db.Offres.RemoveRange(offres);
            db.Clients.Remove(client);
            await db.SaveChangesAsync();
        }
    }
}
