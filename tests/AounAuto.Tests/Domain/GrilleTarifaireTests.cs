using AounAuto.Domain.Catalogue;

namespace AounAuto.Tests.Domain;

public class GrilleTarifaireTests
{
    private static Service Lavage(decimal? prixUnique = null, bool forfait = true) =>
        new() { Id = 1, Categorie = Categorie.Lavage, Nom = "Lavage extérieur", PrixTtc = prixUnique, EstForfait = forfait };

    private static CategorieVehicule Berline(bool actif = true)
    {
        var c = CategorieVehicule.Creer("Berline", "berline", 3);
        c.Modifier("Berline", "berline", 3, actif);
        return c;
    }

    [Fact]
    public void Cellule_avec_prix_donne_ce_prix()
    {
        var berline = Berline();
        var tarif = TarifService.Prix(1, berline.Id, 45.5m);

        var resultat = GrilleTarifaire.Calculer(Lavage(), berline, [tarif]);

        Assert.Equal(StatutTarif.Prix, resultat.Statut);
        Assert.Equal(45.500m, resultat.PrixTtc);
    }

    [Fact]
    public void Sans_cellule_prix_a_confirmer_meme_si_le_service_a_un_prix_unique()
    {
        var resultat = GrilleTarifaire.Calculer(Lavage(prixUnique: 20m), Berline(), []);

        Assert.Equal(StatutTarif.AConfirmer, resultat.Statut);
        Assert.Null(resultat.PrixTtc);
    }

    [Fact]
    public void Cellule_sur_devis()
    {
        var berline = Berline();

        var resultat = GrilleTarifaire.Calculer(Lavage(), berline, [TarifService.SurDevisPour(1, berline.Id)]);

        Assert.Equal(StatutTarif.SurDevis, resultat.Statut);
        Assert.Null(resultat.PrixTtc);
    }

    [Fact]
    public void Service_sur_devis_reste_sur_devis()
    {
        var resultat = GrilleTarifaire.Calculer(Lavage(prixUnique: null, forfait: false), Berline(), []);

        Assert.Equal(StatutTarif.SurDevis, resultat.Statut);
    }

    [Fact]
    public void Categorie_inconnue_prix_a_confirmer()
    {
        var resultat = GrilleTarifaire.Calculer(Lavage(), null, [TarifService.Prix(1, 0, 30m)]);

        Assert.Equal(StatutTarif.AConfirmer, resultat.Statut);
    }

    [Fact]
    public void Categorie_inactive_prix_a_confirmer()
    {
        var berline = Berline(actif: false);

        var resultat = GrilleTarifaire.Calculer(Lavage(), berline, [TarifService.Prix(1, berline.Id, 30m)]);

        Assert.Equal(StatutTarif.AConfirmer, resultat.Statut);
    }

    [Fact]
    public void Ignore_les_cellules_d_un_autre_service()
    {
        var berline = Berline();

        var resultat = GrilleTarifaire.Calculer(Lavage(), berline, [TarifService.Prix(2, berline.Id, 30m)]);

        Assert.Equal(StatutTarif.AConfirmer, resultat.Statut);
    }

    [Fact]
    public void Prix_negatif_refuse()
    {
        Assert.Throws<ArgumentException>(() => TarifService.Prix(1, 1, -1m));
    }

    [Fact]
    public void Prix_arrondi_au_millime()
    {
        Assert.Equal(12.346m, TarifService.Prix(1, 1, 12.3456m).PrixTtc);
    }

    [Fact]
    public void Modifier_une_cellule_en_sur_devis_efface_le_prix()
    {
        var tarif = TarifService.Prix(1, 1, 30m);

        tarif.DefinirSurDevis();

        Assert.True(tarif.SurDevis);
        Assert.Null(tarif.PrixTtc);
    }

    [Fact]
    public void Categorie_sans_nom_refusee()
    {
        Assert.Throws<ArgumentException>(() => CategorieVehicule.Creer(" ", "berline", 1));
    }

    [Fact]
    public void Silhouette_inconnue_remplacee_par_berline()
    {
        Assert.Equal("berline", CategorieVehicule.Creer("Coupé", "fusee", 7).Silhouette);
    }
}
