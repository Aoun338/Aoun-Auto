using AounAuto.Domain.Catalogue;

namespace AounAuto.Tests.Domain;

public class ReconnaissanceModeleTests
{
    private static readonly ModeleVehicule[] Modeles =
    [
        new() { Id = 1, Marque = "Volkswagen", Modele = "Golf 8", CategorieVehiculeId = 2 },
        new() { Id = 2, Marque = "BMW", Modele = "Série 3", CategorieVehiculeId = 3 },
        new() { Id = 3, Marque = "Mercedes-Benz", Modele = "Classe C", CategorieVehiculeId = 3 },
    ];

    [Theory]
    [InlineData("golf 8", 1)]
    [InlineData("VW Golf 8 GTI", 1)]
    [InlineData("bmw serie 3", 2)]
    [InlineData("Série 3", 2)]
    [InlineData("mercedes classe c", 3)]
    [InlineData("Classe C 200", 3)]
    public void Reconnait_le_modele(string saisie, int attendu)
    {
        Assert.Equal(attendu, ReconnaissanceModele.Trouver(saisie, Modeles)?.Id);
    }

    [Theory]
    [InlineData("Clio")]
    [InlineData("Golf 7")]
    [InlineData("")]
    [InlineData(null)]
    public void Ne_devine_pas(string? saisie)
    {
        Assert.Null(ReconnaissanceModele.Trouver(saisie, Modeles));
    }
}
