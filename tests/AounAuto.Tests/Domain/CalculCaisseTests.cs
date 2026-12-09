using AounAuto.Domain.Caisse;
using AounAuto.Domain.Garage;
using AounAuto.Domain.RendezVous;

namespace AounAuto.Tests.Domain;

public class CalculCaisseTests
{
    private static readonly (TypePoste, decimal)[] Recettes =
        [(TypePoste.Lavage, 20m), (TypePoste.Detailing, 500m), (TypePoste.Mecanique, 120m)];

    private static readonly (ColonneDepense, decimal)[] Depenses =
        [(ColonneDepense.Lavage, 35.5m), (ColonneDepense.Mecanique, 80m), (ColonneDepense.Commun, 25m)];

    [Fact]
    public void Recettes_et_depenses_par_colonne()
    {
        var r = CalculCaisse.Calculer(Recettes, Depenses, 19m);

        Assert.Equal(new ColonneResume("Lavage + detailing", 520m, 35.5m, 484.5m), r.LavageDetailing);
        Assert.Equal(new ColonneResume("Mécanique", 120m, 80m, 40m), r.Mecanique);
        Assert.Equal(new ColonneResume("Commun", 0m, 25m, -25m), r.Commun);
        Assert.Equal(640m, r.TotalRecettes);
        Assert.Equal(140.5m, r.TotalDepenses);
        Assert.Equal(499.5m, r.Benefice);
        Assert.Equal(102.185m, r.TvaIncluse);
        Assert.Equal(3, r.NombreVoitures);
    }

    [Fact]
    public void Journee_vide_tout_a_zero()
    {
        var r = CalculCaisse.Calculer([], [], 19m);

        Assert.Equal(0m, r.TotalRecettes);
        Assert.Equal(0m, r.TotalDepenses);
        Assert.Equal(0m, r.Benefice);
        Assert.Equal(0m, r.TvaIncluse);
        Assert.Equal(0, r.NombreVoitures);
    }

    [Fact]
    public void Cloture_puis_Depuis_redonne_le_meme_resume()
    {
        var jour = new DateOnly(2026, 12, 9);
        var cloture = CalculCaisse.Cloturer(jour, DateTimeOffset.UtcNow, Guid.NewGuid(), Recettes, Depenses);

        Assert.Equal(jour, cloture.Jour);
        Assert.Equal(CalculCaisse.Calculer(Recettes, Depenses, 19m), CalculCaisse.Depuis(cloture, 19m));
    }

    [Fact]
    public void Jour_tunis()
    {
        Assert.Equal(new DateOnly(2026, 12, 10), HeureTunisie.Jour(new DateTimeOffset(2026, 12, 9, 23, 30, 0, TimeSpan.Zero)));
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 23, 0, 0, TimeSpan.Zero), HeureTunisie.DebutJourUtc(new DateOnly(2026, 12, 10)));
    }
}
