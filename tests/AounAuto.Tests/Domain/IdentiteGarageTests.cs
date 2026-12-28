using AounAuto.Domain.Garage;

namespace AounAuto.Tests.Domain;

public class IdentiteGarageTests
{
    [Theory]
    [InlineData("#1a2b3c", "#1A2B3C")]
    [InlineData(" 1A2B3C ", "#1A2B3C")]
    [InlineData("rouge", null)]
    [InlineData("#12345", null)]
    [InlineData("#12;}ab", null)]
    [InlineData(null, null)]
    public void Lit_une_couleur(string? texte, string? attendu) => Assert.Equal(attendu, CouleursGarage.Lire(texte));

    [Theory]
    [InlineData("#FACC15")] // jaune
    [InlineData("#DC2626")]
    [InlineData("#0B1F4B")] // bleu nuit
    [InlineData("#FFFFFF")]
    [InlineData("#000000")]
    public void Les_teintes_calculees_restent_lisibles(string action)
    {
        var c = CouleursGarage.Calculer(null, action)!;
        Assert.True(CouleursGarage.Contraste(c.ActionTexte!, action) >= 4.5);
        Assert.True(CouleursGarage.Contraste(c.ActionFonce!, "#FFFFFF") >= 4.5);
        Assert.True(CouleursGarage.Contraste(c.ActionClair!, "#0B0C0E") >= 4.5);
        Assert.Null(c.Barre);
    }

    [Fact]
    public void Sans_reglage_pas_de_couleurs() => Assert.Null(CouleursGarage.Calculer(null, null));

    [Theory]
    [InlineData("Aoun Auto", "AA")]
    [InlineData("L'Étoile du lavage", "LÉ")]
    [InlineData("Kleen", "K")]
    [InlineData("&", "G")]
    public void Initiales(string nom, string attendu) => Assert.Equal(attendu, IdentiteGarage.Initiales(nom));
}
