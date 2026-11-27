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
}
