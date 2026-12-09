using AounAuto.Domain.Catalogue;

namespace AounAuto.Tests.Domain;

public class ServiceTests
{
    [Fact]
    public void Sans_prix_est_sur_devis()
    {
        var service = new Service { PrixTtc = null };

        Assert.True(service.EstSurDevis);
    }
}
