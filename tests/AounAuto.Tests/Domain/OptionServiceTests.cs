using AounAuto.Domain.Catalogue;

namespace AounAuto.Tests.Domain;

public class OptionServiceTests
{
    [Fact]
    public void Prix_fixe_et_pourcentage_ensemble_refuse()
    {
        Assert.Throws<ArgumentException>(() => OptionService.Creer("x", 10m, 20m, 1));
    }

    [Fact]
    public void Sans_prix_ni_pourcentage_est_sur_devis()
    {
        var option = OptionService.Creer("Traitement céramique", null, null, 4);

        Assert.True(option.EstSurDevis);
    }

    [Fact]
    public void Prix_negatif_refuse()
    {
        Assert.Throws<ArgumentException>(() => OptionService.Creer("x", -1m, null, 1));
    }

    [Fact]
    public void Modifier_refuse_prix_et_pourcentage()
    {
        var option = OptionService.Creer("Cire", 20m, null, 5);

        Assert.Throws<ArgumentException>(() => option.Modifier("Cire", 20m, 10m, true));
    }
}
