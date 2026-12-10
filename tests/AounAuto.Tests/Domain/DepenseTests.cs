using AounAuto.Domain.Caisse;

namespace AounAuto.Tests.Domain;

public class DepenseTests
{
    private static readonly DateOnly Jour = new(2026, 12, 9);

    [Fact]
    public void Montant_arrondi_a_zero_refuse() =>
        Assert.Throws<ArgumentException>(() => Depense.Creer(Jour, "Presque rien", 0.0004m, ColonneDepense.Lavage, Guid.NewGuid(), DateTimeOffset.UtcNow));

    [Fact]
    public void Correction_passage_arrondie_a_zero_refusee() =>
        Assert.Throws<ArgumentException>(() => DemandeCorrection.Creer(Jour, TypeCorrection.CorrectionPassage, null, Guid.NewGuid(),
            null, null, null, 0.0004m, AounAuto.Domain.Garage.TypePoste.Lavage, "Erreur", Guid.NewGuid(), DateTimeOffset.UtcNow));

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Montant_nul_ou_negatif_refuse(decimal montant) =>
        Assert.Throws<ArgumentException>(() => Depense.Creer(Jour, "Produits", montant, ColonneDepense.Lavage, Guid.NewGuid(), DateTimeOffset.UtcNow));

    [Fact]
    public void Libelle_vide_refuse() =>
        Assert.Throws<ArgumentException>(() => Depense.Creer(Jour, "  ", 10m, ColonneDepense.Lavage, Guid.NewGuid(), DateTimeOffset.UtcNow));

    [Fact]
    public void Colonne_inconnue_refusee() =>
        Assert.Throws<ArgumentException>(() => Depense.Creer(Jour, "x", 10m, (ColonneDepense)9, Guid.NewGuid(), DateTimeOffset.UtcNow));

    [Fact]
    public void Libelle_nettoye_et_montant_arrondi()
    {
        var d = Depense.Creer(Jour, " Produits ", 12.3456m, ColonneDepense.Commun, Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal("Produits", d.Libelle);
        Assert.Equal(12.346m, d.Montant);
    }

    [Fact]
    public void Demande_sans_motif_refusee() =>
        Assert.Throws<ArgumentException>(() => DemandeCorrection.Creer(Jour, TypeCorrection.SuppressionDepense, Guid.NewGuid(), null,
            null, null, null, null, null, " ", Guid.NewGuid(), DateTimeOffset.UtcNow));

    [Fact]
    public void Demande_correction_passage_exige_montant_et_poste() =>
        Assert.Throws<ArgumentException>(() => DemandeCorrection.Creer(Jour, TypeCorrection.CorrectionPassage, null, Guid.NewGuid(),
            null, null, null, null, null, "Erreur de prix", Guid.NewGuid(), DateTimeOffset.UtcNow));
}
