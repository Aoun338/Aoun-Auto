using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Garage;
using AounAuto.Domain.RendezVous;

namespace AounAuto.Tests.Domain;

public class CalculCreneauxTests
{
    private static readonly TimeSpan UneHeure = TimeSpan.FromHours(1);

    private static ReglagesGarage Reglages(int postes = 1) => new()
    {
        Ouverture = new TimeOnly(8, 0), Fermeture = new TimeOnly(18, 0),
        JoursFermeture = [DayOfWeek.Sunday], PostesLavage = postes, PostesDetailing = postes, PostesMecanique = postes,
    };

    /// <summary>Heure de Tunisie. Le 1er décembre 2026 est un mardi, le 6 un dimanche.</summary>
    private static DateTimeOffset Tunis(int jour, int heure, int minute = 0) => new(2026, 12, jour, heure, minute, 0, TimeSpan.FromHours(1));

    [Fact]
    public void Trois_premiers_creneaux_apres_maintenant()
    {
        var libres = CalculCreneaux.Libres(Reglages(), TypePoste.Lavage, [], UneHeure, Tunis(1, 9, 10), null, 3);

        Assert.Equal([Tunis(1, 9, 30), Tunis(1, 10), Tunis(1, 10, 30)], libres);
    }

    [Fact]
    public void Jour_ferme_saute()
    {
        // Samedi 5 à 17 h 30 : plus assez de temps pour 1 h, dimanche fermé → lundi 7 à 8 h.
        var libres = CalculCreneaux.Libres(Reglages(), TypePoste.Lavage, [], UneHeure, Tunis(5, 17, 30), null, 1);

        Assert.Equal([Tunis(7, 8)], libres);
    }

    [Fact]
    public void Creneau_complet_saute_selon_le_nombre_de_postes()
    {
        Creneau[] occupes = [new(Tunis(2, 8), Tunis(2, 9))];

        Assert.Equal([Tunis(2, 9)], CalculCreneaux.Libres(Reglages(1), TypePoste.Lavage, occupes, UneHeure, Tunis(1, 20), null, 1));
        Assert.Equal([Tunis(2, 8)], CalculCreneaux.Libres(Reglages(2), TypePoste.Lavage, occupes, UneHeure, Tunis(1, 20), null, 1));
    }

    [Fact]
    public void Postes_comptes_au_meme_instant()
    {
        // Deux rendez-vous qui se suivent n'occupent qu'un poste sur deux pendant un travail de 2 h.
        Creneau[] occupes = [new(Tunis(2, 8), Tunis(2, 9)), new(Tunis(2, 9), Tunis(2, 10))];

        Assert.True(CalculCreneaux.EstLibre(Reglages(2), TypePoste.Lavage, occupes, Tunis(2, 8), TimeSpan.FromHours(2), Tunis(1, 20)));
    }

    [Fact]
    public void Jour_demande_respecte()
    {
        var libres = CalculCreneaux.Libres(Reglages(), TypePoste.Lavage, [], UneHeure, Tunis(1, 9), new DateOnly(2026, 12, 4), 3);

        Assert.All(libres, d => Assert.Equal(4, d.Day));
        Assert.Empty(CalculCreneaux.Libres(Reglages(), TypePoste.Lavage, [], UneHeure, Tunis(1, 9), new DateOnly(2026, 12, 6), 3));
    }

    [Fact]
    public void Journee_entiere_commence_a_l_ouverture()
    {
        Assert.Equal([Tunis(2, 8)], CalculCreneaux.Libres(Reglages(), TypePoste.Lavage, [], TimeSpan.FromMinutes(600), Tunis(1, 9), null, 1));
        Assert.Empty(CalculCreneaux.Libres(Reglages(), TypePoste.Lavage, [], TimeSpan.FromMinutes(601), Tunis(1, 9), null, 1));
    }

    [Theory]
    [InlineData(1, 8, 0)]   // passé
    [InlineData(2, 7, 30)]  // avant l'ouverture
    [InlineData(2, 17, 30)] // finirait après la fermeture
    [InlineData(6, 10, 0)]  // dimanche
    [InlineData(2, 10, 7)]  // pas sur une demi-heure
    public void Creneau_invalide_refuse(int jour, int heure, int minute)
    {
        Assert.False(CalculCreneaux.EstLibre(Reglages(), TypePoste.Lavage, [], Tunis(jour, heure, minute), UneHeure, Tunis(1, 9)));
    }

    [Theory]
    [InlineData(Categorie.Lavage, TypePoste.Lavage)]
    [InlineData(Categorie.Detailing, TypePoste.Detailing)]
    [InlineData(Categorie.Mecanique, TypePoste.Mecanique)]
    public void Chaque_categorie_a_son_poste(Categorie categorie, TypePoste attendu) =>
        Assert.Equal(attendu, Postes.Pour(categorie));
}
