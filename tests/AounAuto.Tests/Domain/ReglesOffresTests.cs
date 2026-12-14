using AounAuto.Domain.Garage;
using AounAuto.Domain.Offres;
using AounAuto.Domain.RendezVous;

namespace AounAuto.Tests.Domain;

public class ReglesOffresTests
{
    private static readonly DateTimeOffset Maintenant = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private static Offre Carte() => new()
    {
        Nom = "Carte fidélité", Etat = EtatOffre.Active, Declencheur = TypeDeclencheur.CumulPassages,
        PosteDeclencheur = TypePoste.Lavage, NombrePassages = 5, Cadeau = TypeCadeau.PassageOffert,
        PosteCadeau = TypePoste.Lavage, Quantite = 1, MaxClients = 50,
    };

    private static Offre ApresDetailing() => new()
    {
        Nom = "3 lavages après un detailing", Etat = EtatOffre.Active, Declencheur = TypeDeclencheur.ApresPassage,
        PosteDeclencheur = TypePoste.Detailing, Cadeau = TypeCadeau.PassageOffert, PosteCadeau = TypePoste.Lavage, Quantite = 3,
    };

    private static PassageCompte Paye(TypePoste poste, decimal montant) => new(Guid.NewGuid(), poste, montant, Maintenant);

    [Fact]
    public void Cinquieme_lavage_paye_cree_un_bon()
    {
        Assert.Equal(1, ReglesOffres.BonsACreer(Carte(), Paye(TypePoste.Lavage, 20m), 4, true, Maintenant));
        Assert.Equal(0, ReglesOffres.BonsACreer(Carte(), Paye(TypePoste.Lavage, 20m), 3, true, Maintenant));
        Assert.Equal(1, ReglesOffres.BonsACreer(Carte(), Paye(TypePoste.Lavage, 20m), 9, true, Maintenant, bonsExistants: 1));
    }

    [Fact]
    public void Bons_existants_comptent_comme_les_tampons()
    {
        // 5e lavage payé de nouveau alors que son bon (déjà utilisé) existe toujours : pas de second bon.
        Assert.Equal(0, ReglesOffres.BonsACreer(Carte(), Paye(TypePoste.Lavage, 20m), 4, true, Maintenant, bonsExistants: 1));
        // Detailing corrigé alors qu'un des 3 lavages offerts est déjà utilisé : il n'en manque que 2.
        Assert.Equal(2, ReglesOffres.BonsACreer(ApresDetailing(), Paye(TypePoste.Detailing, 180m), 0, true, Maintenant, bonsExistants: 1));
    }

    [Fact]
    public void Lavage_offert_ne_compte_pas()
    {
        Assert.Equal(0, ReglesOffres.BonsACreer(Carte(), Paye(TypePoste.Lavage, 0m), 4, true, Maintenant));
        var passages = new[] { Paye(TypePoste.Lavage, 20m), Paye(TypePoste.Lavage, 0m), Paye(TypePoste.Lavage, 20m) };
        Assert.Equal(2, ReglesOffres.Tampons(Carte(), passages, 0));
    }

    [Fact]
    public void Lavage_remise_compte()
    {
        var passages = new[] { Paye(TypePoste.Lavage, 17m), Paye(TypePoste.Detailing, 180m) };
        Assert.Equal(1, ReglesOffres.Tampons(Carte(), passages, 0));
    }

    [Fact]
    public void Tampons_repartent_apres_un_bon()
    {
        var passages = Enumerable.Range(0, 7).Select(_ => Paye(TypePoste.Lavage, 20m)).ToList();
        Assert.Equal(2, ReglesOffres.Tampons(Carte(), passages, 1));
    }

    [Fact]
    public void Detailing_paye_donne_trois_lavages()
    {
        Assert.Equal(3, ReglesOffres.BonsACreer(ApresDetailing(), Paye(TypePoste.Detailing, 144m), 0, true, Maintenant));
        Assert.Equal(0, ReglesOffres.BonsACreer(ApresDetailing(), Paye(TypePoste.Lavage, 20m), 0, true, Maintenant));
    }

    [Fact]
    public void Carte_complete_le_51e_n_entre_pas()
    {
        Assert.False(ReglesOffres.PeutEntrer(Carte(), participants: 50, dejaInscrit: false));
        Assert.True(ReglesOffres.PeutEntrer(Carte(), participants: 50, dejaInscrit: true));
        Assert.True(ReglesOffres.PeutEntrer(Carte(), participants: 49, dejaInscrit: false));
        Assert.Equal(0, ReglesOffres.BonsACreer(Carte(), Paye(TypePoste.Lavage, 20m), 4, peutEntrer: false, Maintenant));
    }

    [Fact]
    public void Remise_20_pourcent_arrondie()
    {
        Assert.Equal(144.000m, ReglesOffres.MontantApres(TypeCadeau.Remise, 20m, 180m));
        Assert.Equal(28.335m, ReglesOffres.MontantApres(TypeCadeau.Remise, 15m, 33.335m));
        Assert.Equal(0m, ReglesOffres.MontantApres(TypeCadeau.PassageOffert, null, 20m));
    }

    [Fact]
    public void Offre_hors_dates_ou_pas_active_ne_cree_rien()
    {
        var enPause = Carte();
        enPause.Etat = EtatOffre.EnPause;
        Assert.Equal(0, ReglesOffres.BonsACreer(enPause, Paye(TypePoste.Lavage, 20m), 4, true, Maintenant));

        var finie = Carte();
        finie.FinLe = Maintenant.AddDays(-1);
        Assert.Equal(0, ReglesOffres.BonsACreer(finie, Paye(TypePoste.Lavage, 20m), 4, true, Maintenant));

        var pasCommencee = Carte();
        pasCommencee.DebutLe = Maintenant.AddDays(1);
        Assert.False(pasCommencee.EstEnCours(Maintenant));
    }

    [Fact]
    public void Remise_s_applique_au_poste_ou_a_tous()
    {
        var aid = new Offre { Cadeau = TypeCadeau.Remise, Pourcentage = 15m, PosteCadeau = null };
        Assert.True(ReglesOffres.SAppliqueAuPoste(aid, TypePoste.Mecanique));
        Assert.False(ReglesOffres.SAppliqueAuPoste(Carte(), TypePoste.Detailing));
    }

    [Fact]
    public void Mois_anniversaire_29_fevrier_annee_non_bissextile()
    {
        var (debut, fin) = ReglesOffres.MoisAnniversaire(new DateOnly(2000, 2, 29), 2027);
        Assert.Equal(HeureTunisie.Le(new DateOnly(2027, 2, 1), TimeOnly.MinValue), debut);
        Assert.Equal(HeureTunisie.Le(new DateOnly(2027, 3, 1), TimeOnly.MinValue), fin);
    }

    [Fact]
    public void Bon_disponible_seulement_non_utilise_et_non_expire()
    {
        var bon = new Bon { ExpireLe = Maintenant.AddDays(1) };
        Assert.True(bon.EstDisponible(Maintenant));
        Assert.False(bon.EstDisponible(Maintenant.AddDays(2)));
        bon.UtiliseLe = Maintenant;
        Assert.False(bon.EstDisponible(Maintenant));
    }
}
