using AounAuto.Domain.Achats;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Reparations;

namespace AounAuto.Tests.Domain;

public class DevisTests
{
    private static readonly DateTimeOffset Le = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Jour = new(2026, 12, 23);

    private static SaisieLigneDevis Piece(decimal quantite, decimal? prix) => new(TypeLigneDevis.Piece, null, "Plaquettes avant", quantite, prix);
    private static SaisieLigneDevis Heures(decimal heures, decimal? prix) => new(TypeLigneDevis.MainOeuvre, null, "Main-d'œuvre", heures, prix);

    private static Devis Envoye()
    {
        var d = Devis.Creer(Guid.NewGuid(), "Plaquettes usées", [Piece(1, 120m), Heures(1.5m, 30m)], "Karim", Le);
        d.Soumettre(Le);
        d.Valider(7, "Oussama", Jour, Le);
        return d;
    }

    [Fact]
    public void Total_somme_des_lignes_au_millime()
    {
        var d = Devis.Creer(Guid.NewGuid(), "Frein", [Piece(2, 45.555m), Heures(1.5m, 30m)], "Karim", Le);
        Assert.Equal(136.110m, d.Total);
        Assert.Equal([1, 2], d.Lignes.Select(l => l.Ordre));
    }

    [Fact]
    public void Un_prix_manquant_bloque_la_validation_mais_pas_le_brouillon()
    {
        var d = Devis.Creer(Guid.NewGuid(), "Frein", [Piece(1, null)], "Karim", Le);
        Assert.False(d.Complet);
        Assert.Contains("Plaquettes avant", Assert.Throws<ArgumentException>(() => d.Soumettre(Le)).Message);
        Assert.Throws<ArgumentException>(() => d.Valider(7, "Oussama", Jour, Le));
        Assert.Null(d.Jeton);
    }

    [Fact]
    public void Un_devis_envoye_ne_change_plus_sauf_en_le_reprenant()
    {
        var d = Envoye();
        var ancien = d.Jeton;
        Assert.Equal(32, ancien!.Length);
        Assert.Throws<InvalidOperationException>(() => d.Modifier("Autre", [Piece(1, 1m)]));
        d.Reprendre();
        Assert.Equal((StatutDevis.APreparer, null, null), (d.Statut, d.Jeton, d.ValidePar));
        d.Modifier("Autre", [Piece(1, 90m)]);
        d.Valider(7, "Oussama", Jour, Le);
        Assert.NotEqual(ancien, d.Jeton);
    }

    [Fact]
    public void Modifier_un_devis_a_valider_redemande_la_validation()
    {
        var d = Devis.Creer(Guid.NewGuid(), "Frein", [Piece(1, 100m)], "Karim", Le);
        d.Soumettre(Le);
        d.Modifier("Frein", [Piece(1, 80m)]);
        Assert.Equal(StatutDevis.APreparer, d.Statut);
    }

    [Fact]
    public void Apres_la_date_limite_le_client_ne_peut_plus_accepter()
    {
        var d = Envoye();
        Assert.False(d.Expire(Jour.AddDays(7)));
        Assert.True(d.Expire(Jour.AddDays(8)));
        Assert.Throws<InvalidOperationException>(() => d.Repondre(true, null, null, Jour.AddDays(8), Le));
        d.Prolonger(3, Jour.AddDays(8));
        d.Repondre(true, null, null, Jour.AddDays(8), Le);
        Assert.Equal(StatutDevis.Accepte, d.Statut);
        Assert.Throws<InvalidOperationException>(() => d.Repondre(false, null, null, Jour, Le));
    }

    [Fact]
    public void Taux_et_marge_ne_servent_qu_une_fois_confirmes()
    {
        var produit = Produit.Creer("Filtre", 1, UniteProduit.Piece, Le);
        MouvementStock.Appliquer(produit, TypeMouvement.Correction, 2, 10m, null, null, "inventaire", Guid.NewGuid(), Le);
        var reglages = new ReglagesGarage { TauxMainOeuvreHoraire = 35m, MargePieces = 30m };

        Assert.Equal((null, OriginePrix.ASaisir), PrixConseilles.Piece(produit, reglages));
        Assert.Null(PrixConseilles.HeureMainOeuvre(reglages));

        reglages.TarifsDevisConfirmesLe = Le;
        Assert.Equal((13m, OriginePrix.CoutPlusMarge), PrixConseilles.Piece(produit, reglages));
        Assert.Equal(35m, PrixConseilles.HeureMainOeuvre(reglages));

        // Le prix de vente écrit sur la fiche passe avant le calcul.
        produit.Modifier("Filtre", 1, null, null, null, UniteProduit.Piece, 18m, null, null, null, true);
        Assert.Equal((18m, OriginePrix.FicheProduit), PrixConseilles.Piece(produit, reglages));
    }
}
