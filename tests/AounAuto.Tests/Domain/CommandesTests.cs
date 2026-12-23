using AounAuto.Domain.Achats;

namespace AounAuto.Tests.Domain;

public class CommandesTests
{
    private static readonly DateTimeOffset Le = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Moi = Guid.NewGuid();

    private static Produit Produit(decimal stock, decimal? seuil, decimal? habituelle = null, UniteProduit unite = UniteProduit.Piece)
    {
        var p = AounAuto.Domain.Achats.Produit.Creer("Filtre à huile", 2, unite, Le);
        p.Modifier("Filtre à huile", 2, "Mann", "W712", null, unite, null, seuil, null, null, true, habituelle);
        if (stock > 0)
            MouvementStock.Appliquer(p, TypeMouvement.Achat, stock, 10, null, null, null, Moi, Le);
        return p;
    }

    [Theory]
    [InlineData(1, 2, null, 3)] // remonte au double du seuil
    [InlineData(2, 2, null, 2)]
    [InlineData(0, 0, null, 1)] // seuil 0 : au moins une unité
    [InlineData(1, 2, 6d, 6)] // quantité habituelle
    [InlineData(0, 8, 4d, 12)] // plusieurs cartons : 8 laisserait le stock au seuil
    [InlineData(0.5, 1, null, 2)] // les pièces se commandent entières
    public void La_quantite_ramene_le_stock_au_dessus_du_seuil(double stock, double seuil, double? habituelle, double attendue)
    {
        var p = Produit((decimal)stock, (decimal)seuil, (decimal?)habituelle);
        Assert.Equal((decimal)attendue, QuantiteACommander.Pour(p));
        Assert.True(p.Quantite + QuantiteACommander.Pour(p) > p.SeuilMinimum);
    }

    [Fact]
    public void Un_liquide_garde_ses_decimales() =>
        Assert.Equal(1.5m, QuantiteACommander.Pour(Produit(0.5m, 1, null, UniteProduit.Litre)));

    [Fact]
    public void Une_quantite_habituelle_nulle_est_refusee() => Assert.Throws<ArgumentException>(() => Produit(0, 1, 0));

    private static CommandeFournisseur Commande(out LigneCommande ligne, decimal quantite = 4)
    {
        var c = CommandeFournisseur.Creer(Guid.NewGuid(), null, Le);
        ligne = c.Ajouter(Guid.NewGuid(), "Filtre à huile", quantite, 12.5m, true);
        return c;
    }

    [Fact]
    public void Sans_fournisseur_ou_vide_elle_ne_se_valide_pas()
    {
        var sans = CommandeFournisseur.Creer(null, null, Le);
        sans.Ajouter(null, "Plaquettes", 1, null, false);
        Assert.Throws<InvalidOperationException>(() => sans.Valider(Moi, Le));
        Assert.Throws<InvalidOperationException>(() => CommandeFournisseur.Creer(Guid.NewGuid(), null, Le).Valider(Moi, Le));
    }

    [Fact]
    public void Elle_part_seulement_apres_la_validation_et_ne_change_plus()
    {
        var c = Commande(out var l);
        Assert.Throws<InvalidOperationException>(() => c.MarquerEnvoyee(null, Moi, Le));
        c.Valider(Moi, Le);
        Assert.Throws<InvalidOperationException>(() => c.ModifierQuantite(l.Id, 9));
        Assert.Throws<InvalidOperationException>(() => c.Retirer(l.Id));
        Assert.Throws<InvalidOperationException>(() => c.Ajouter(null, "Bougie", 1, null, false));
        c.MarquerEnvoyee(new DateOnly(2026, 12, 26), Moi, Le);
        Assert.Equal(StatutCommande.Envoyee, c.Statut);
    }

    [Fact]
    public void Une_quantite_modifiee_a_la_main_ne_suit_plus_le_calcul()
    {
        var c = Commande(out var l);
        c.Recalculer(l.Id, 6);
        Assert.Equal(6, l.Quantite);
        c.ModifierQuantite(l.Id, 10);
        c.Recalculer(l.Id, 3);
        Assert.Equal(10, l.Quantite);
    }

    [Fact]
    public void La_reception_suit_les_achats_dans_les_deux_sens()
    {
        var c = Commande(out var l);
        c.Valider(Moi, Le);
        c.MettreAJourReception(new Dictionary<Guid, decimal> { [l.Id] = 1 }, Le);
        Assert.Equal(StatutCommande.RecueEnPartie, c.Statut);
        Assert.Throws<InvalidOperationException>(() => c.Annuler("Trop tard", Le));
        c.MettreAJourReception(new Dictionary<Guid, decimal> { [l.Id] = 5 }, Le);
        Assert.Equal((StatutCommande.Recue, 0m), (c.Statut, l.Reste));
        c.MettreAJourReception(new Dictionary<Guid, decimal>(), Le);
        Assert.Equal(StatutCommande.Validee, c.Statut); // jamais notée « envoyée »
        Assert.Null(c.TermineeLe);
    }

    [Fact]
    public void Le_message_donne_les_references_sans_les_prix()
    {
        var p = Produit(0, 2);
        var c = CommandeFournisseur.Creer(Guid.NewGuid(), null, Le);
        c.Ajouter(p.Id, p.Nom, 4, 12.5m, true);
        c.Annoter("Livraison au garage svp");
        var message = c.MessageFournisseur("Aoun Auto", new Dictionary<Guid, Produit> { [p.Id] = p });
        Assert.Contains("- 4 x Filtre à huile, Mann, réf. W712", message);
        Assert.Contains("Livraison au garage svp", message);
        Assert.DoesNotContain("DT", message);
        Assert.DoesNotContain("12,5", message);
    }
}
