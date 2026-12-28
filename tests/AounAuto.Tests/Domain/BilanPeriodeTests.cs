using AounAuto.Domain.Caisse;
using AounAuto.Domain.Garage;

namespace AounAuto.Tests.Domain;

public class BilanPeriodeTests
{
    private static readonly DateOnly Jeudi10Dec = new(2026, 12, 10); // jeudi 10 décembre 2026

    [Fact]
    public void Jour_et_jour_d_avant()
    {
        var c = Periodes.Courante(Periode.Jour, Jeudi10Dec, Jeudi10Dec);
        Assert.Equal(new Intervalle(Jeudi10Dec, Jeudi10Dec), c);
        Assert.Equal(new Intervalle(new(2026, 12, 9), new(2026, 12, 9)), Periodes.Precedente(Periode.Jour, c));
    }

    [Fact]
    public void Semaine_en_cours_du_lundi_a_aujourd_hui_comparee_au_meme_bout_de_semaine()
    {
        var c = Periodes.Courante(Periode.Semaine, Jeudi10Dec, Jeudi10Dec);
        Assert.Equal(new Intervalle(new(2026, 12, 7), Jeudi10Dec), c);
        Assert.Equal(new Intervalle(new(2026, 11, 30), new(2026, 12, 3)), Periodes.Precedente(Periode.Semaine, c));
    }

    [Fact]
    public void Semaine_passee_complete_le_dimanche_compte()
    {
        var c = Periodes.Courante(Periode.Semaine, new(2026, 12, 6), Jeudi10Dec); // un dimanche
        Assert.Equal(new Intervalle(new(2026, 11, 30), new(2026, 12, 6)), c);
    }

    [Fact]
    public void Mois_en_cours_compare_aux_memes_jours_du_mois_d_avant()
    {
        var c = Periodes.Courante(Periode.Mois, Jeudi10Dec, Jeudi10Dec);
        Assert.Equal(new Intervalle(new(2026, 12, 1), Jeudi10Dec), c);
        Assert.Equal(new Intervalle(new(2026, 11, 1), new(2026, 11, 10)), Periodes.Precedente(Periode.Mois, c));
    }

    [Fact]
    public void Mars_complet_compare_a_fevrier_complet()
    {
        var c = Periodes.Courante(Periode.Mois, new(2026, 3, 15), Jeudi10Dec);
        Assert.Equal(new Intervalle(new(2026, 3, 1), new(2026, 3, 31)), c);
        Assert.Equal(new Intervalle(new(2026, 2, 1), new(2026, 2, 28)), Periodes.Precedente(Periode.Mois, c));
    }

    [Fact]
    public void Bilan_par_service_avec_depenses_communes_et_remises()
    {
        var b = CalculBilan.Calculer(
            [(TypePoste.Lavage, 20m, null), (TypePoste.Lavage, 0m, 20m), (TypePoste.Detailing, 400m, 500m), (TypePoste.Mecanique, 120m, null)],
            [(ColonneDepense.Lavage, 5m), (ColonneDepense.Mecanique, 80m), (ColonneDepense.Commun, 35m)]);

        Assert.Equal(new BilanService(TypePoste.Lavage, "Lavage", 20m, 5m, 15m, 2, 75m), b.Services[0]);
        Assert.Equal(new BilanService(TypePoste.Detailing, "Detailing", 400m, 0m, 400m, 1, 100m), b.Services[1]);
        Assert.Equal(new BilanService(TypePoste.Mecanique, "Mécanique", 120m, 80m, 40m, 1, 33m), b.Services[2]);
        Assert.Equal(35m, b.DepensesCommunes);
        Assert.Equal(540m, b.TotalRecettes);
        Assert.Equal(120m, b.TotalDepenses);
        Assert.Equal(420m, b.Benefice);
        Assert.Equal(78m, b.Marge);
        Assert.Equal(4, b.NombreVoitures);
        Assert.Equal(135m, b.PanierMoyen);
        Assert.Equal(120m, b.Remises);
    }

    [Fact]
    public void Periode_vide_sans_marge_ni_panier()
    {
        var b = CalculBilan.Calculer([], []);
        Assert.Equal(0m, b.Benefice);
        Assert.Null(b.Marge);
        Assert.Null(b.PanierMoyen);
        Assert.All(b.Services, s => Assert.Null(s.Marge));
    }

    [Theory]
    [InlineData(112, 100, 12)]
    [InlineData(50, 100, -50)]
    [InlineData(50, -100, 150)]
    public void Evolution_en_pour_cent(decimal maintenant, decimal avant, decimal attendu) =>
        Assert.Equal(attendu, CalculBilan.Evolution(maintenant, avant));

    [Fact]
    public void Pas_d_evolution_depuis_zero() => Assert.Null(CalculBilan.Evolution(100m, 0m));
}
