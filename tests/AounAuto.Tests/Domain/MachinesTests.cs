using AounAuto.Domain.Machines;

namespace AounAuto.Tests.Domain;

public class MachinesTests
{
    private static readonly DateOnly Lundi = new(2027, 2, 1);
    private static readonly DayOfWeek[] Vendredi = [DayOfWeek.Friday];

    private static TacheEntretien Tache(int nombre, UniteFrequence unite, DateOnly? prochaine = null, int? voitures = null, decimal? maximum = null) =>
        TacheEntretien.Creer(Guid.NewGuid(), new SaisieTacheEntretien("Geste", null, FaitPar.Equipe, nombre, unite, null,
            maximum is null ? null : "Sels", "mg/L", null, maximum, voitures, prochaine), Lundi, DateTimeOffset.UnixEpoch);

    private static ExecutionEntretien Faire(TacheEntretien t, DateOnly jour, decimal? mesure = null) =>
        t.Faire(mesure, null, null, Guid.NewGuid(), "Ali", jour, DateTimeOffset.UnixEpoch);

    [Fact]
    public void Un_geste_quotidien_commence_tout_de_suite_et_revient_le_lendemain()
    {
        var t = Tache(1, UniteFrequence.Jour);
        Assert.Equal(EtatTache.AFaire, t.Etat(Lundi, Vendredi));
        Faire(t, Lundi);
        Assert.Equal(EtatTache.AVenir, t.Etat(Lundi, Vendredi));
        Assert.Equal(EtatTache.AFaire, t.Etat(Lundi.AddDays(1), Vendredi));
        // Un oubli d'un jour ne se rattrape pas ; trois jours sans personne = retard.
        Assert.Equal(EtatTache.AFaire, t.Etat(Lundi.AddDays(3), Vendredi));
        Assert.Equal(EtatTache.EnRetard, t.Etat(Lundi.AddDays(4), Vendredi));
    }

    [Fact]
    public void Un_geste_mensuel_s_annonce_7_jours_avant_puis_passe_en_retard()
    {
        var t = Tache(1, UniteFrequence.Mois);
        Assert.Equal(new DateOnly(2027, 3, 1), t.Prochaine);
        Assert.Equal(EtatTache.AVenir, t.Etat(new(2027, 2, 21), Vendredi));
        Assert.Equal(EtatTache.Bientot, t.Etat(new(2027, 2, 22), Vendredi));
        Assert.Equal(EtatTache.AFaire, t.Etat(new(2027, 3, 1), Vendredi));
        Assert.Equal(EtatTache.EnRetard, t.Etat(new(2027, 3, 2), Vendredi));
    }

    [Fact]
    public void Un_geste_de_la_semaine_ne_s_annonce_que_la_veille()
    {
        var t = Tache(1, UniteFrequence.Semaine);
        Assert.Equal(EtatTache.AVenir, t.Etat(Lundi.AddDays(5), Vendredi));
        Assert.Equal(EtatTache.Bientot, t.Etat(Lundi.AddDays(6), Vendredi));
    }

    [Fact]
    public void Une_echeance_un_jour_de_fermeture_attend_le_jour_ouvert()
    {
        var vendredi = new DateOnly(2027, 2, 5);
        var t = Tache(1, UniteFrequence.Mois, vendredi);
        Assert.Equal(vendredi.AddDays(1), t.Echeance(Vendredi));
        Assert.Equal(EtatTache.AFaire, t.Etat(vendredi.AddDays(1), Vendredi));
        Assert.Equal(EtatTache.EnRetard, t.Etat(vendredi.AddDays(2), Vendredi));
    }

    [Fact]
    public void Les_voitures_lavees_avancent_la_revision()
    {
        var t = Tache(12, UniteFrequence.Mois, voitures: 3000);
        Assert.Equal(EtatTache.AVenir, t.Etat(Lundi, Vendredi, 2999));
        Assert.Equal(EtatTache.AFaire, t.Etat(Lundi, Vendredi, 3000));
    }

    [Fact]
    public void La_mesure_est_obligatoire_et_comparee_aux_limites()
    {
        var t = Tache(1, UniteFrequence.Mois, maximum: 20);
        Assert.Throws<ArgumentException>(() => Faire(t, Lundi));
        Assert.False(Faire(t, Lundi, 20).HorsLimite);
        Assert.True(Faire(t, Lundi, 20.5m).HorsLimite);
    }

    [Fact]
    public void Annuler_rend_l_echeance_d_avant()
    {
        var t = Tache(1, UniteFrequence.Mois);
        var avant = t.Prochaine;
        t.Annuler(Faire(t, Lundi.AddDays(3)));
        Assert.Equal(avant, t.Prochaine);
    }

    [Fact]
    public void Chaque_modele_de_machine_donne_un_calendrier_valide()
    {
        Assert.Equal(8, ModelesMachines.Tous.Count);
        foreach (var s in ModelesMachines.Tous.SelectMany(m => m.Taches))
            Assert.True(TacheEntretien.Creer(Guid.NewGuid(), s, Lundi, DateTimeOffset.UnixEpoch).Active);
    }
}
