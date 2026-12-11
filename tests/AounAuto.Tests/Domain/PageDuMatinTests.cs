using AounAuto.Domain.Garage;
using AounAuto.Domain.Matin;

namespace AounAuto.Tests.Domain;

public class PageDuMatinTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 11, 8, 0, 0, TimeSpan.FromHours(1));

    private static DecisionDuJour D(SorteDecision sorte, int minutes = 0) =>
        new(sorte, sorte.ToString(), "Ouvrir", "/", Depuis: T0.AddMinutes(minutes));

    [Fact]
    public void Garde_les_deux_plus_urgentes_de_sortes_differentes()
    {
        var choisies = PageDuMatin.Choisir([D(SorteDecision.AEncaisser), D(SorteDecision.MessagesATraiter), D(SorteDecision.VoitureEnRetard, 5), D(SorteDecision.VoitureEnRetard, 1)]);

        Assert.Equal(new[] { SorteDecision.VoitureEnRetard, SorteDecision.MessagesATraiter }, choisies.Select(d => d.Sorte));
        Assert.Equal(T0.AddMinutes(1), choisies[0].Depuis); // la plus ancienne d'abord
    }

    [Fact]
    public void Complete_avec_la_meme_sorte_s_il_n_y_a_qu_elle()
    {
        var choisies = PageDuMatin.Choisir([D(SorteDecision.RdvAValider, 3), D(SorteDecision.RdvAValider, 2), D(SorteDecision.RdvAValider, 1)]);

        Assert.Equal(new[] { T0.AddMinutes(1), T0.AddMinutes(2) }, choisies.Select(d => d.Depuis!.Value));
    }

    [Fact]
    public void Aucune_candidate_aucune_decision() => Assert.Empty(PageDuMatin.Choisir([]));

    [Fact]
    public void Date_et_horaires_en_francais()
    {
        var reglages = new ReglagesGarage { Ouverture = new TimeOnly(8, 0), Fermeture = new TimeOnly(18, 30), JoursFermeture = [DayOfWeek.Sunday] };

        Assert.Equal("Vendredi 11 décembre", PageDuMatin.Date(new DateOnly(2026, 12, 11)));
        Assert.Equal("ouvert 8 h – 18 h 30", PageDuMatin.Horaires(reglages, new DateOnly(2026, 12, 11)));
        Assert.Equal("fermé aujourd'hui", PageDuMatin.Horaires(reglages, new DateOnly(2026, 12, 13)));
        Assert.Equal("240,500 DT", PageDuMatin.Montant(240.5m));
    }
}
