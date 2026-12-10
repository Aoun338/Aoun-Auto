using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Offres;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Infrastructure;

[Collection("Base")]
public class OffresDonneesTests(BaseDeTestFixture baseDeTest)
{
    [Fact]
    public async Task Depart_cree_cinq_offres_dont_la_carte_active()
    {
        await using var db = baseDeTest.CreerContexte();
        var depart = await db.Offres.AsNoTracking().Where(o => o.Id <= 5).OrderBy(o => o.Id).ToListAsync();

        Assert.Equal(5, depart.Count);
        var carte = depart[0];
        Assert.Equal((TypeDeclencheur.CumulPassages, TypePoste.Lavage, 5, TypeCadeau.PassageOffert, 50),
            (carte.Declencheur, carte.PosteDeclencheur!.Value, carte.NombrePassages!.Value, carte.Cadeau, carte.MaxClients!.Value));
        Assert.All(depart.Skip(1), o => Assert.Equal(EtatOffre.Brouillon, o.Etat));
        Assert.Equal(20m, depart.Single(o => o.Declencheur == TypeDeclencheur.PremierPassage).Pourcentage);
        Assert.Equal(3, depart.Single(o => o.Declencheur == TypeDeclencheur.ApresPassage).Quantite);
    }

    [Fact]
    public async Task Deux_bons_sur_le_meme_passage_refuses()
    {
        var le = new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
        var client = new Client { Telephone = $"+2169{Random.Shared.Next(1000000, 9999999)}", CreeLe = le, AccepteOffres = true };
        var vehicule = new Vehicule { Client = client, Immatriculation = "1 TU 1" };
        var passage = new Passage { Client = client, Vehicule = vehicule, Travaux = "Lavage", Poste = TypePoste.Lavage, RecueLe = le, FinPrevueLe = le };
        await using (var db = baseDeTest.CreerContexte())
        {
            db.Passages.Add(passage);
            db.Bons.Add(new Bon { OffreId = 1, ClientId = client.Id, CreeLe = le, PassageUtiliseId = passage.Id, UtiliseLe = le });
            await db.SaveChangesAsync();
        }

        await using var autre = baseDeTest.CreerContexte();
        autre.Bons.Add(new Bon { OffreId = 1, ClientId = client.Id, CreeLe = le, PassageUtiliseId = passage.Id, UtiliseLe = le });
        await Assert.ThrowsAsync<DbUpdateException>(() => autre.SaveChangesAsync());
    }
}
