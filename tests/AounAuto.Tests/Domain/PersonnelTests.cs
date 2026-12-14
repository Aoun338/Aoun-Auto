using AounAuto.Domain.Garage;
using AounAuto.Domain.Personnel;

namespace AounAuto.Tests.Domain;

public class PersonnelTests
{
    private static readonly DateTimeOffset Maintenant = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Jour = new(2026, 12, 14);

    private static Employe Laveur() => Employe.Creer("Karim", null, [TypePoste.Lavage], null, null, null, Maintenant);

    [Fact]
    public void Employe_sans_poste_refuse() =>
        Assert.Throws<ArgumentException>(() => Employe.Creer("Karim", null, [], null, null, null, Maintenant));

    [Fact]
    public void Employe_sans_nom_refuse() =>
        Assert.Throws<ArgumentException>(() => Employe.Creer(" ", null, [TypePoste.Lavage], null, null, null, Maintenant));

    [Fact]
    public void Telephone_normalise_et_postes_dedoublonnes()
    {
        var e = Employe.Creer(" Karim ", "53 106 714", [TypePoste.Mecanique, TypePoste.Lavage, TypePoste.Lavage], 900.12345m, null, "", Maintenant);
        Assert.Equal("Karim", e.Nom);
        Assert.Equal("+21653106714", e.Telephone);
        Assert.Equal([TypePoste.Lavage, TypePoste.Mecanique], e.Postes);
        Assert.Equal(900.123m, e.SalaireMensuel);
        Assert.Null(e.Note);
    }

    [Fact]
    public void Salaire_negatif_refuse() =>
        Assert.Throws<ArgumentException>(() => Employe.Creer("Karim", null, [TypePoste.Lavage], -1, null, null, Maintenant));

    [Fact]
    public void Creneau_sur_un_poste_que_l_employe_ne_fait_pas_refuse() =>
        Assert.Throws<ArgumentException>(() => CreneauPlanning.Creer(Laveur(), Jour, TypePoste.Mecanique, new(8, 0), new(17, 0)));

    [Fact]
    public void Creneau_fin_avant_debut_refuse() =>
        Assert.Throws<ArgumentException>(() => CreneauPlanning.Creer(Laveur(), Jour, TypePoste.Lavage, new(17, 0), new(8, 0)));

    [Fact]
    public void Creneau_pour_un_employe_parti_refuse()
    {
        var e = Laveur();
        e.ChangerActif(false);
        Assert.Throws<ArgumentException>(() => CreneauPlanning.Creer(e, Jour, TypePoste.Lavage, new(8, 0), new(17, 0)));
    }

    [Fact]
    public void Absence_avec_heures_refusee() =>
        Assert.Throws<ArgumentException>(() => Presence.Creer(Guid.NewGuid(), Jour, StatutPresence.Absent, new(8, 0), null, null, Guid.NewGuid(), Maintenant));

    [Fact]
    public void Depart_avant_arrivee_refuse() =>
        Assert.Throws<ArgumentException>(() => Presence.Creer(Guid.NewGuid(), Jour, StatutPresence.Present, new(17, 0), new(8, 0), null, Guid.NewGuid(), Maintenant));

    [Theory]
    [InlineData(2026, 12, 14, 2026, 12, 14)] // lundi
    [InlineData(2026, 12, 16, 2026, 12, 14)] // mercredi
    [InlineData(2026, 12, 20, 2026, 12, 14)] // dimanche
    public void Lundi_de_la_semaine(int a, int m, int j, int la, int lm, int lj) =>
        Assert.Equal(new DateOnly(la, lm, lj), CalculPersonnel.Lundi(new DateOnly(a, m, j)));

    [Fact]
    public void Bilan_du_mois()
    {
        var e = Employe.Creer("Karim", null, [TypePoste.Lavage], null, null, null, Maintenant);
        var creneaux = Enumerable.Range(1, 5).Select(i => CreneauPlanning.Creer(e, new DateOnly(2026, 12, i), TypePoste.Lavage, new(8, 0), new(16, 30))).ToList();
        var par = Guid.NewGuid();
        var presences = new List<Presence>
        {
            Presence.Creer(e.Id, new(2026, 12, 1), StatutPresence.Present, new(8, 0), new(16, 30), null, par, Maintenant),
            Presence.Creer(e.Id, new(2026, 12, 2), StatutPresence.Retard, new(9, 15), null, null, par, Maintenant),
            Presence.Creer(e.Id, new(2026, 12, 3), StatutPresence.Absent, null, null, null, par, Maintenant),
        };

        // Le 4 n'est pas noté ; le 5 est après « aujourd'hui » (le 4) : pas encore en retard.
        var bilan = CalculPersonnel.Bilan(creneaux, presences, new DateOnly(2026, 12, 4));

        Assert.Equal(new BilanMois(5, 2, 1, 1, 0, 0, 1, 42.5), bilan);
    }
}
