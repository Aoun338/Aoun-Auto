using AounAuto.Domain.Achats;

namespace AounAuto.Tests.Domain;

public class AchatsTests
{
    private static readonly DateTimeOffset Le = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Moi = Guid.NewGuid();

    private static Achat Creer(IReadOnlyList<SaisieLigne> lignes, decimal timbre = 0, PayePar payePar = PayePar.Garage,
        ModePaiement mode = ModePaiement.EspecesCaisse, bool paye = true, Guid? employe = null, string? numero = "FA-1") =>
        Achat.Creer(null, new DateOnly(2026, 12, 14), numero, 1, lignes, timbre, null, payePar, employe, mode, paye, null, Moi, Le);

    [Fact]
    public void Les_totaux_separent_HT_TVA_et_timbre()
    {
        var achat = Creer([
            new SaisieLigne(null, "Huile 10W-40 5 L", 2, 45.500m, 19, 1.000m),
            new SaisieLigne(null, "Filtre à huile", 1, 12m, 7, 0),
        ], timbre: 1m);

        // (2 × 45,500 − 1) = 90,000 HT, TVA 19 % = 17,100 ; 12,000 HT, TVA 7 % = 0,840.
        Assert.Equal(102.000m, achat.TotalHt);
        Assert.Equal(17.940m, achat.TotalTva);
        Assert.Equal(120.940m, achat.TotalTtc);
        Assert.Equal(StatutAchat.AValider, achat.Statut);
        Assert.True(achat.SortDeLaCaisse);
    }

    [Fact]
    public void Le_taux_de_TVA_doit_etre_un_taux_tunisien()
    {
        var e = Assert.Throws<ArgumentException>(() => Creer([new SaisieLigne(null, "X", 1, 10, 20, 0)]));
        Assert.Contains("0, 7, 13 ou 19", e.Message);
    }

    [Fact]
    public void Paye_de_sa_poche_ne_peut_pas_sortir_de_la_caisse()
    {
        Assert.Throws<ArgumentException>(() => Creer([new SaisieLigne(null, "X", 1, 10, 19, 0)], payePar: PayePar.Proprietaire));
        var achat = Creer([new SaisieLigne(null, "X", 1, 10, 19, 0)], payePar: PayePar.Proprietaire, mode: ModePaiement.Carte);
        Assert.False(achat.SortDeLaCaisse);
    }

    [Fact]
    public void Paye_par_un_employe_demande_l_employe()
    {
        Assert.Throws<ArgumentException>(() => Creer([new SaisieLigne(null, "X", 1, 10, 19, 0)], payePar: PayePar.Employe, mode: ModePaiement.EspecesHorsCaisse));
        var id = Guid.NewGuid();
        Assert.Equal(id, Creer([new SaisieLigne(null, "X", 1, 10, 19, 0)], payePar: PayePar.Employe, mode: ModePaiement.EspecesHorsCaisse, employe: id).EmployeId);
    }

    [Fact]
    public void Une_facture_a_payer_plus_tard_ne_sort_pas_de_la_caisse()
    {
        var achat = Creer([new SaisieLigne(null, "X", 1, 10, 19, 0)], paye: false);
        Assert.False(achat.SortDeLaCaisse);
    }

    [Theory]
    [InlineData(" fa 2026/015 ", "FA2026/015")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Le_numero_de_facture_est_normalise(string? saisi, string? attendu) => Assert.Equal(attendu, Achat.NormaliserNumero(saisi));

    [Fact]
    public void Le_cout_moyen_pondere_suit_les_entrees()
    {
        var huile = Produit.Creer("Huile 10W-40", 1, UniteProduit.Litre, Le);
        MouvementStock.Appliquer(huile, TypeMouvement.Achat, 10, 9m, null, null, null, Moi, Le);
        MouvementStock.Appliquer(huile, TypeMouvement.Achat, 5, 12m, null, null, null, Moi, Le);

        Assert.Equal(15m, huile.Quantite);
        Assert.Equal(10m, huile.CoutMoyen); // (10 × 9 + 5 × 12) / 15
        Assert.Equal(150m, huile.Valeur);

        var sortie = MouvementStock.Appliquer(huile, TypeMouvement.Correction, -3, 0, null, null, "Fuite d'un bidon", Moi, Le);
        Assert.Equal(12m, huile.Quantite);
        Assert.Equal(10m, huile.CoutMoyen); // une sortie ne change pas le coût moyen
        Assert.Equal(12m, sortie.QuantiteApres);
        Assert.Equal(10m, sortie.CoutUnitaire);
    }

    [Fact]
    public void Une_correction_demande_un_motif()
    {
        var p = Produit.Creer("Filtre", 2, UniteProduit.Piece, Le);
        Assert.Throws<ArgumentException>(() => MouvementStock.Appliquer(p, TypeMouvement.Correction, 2, 0, null, null, " ", Moi, Le));
        Assert.Equal(0m, p.Quantite);
    }

    [Fact]
    public void Le_seuil_signale_un_stock_bas()
    {
        var p = Produit.Creer("Shampoing", 4, UniteProduit.Litre, Le);
        p.Modifier("Shampoing", 4, null, null, null, UniteProduit.Litre, null, 2m, null, null, true);
        MouvementStock.Appliquer(p, TypeMouvement.Achat, 2, 8m, null, null, null, Moi, Le);
        Assert.True(p.SousLeSeuil);
        MouvementStock.Appliquer(p, TypeMouvement.Achat, 1, 8m, null, null, null, Moi, Le);
        Assert.False(p.SousLeSeuil);
    }

    [Fact]
    public void Un_achat_annule_garde_son_motif_et_ne_s_annule_pas_deux_fois()
    {
        var achat = Creer([new SaisieLigne(null, "X", 1, 10, 19, 0)]);
        Assert.Throws<ArgumentException>(() => achat.Annuler("", Moi, Le));
        achat.Annuler("Saisi deux fois", Moi, Le);
        Assert.Equal(StatutAchat.Annule, achat.Statut);
        Assert.Throws<InvalidOperationException>(() => achat.Annuler("Encore", Moi, Le));
        Assert.Throws<InvalidOperationException>(() => achat.Valider(Moi, Le));
    }
}

public class RemboursementsTests
{
    private static readonly DateTimeOffset Le = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Moi = Guid.NewGuid();

    private static Achat AchatDePoche() => Achat.Creer(null, new DateOnly(2026, 12, 14), null, 1, [new SaisieLigne(null, "Huile", 1, 100m, 19, 0)],
        0, null, PayePar.Proprietaire, null, ModePaiement.Carte, true, null, Moi, Le);

    [Fact]
    public void Une_demande_passe_par_tous_ses_etats()
    {
        var d = DemandeRemboursement.Creer(AchatDePoche(), null, null, Moi, Le);
        Assert.Equal(119m, d.MontantDemande);
        Assert.Throws<InvalidOperationException>(() => d.Approuver(null, false, Moi, Le));
        d.Soumettre(Moi, Le);
        Assert.Throws<ArgumentException>(() => d.Approuver(120m, false, Moi, Le));
        d.Approuver(100m, true, Moi, Le);
        Assert.Throws<InvalidOperationException>(() => d.Approuver(100m, true, Moi, Le));
        d.Verser(30m);
        Assert.Equal(StatutRemboursement.PartiellementRemboursee, d.Statut);
        Assert.Throws<InvalidOperationException>(() => d.Refuser("Non", Moi, Le));
        Assert.Throws<ArgumentException>(() => d.Verser(70.001m));
        d.Verser(70m);
        Assert.Equal(StatutRemboursement.Remboursee, d.Statut);
        Assert.Throws<InvalidOperationException>(() => d.Verser(1m));
        d.AnnulerVersement(30m);
        Assert.Equal(StatutRemboursement.PartiellementRemboursee, d.Statut);
        Assert.Equal(30m, d.Reste);
        d.AnnulerVersement(70m);
        Assert.Equal(StatutRemboursement.Approuvee, d.Statut);
    }

    [Fact]
    public void Un_achat_paye_par_le_garage_ne_se_rembourse_pas()
    {
        var achat = Achat.Creer(null, new DateOnly(2026, 12, 14), null, 1, [new SaisieLigne(null, "Huile", 1, 10m, 19, 0)],
            0, null, PayePar.Garage, null, ModePaiement.Carte, true, null, Moi, Le);
        Assert.Throws<ArgumentException>(() => DemandeRemboursement.Creer(achat, null, null, Moi, Le));
    }

    [Fact]
    public void Un_reglement_s_annule_une_seule_fois_par_un_montant_inverse()
    {
        var r = Reglement.Creer(TypeReglement.PaiementFournisseur, Guid.NewGuid(), null, 50m, new DateOnly(2026, 12, 14), ModePaiement.EspecesCaisse,
            null, Moi, Le);
        Assert.True(r.SortDeLaCaisse);
        Assert.Throws<ArgumentException>(() => r.Annuler(null, new DateOnly(2026, 12, 14), Moi, Le));
        var annulation = r.Annuler("Erreur", new DateOnly(2026, 12, 14), Moi, Le);
        Assert.Equal(-50m, annulation.Montant);
        Assert.True(r.Annule);
        Assert.False(annulation.SortDeLaCaisse);
        Assert.Throws<InvalidOperationException>(() => r.Annuler("Encore", new DateOnly(2026, 12, 14), Moi, Le));
        Assert.Throws<InvalidOperationException>(() => annulation.Annuler("Encore", new DateOnly(2026, 12, 14), Moi, Le));
        Assert.Throws<ArgumentException>(() =>
            Reglement.Creer(TypeReglement.Remboursement, Guid.NewGuid(), null, 5m, new DateOnly(2026, 12, 14), ModePaiement.Carte, null, Moi, Le));
    }
}

public class ConsommationTests
{
    [Fact]
    public void La_ligne_de_la_categorie_remplace_la_ligne_generale_du_meme_produit()
    {
        var shampoing = Guid.NewGuid();
        var cire = Guid.NewGuid();
        var fiche = new[]
        {
            ConsommationService.Creer(1, shampoing, null, 0.1m, null),
            ConsommationService.Creer(1, shampoing, 4, 0.2m, null),
            ConsommationService.Creer(1, cire, 2, 0.05m, null),
        };
        var suv = ConsommationService.PourVoiture(fiche, 4);
        Assert.Equal(0.2m, Assert.Single(suv).QuantiteParVoiture);
        var berline = ConsommationService.PourVoiture(fiche, 2);
        Assert.Equal(2, berline.Count);
        Assert.Equal(0.1m, berline.Single(c => c.ProduitId == shampoing).QuantiteParVoiture);
        Assert.Equal(0.1m, Assert.Single(ConsommationService.PourVoiture(fiche, null)).QuantiteParVoiture);
        Assert.Throws<ArgumentException>(() => ConsommationService.Creer(1, cire, null, 0, null));
    }

    [Fact]
    public void Une_sortie_vers_une_voiture_ne_depasse_pas_le_stock()
    {
        var produit = Produit.Creer("Cire", 4, UniteProduit.Litre, DateTimeOffset.UtcNow);
        MouvementStock.Appliquer(produit, TypeMouvement.Achat, 1, 20m, null, null, null, Guid.NewGuid(), DateTimeOffset.UtcNow);
        Assert.Throws<ArgumentException>(() =>
            MouvementStock.Appliquer(produit, TypeMouvement.SortieVoiture, -1.5m, 0, null, null, null, Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() =>
            MouvementStock.Appliquer(produit, TypeMouvement.SortieVoiture, -0.5m, 0, null, null, null, Guid.NewGuid(), DateTimeOffset.UtcNow));
        var sortie = MouvementStock.Appliquer(produit, TypeMouvement.SortieVoiture, -0.5m, 0, null, null, null, Guid.NewGuid(), DateTimeOffset.UtcNow,
            Guid.NewGuid());
        Assert.Equal(20m, sortie.CoutUnitaire);
        Assert.Equal(0.5m, produit.Quantite);
    }
}
