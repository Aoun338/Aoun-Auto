using AounAuto.Domain.Catalogue;

namespace AounAuto.Tests.Domain;

public class EtapesClientTests
{
    [Fact]
    public void Chaque_prestation_et_chaque_formule_a_un_deroule_court()
    {
        var listes = Prestations.Toutes.Select(p => EtapesClient.Pour(p.Cle))
            .Concat(Enumerable.Range(1, 12).Select(id => EtapesClient.Pour(Prestations.Polissage, id)));
        Assert.All(listes, etapes =>
        {
            Assert.InRange(etapes.Count, 5, 7);
            Assert.Equal(etapes.Count, etapes.Select(e => e.Titre).Distinct().Count());
            Assert.All(etapes, e => Assert.False(string.IsNullOrWhiteSpace(e.Titre) || string.IsNullOrWhiteSpace(e.Detail)));
        });
    }

    [Fact]
    public void Prestation_inconnue_sans_etapes() => Assert.Empty(EtapesClient.Pour("inconnue", 3));

    /// <summary>La cire n'est faite que dans le lavage premium : ne pas la promettre avec le lavage complet.</summary>
    [Fact]
    public void La_cire_n_est_promise_que_dans_le_lavage_premium()
    {
        Assert.DoesNotContain(EtapesClient.Pour(Prestations.LavageComplet, 2), e => e.Titre.Contains("cire"));
        Assert.Contains(EtapesClient.Pour(Prestations.LavageComplet, 3), e => e.Titre.Contains("cire"));
    }
}
