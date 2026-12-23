using AounAuto.Domain.Garage;
using AounAuto.Domain.Travail;

namespace AounAuto.Tests.Domain;

public class TravailTests
{
    private static readonly DateTimeOffset Midi = new(2026, 12, 23, 11, 0, 0, TimeSpan.Zero);

    private static EtapeTravail Etape(int? service, TypePoste poste, string libelle, int ordre = 10, bool securite = false) =>
        EtapeTravail.Creer(service, poste, "Section", libelle, null, securite, ordre);

    private static LigneTravail Ligne(bool securite = false) => LigneTravail.Copier(Guid.NewGuid(), Etape(1, TypePoste.Lavage, "Rincer", securite: securite));

    [Fact]
    public void La_methode_du_service_passe_avant_la_methode_generale()
    {
        var retiree = Etape(2, TypePoste.Lavage, "retirée");
        retiree.Modifier("Section", "retirée", null, false, 10, false);
        var etapes = new[]
        {
            Etape(null, TypePoste.Lavage, "générale"), Etape(1, TypePoste.Lavage, "b", 20), Etape(1, TypePoste.Lavage, "a"), Etape(null, TypePoste.Mecanique, "meca"), retiree,
        };
        Assert.Equal(["a", "b"], EtapeTravail.PourVoiture(etapes, 1, TypePoste.Lavage).Select(e => e.Libelle));
        Assert.Equal(["générale"], EtapeTravail.PourVoiture(etapes, 2, TypePoste.Lavage).Select(e => e.Libelle));
        Assert.Equal(["meca"], EtapeTravail.PourVoiture(etapes, null, TypePoste.Mecanique).Select(e => e.Libelle));
    }

    [Fact]
    public void Cocher_garde_la_premiere_personne_et_se_defait()
    {
        var ligne = Ligne();
        ligne.Cocher(StatutLigne.Faite, null, Guid.NewGuid(), "Ali", Midi);
        ligne.Cocher(StatutLigne.Faite, null, Guid.NewGuid(), "Karim", Midi.AddMinutes(5));
        Assert.Equal(("Ali", Midi), (ligne.Par, ligne.Le!.Value));
        ligne.Cocher(StatutLigne.AFaire, null, Guid.NewGuid(), "Karim", Midi);
        Assert.Null(ligne.Par);
        Assert.Null(ligne.Le);
    }

    [Fact]
    public void Non_concerne_demande_une_raison_et_jamais_pour_la_securite()
    {
        Assert.Throws<ArgumentException>(() => Ligne().Cocher(StatutLigne.NonConcerne, " ", Guid.NewGuid(), "Ali", Midi));
        Assert.Throws<ArgumentException>(() => Ligne(securite: true).Cocher(StatutLigne.NonConcerne, "pas utile", Guid.NewGuid(), "Ali", Midi));
        var ligne = Ligne();
        ligne.Cocher(StatutLigne.NonConcerne, "pas de tapis", Guid.NewGuid(), "Ali", Midi);
        Assert.Equal("pas de tapis", ligne.Note);
    }

    [Theory]
    [InlineData(6, 10, true)]
    [InlineData(6, 60, false)]
    [InlineData(5, 1, false)]
    public void Etapes_cochees_trop_vite(int nombre, int secondesEntre, bool attendu)
    {
        var lignes = Enumerable.Range(0, nombre).Select(i =>
        {
            var l = Ligne();
            l.Cocher(StatutLigne.Faite, null, Guid.NewGuid(), "Ali", Midi.AddSeconds(i * secondesEntre));
            return l;
        }).ToList();
        Assert.Equal(attendu, LigneTravail.CocheesTropVite(lignes));
    }

    [Fact]
    public void Compte_rendu_demande_kilometrage_et_travaux()
    {
        var c = CompteRenduMecanique.Creer(Guid.NewGuid());
        Assert.Throws<ArgumentException>(() => c.Remplir(null, null, "Vidange", null, null, null, null, "Karim", Midi));
        Assert.Throws<ArgumentException>(() => c.Remplir(90000, null, " ", null, null, null, null, "Karim", Midi));
        Assert.Throws<ArgumentException>(() => c.Remplir(90000, null, "Vidange", null, null, 90000, null, "Karim", Midi));
        c.Remplir(90000, null, "Vidange", "Filtre", null, 100000, null, "Karim", Midi);
        Assert.Equal(100000, c.ProchainKilometrage);
    }

    [Fact]
    public void Absence_bornee_dans_le_temps()
    {
        var jour = new DateOnly(2026, 12, 23);
        Assert.Throws<ArgumentException>(() => AbsenceAdmin.Creer(jour.AddDays(-1), jour, Guid.NewGuid(), false, jour));
        Assert.Throws<ArgumentException>(() => AbsenceAdmin.Creer(jour, jour.AddDays(-1), Guid.NewGuid(), false, jour));
        Assert.Throws<ArgumentException>(() => AbsenceAdmin.Creer(jour, jour.AddDays(60), Guid.NewGuid(), false, jour));
        Assert.False(AbsenceAdmin.Creer(jour, jour.AddDays(59), Guid.NewGuid(), false, jour).Annulee);
    }
}
