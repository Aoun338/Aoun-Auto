using AounAuto.UI.Composants;

namespace AounAuto.Tests.UI;

public class FormulaireFicheVehiculeTests
{
    private static readonly DateTime Aujourdhui = new(2026, 12, 19);

    private static Dictionary<string, string?> Base() => new() { ["marque"] = "Renault", ["modele"] = "Clio 4", ["energie"] = "Diesel" };

    [Fact]
    public void Marque_modele_energie_suffisent() => Assert.Empty(FormulaireFicheVehicule.Valider(Base(), Aujourdhui));

    [Fact]
    public void Champs_obligatoires_manquants()
    {
        var erreurs = FormulaireFicheVehicule.Valider(new Dictionary<string, string?>(), Aujourdhui);
        Assert.Equal(["energie", "marque", "modele"], erreurs.Keys.Order());
    }

    [Theory]
    [InlineData("vin", "VF1RFB00X5678901")]
    [InlineData("vin", "VF1RFB00X5678901O")]
    [InlineData("cylindree", "20")]
    [InlineData("puissance-fiscale", "150")]
    [InlineData("premiere-circulation", "01/01/2027")]
    public void Valeurs_refusees(string champ, string valeur)
    {
        var v = Base();
        v[champ] = valeur;
        Assert.True(FormulaireFicheVehicule.Valider(v, Aujourdhui).ContainsKey(champ));
    }

    [Fact]
    public void Valeurs_acceptees()
    {
        var v = Base();
        v["vin"] = "VF1RFB00X56789012";
        v["cylindree"] = "1461";
        v["puissance-fiscale"] = "5";
        v["premiere-circulation"] = "20/06/2016";
        Assert.Empty(FormulaireFicheVehicule.Valider(v, Aujourdhui));
    }
}
