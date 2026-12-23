using AounAuto.Domain.Garage;
using AounAuto.Domain.Planning;
using AounAuto.Domain.Relances;

namespace AounAuto.Tests.Domain;

public class CalculEcheanceTests
{
    private static readonly DateOnly Fait = new(2026, 6, 1);
    private static readonly Releve[] MilleParMois = [new(new(2026, 1, 1), 50_000), new(Fait, 55_000)]; // 151 jours

    [Fact]
    public void Rien_de_prevu_pas_d_echeance() => Assert.Null(CalculEcheance.Pour(Fait, null, null, [], null));

    [Fact]
    public void Le_rythme_ne_sert_que_si_rien_n_est_note()
    {
        Assert.Equal(new Echeance(new(2026, 12, 1), SourceEcheance.Rythme), CalculEcheance.Pour(Fait, null, null, [], 6));
        Assert.Equal(new Echeance(new(2027, 3, 1), SourceEcheance.DateNotee), CalculEcheance.Pour(Fait, new(2027, 3, 1), null, [], 6));
    }

    [Fact]
    public void Le_premier_des_deux_compte_entre_la_date_et_le_kilometrage()
    {
        // 5 000 km en 151 jours : 10 000 km de plus prennent 302 jours, soit le 30 mars 2027.
        Assert.Equal(new Echeance(new(2027, 3, 30), SourceEcheance.Kilometrage), CalculEcheance.Pour(Fait, new(2027, 6, 1), 65_000, MilleParMois, 6));
        Assert.Equal(new Echeance(new(2026, 12, 1), SourceEcheance.DateNotee), CalculEcheance.Pour(Fait, new(2026, 12, 1), 65_000, MilleParMois, null));
    }

    [Fact]
    public void Kilometrage_sans_assez_de_releves()
    {
        Releve[] unSeul = [new(Fait, 55_000)];
        Assert.Equal(new Echeance(null, SourceEcheance.Kilometrage), CalculEcheance.Pour(Fait, null, 65_000, unSeul, null));
        Assert.Equal(new Echeance(new(2026, 12, 1), SourceEcheance.Rythme), CalculEcheance.Pour(Fait, null, 65_000, unSeul, 6));
    }

    [Fact]
    public void Kilometrage_deja_atteint_ou_releves_inutilisables()
    {
        Assert.Equal(Fait, CalculEcheance.DateDuKilometrage(54_000, MilleParMois));
        Assert.Null(CalculEcheance.DateDuKilometrage(65_000, [new(Fait, 55_000), new(Fait.AddDays(5), 55_900)])); // trop proches
        Assert.Null(CalculEcheance.DateDuKilometrage(65_000, [new(Fait, 55_000), new(Fait.AddDays(90), 55_000)])); // n'a pas roulé
    }

    [Theory]
    [InlineData("Vidange + filtres (main d'œuvre, hors pièces)", "Vidange + filtres")]
    [InlineData("Diagnostic", "Diagnostic")]
    [InlineData(null, "Entretien")]
    public void Nom_court(string? service, string attendu) => Assert.Equal(attendu, CalculEcheance.NomCourt(service));
}

public class RepartitionAtelierTests
{
    private static readonly DateTimeOffset Jour = new(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(1));

    private static Disponible Personne(string nom, TypePoste prevu, int debut = 8, int fin = 18, params TypePoste[] sait) =>
        new(Guid.NewGuid(), nom, sait.Length == 0 ? [prevu] : sait, prevu, Jour.AddHours(debut), Jour.AddHours(fin));

    private static TravailAPlacer Travail(TypePoste poste, double debut, double fin, Guid? actuel = null, bool manuelle = false, bool dejaLa = false) =>
        new(Guid.NewGuid(), poste, Jour.AddHours(debut), Jour.AddHours(fin), actuel, manuelle, dejaLa);

    private static Placement Un(TravailAPlacer t, params Disponible[] equipe) => Assert.Single(RepartitionAtelier.Repartir([t], equipe));

    [Fact]
    public void Chacun_recoit_ce_qu_il_sait_faire()
    {
        var ali = Personne("Ali", TypePoste.Lavage);
        var karim = Personne("Karim", TypePoste.Mecanique);
        Assert.Equal(karim.Id, Un(Travail(TypePoste.Mecanique, 9, 10), ali, karim).EmployeId);
        Assert.Equal(ManqueEquipe.PersonneAuPoste, Un(Travail(TypePoste.Mecanique, 9, 10), ali).Manque);
    }

    [Fact]
    public void Deux_rendez_vous_en_meme_temps_vont_a_deux_personnes_puis_alerte()
    {
        var equipe = new[] { Personne("Ali", TypePoste.Lavage), Personne("Sami", TypePoste.Lavage) };
        var places = RepartitionAtelier.Repartir([Travail(TypePoste.Lavage, 9, 10), Travail(TypePoste.Lavage, 9.5, 10.5), Travail(TypePoste.Lavage, 9.5, 10)], equipe);
        Assert.Equal(2, places.Where(p => p.EmployeId is not null).Select(p => p.EmployeId).Distinct().Count());
        Assert.Equal(ManqueEquipe.TousOccupes, Assert.Single(places, p => p.EmployeId is null).Manque);
    }

    [Fact]
    public void Le_travail_va_au_moins_charge()
    {
        var equipe = new[] { Personne("Ali", TypePoste.Lavage), Personne("Sami", TypePoste.Lavage) };
        var places = RepartitionAtelier.Repartir(
            [Travail(TypePoste.Lavage, 8, 11), Travail(TypePoste.Lavage, 8, 9), Travail(TypePoste.Lavage, 11, 12)], equipe);
        Assert.Equal(places.Single(p => p.TravailId == places[2].TravailId).EmployeId, equipe.Single(e => places.Count(p => p.EmployeId == e.Id) == 2).Id);
        Assert.Equal(1, places.Take(2).Count(p => p.EmployeId == places[2].EmployeId));
    }

    [Fact]
    public void La_personne_prevue_au_poste_passe_avant_celle_qui_sait_aussi_le_faire()
    {
        var aussi = Personne("Ali", TypePoste.Lavage, sait: [TypePoste.Lavage, TypePoste.Detailing]);
        var prevue = Personne("Zied", TypePoste.Detailing);
        Assert.Equal(prevue.Id, Un(Travail(TypePoste.Detailing, 9, 12), aussi, prevue).EmployeId);
        Assert.Equal(aussi.Id, Un(Travail(TypePoste.Detailing, 9, 12), aussi).EmployeId);
    }

    [Fact]
    public void Personne_avant_l_arrivee_ni_apres_le_depart()
    {
        var matin = Personne("Ali", TypePoste.Lavage, 8, 13);
        Assert.Equal(ManqueEquipe.PersonneAuPoste, Un(Travail(TypePoste.Lavage, 14, 15), matin).Manque);
        var soir = Personne("Sami", TypePoste.Lavage, 12, 18);
        // Ali part à 13 h : le travail qui finit à 14 h va à Sami.
        Assert.Equal(soir.Id, Un(Travail(TypePoste.Lavage, 12, 14), matin, soir).EmployeId);
    }

    [Fact]
    public void Ce_qui_est_decide_ne_change_pas_sans_raison()
    {
        var ali = Personne("Ali", TypePoste.Lavage);
        var sami = Personne("Sami", TypePoste.Lavage);
        var charge = Travail(TypePoste.Lavage, 8, 12, sami.Id);
        var suite = Travail(TypePoste.Lavage, 12, 13, sami.Id);
        Assert.All(RepartitionAtelier.Repartir([charge, suite], [ali, sami]), p => Assert.Equal(sami.Id, p.EmployeId));
        // Sami n'est plus là : tout passe à Ali.
        Assert.All(RepartitionAtelier.Repartir([charge, suite], [ali]), p => Assert.Equal(ali.Id, p.EmployeId));
    }

    [Fact]
    public void Un_choix_a_la_main_est_garde_et_l_appli_place_les_autres_autour()
    {
        var ali = Personne("Ali", TypePoste.Lavage);
        var sami = Personne("Sami", TypePoste.Lavage);
        var auto = Travail(TypePoste.Lavage, 9, 10, ali.Id);
        var main = Travail(TypePoste.Lavage, 9.5, 10.5, ali.Id, manuelle: true);
        var places = RepartitionAtelier.Repartir([auto, main], [ali, sami]).ToDictionary(p => p.TravailId, p => p.EmployeId);
        Assert.Equal(ali.Id, places[main.Id]);
        Assert.Equal(sami.Id, places[auto.Id]);
    }

    [Fact]
    public void Les_voitures_deja_la_se_font_l_une_apres_l_autre()
    {
        var ali = Personne("Ali", TypePoste.Lavage);
        var places = RepartitionAtelier.Repartir([Travail(TypePoste.Lavage, 9, 10, dejaLa: true), Travail(TypePoste.Lavage, 9, 11, dejaLa: true)], [ali]);
        Assert.All(places, p => Assert.Equal(ali.Id, p.EmployeId));
    }
}
