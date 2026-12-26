using System.Text.Json;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Agent;

/// <summary>Le chat du site annonce les prix de la grille par taille de véhicule, jamais autre chose.</summary>
[Collection("Base")]
public class PrixSiteTests(BaseDeTestFixture baseDeTest)
{
    private static async Task<string> Fiche(AounAuto.Infrastructure.Donnees.AounAutoDbContext db, object entree)
    {
        var outils = new OutilsAgent(db, null!); // cet outil ne touche pas aux rendez-vous
        await outils.ExecuterAsync(OutilsAgent.PrixSite, JsonSerializer.SerializeToElement(entree), new DiscussionSite(), null, CancellationToken.None);
        return outils.Reponse!;
    }

    [Fact]
    public async Task Prix_a_confirmer_puis_fourchette_puis_prix_exact()
    {
        await using var db = baseDeTest.CreerContexte();
        await using var transaction = await db.Database.BeginTransactionAsync(); // annulée : la grille des autres tests reste intacte
        await db.Tarifs.ExecuteDeleteAsync();
        var service = await db.Services.FirstAsync(s => s.Actif && s.PrestationCle == Prestations.LavageExterieur);

        Assert.Contains("prix à confirmer", await Fiche(db, new { recherche = "lavage extérieur" }));

        var golf = (await db.ModelesVehicule.ToListAsync()).First(m => m.Modele == "Golf 8");
        var autre = await db.CategoriesVehicule.FirstAsync(c => c.Actif && c.Id != golf.CategorieVehiculeId);
        db.Tarifs.AddRange(TarifService.Prix(service.Id, golf.CategorieVehiculeId, 21m), TarifService.Prix(service.Id, autre.Id, 34.5m));
        await db.SaveChangesAsync();

        Assert.Contains("de 21 DT à 34,500 DT", await Fiche(db, new { recherche = "lavage extérieur" }));
        var exact = await Fiche(db, new { recherche = "lavage extérieur", voiture = "vw golf 8 gti" });
        Assert.Contains("Golf 8", exact);
        Assert.Contains("21 DT", exact);
        Assert.DoesNotContain("34,500", exact);
    }
}
