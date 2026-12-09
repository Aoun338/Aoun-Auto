using AounAuto.Domain.Caisse;
using AounAuto.Domain.Garage;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Infrastructure;

[Collection("Base")]
public class CaisseDonneesTests(BaseDeTestFixture baseDeTest)
{
    /// <summary>Un jour que personne d'autre n'utilise dans la base partagée des tests.</summary>
    private static DateOnly JourUnique() => new DateOnly(2000, 1, 1).AddDays(Random.Shared.Next(0, 9000));

    [Fact]
    public async Task Depense_cloture_et_demande_aller_retour()
    {
        var jour = JourUnique();
        var par = Guid.NewGuid();
        var le = new DateTimeOffset(2026, 12, 9, 18, 0, 0, TimeSpan.Zero);
        var depense = Depense.Creer(jour, "Produits", 35.5m, ColonneDepense.Lavage, par, le);
        var cloture = CalculCaisse.Cloturer(jour, le, par, [(TypePoste.Detailing, 500m)], [(ColonneDepense.Lavage, 35.5m)]);
        var demande = DemandeCorrection.Creer(jour, TypeCorrection.CorrectionPassage, null, Guid.NewGuid(), null, null, null, 45m,
            TypePoste.Mecanique, "Mauvais prix", par, le);
        await using (var db = baseDeTest.CreerContexte())
        {
            db.Depenses.Add(depense);
            db.CloturesCaisse.Add(cloture);
            db.DemandesCorrection.Add(demande);
            await db.SaveChangesAsync();
        }

        await using var relu = baseDeTest.CreerContexte();
        var d = await relu.Depenses.SingleAsync(x => x.Id == depense.Id);
        Assert.Equal(("Produits", 35.5m, ColonneDepense.Lavage, jour), (d.Libelle, d.Montant, d.Colonne, d.Jour));
        var c = await relu.CloturesCaisse.SingleAsync(x => x.Jour == jour);
        Assert.Equal((500m, 35.5m, 1, le), (c.RecettesDetailing, c.DepensesLavage, c.NombreVoitures, c.FermeeLe));
        var dm = await relu.DemandesCorrection.SingleAsync(x => x.Id == demande.Id);
        Assert.Equal((TypeCorrection.CorrectionPassage, StatutDemande.EnAttente, 45m, TypePoste.Mecanique),
            (dm.Type, dm.Statut, dm.MontantTtc, dm.Poste));
    }

    [Fact]
    public async Task Deux_clotures_meme_jour_refusees()
    {
        var jour = JourUnique();
        await using (var db = baseDeTest.CreerContexte())
        {
            db.CloturesCaisse.Add(CalculCaisse.Cloturer(jour, DateTimeOffset.UtcNow, Guid.NewGuid(), [], []));
            await db.SaveChangesAsync();
        }

        await using var autre = baseDeTest.CreerContexte();
        autre.CloturesCaisse.Add(CalculCaisse.Cloturer(jour, DateTimeOffset.UtcNow, Guid.NewGuid(), [], []));
        await Assert.ThrowsAsync<DbUpdateException>(() => autre.SaveChangesAsync());
    }
}
