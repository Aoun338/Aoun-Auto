using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;
using AounAuto.Domain.Travail;
using AounAuto.Domain.Vidanges;

namespace AounAuto.Tests.Domain;

public class VidangeTests
{
    private static ValeursVidange Valeurs(decimal? litres = 4.5m, TypeFiltreHuile type = TypeFiltreHuile.Cartouche, string? norme = "RN17") => ValeursVidange.Creer(
        "5w-30", norme, litres, null, "L145", null, null, null, type, "douille de 27 mm", 25, "carré de 8 mm", 20, null, "Clé de 13 mm, seringue", null);

    private static FicheMoteur Fiche(ValeursVidange v) => FicheMoteur.Creer("Renault", "Clio V", "1.0 TCe", "H4D", TypeCarburant.Essence, 2019, null, v, null);

    private static VidangePassage Vidange(ValeursVidange v, bool air = false)
    {
        var vidange = VidangePassage.Creer(Guid.NewGuid());
        vidange.Choisir(Fiche(v), null, null, air, false, false);
        return vidange;
    }

    private static EtapeTravail Etape(string libelle, string? consigne = null, bool securite = false) =>
        EtapeTravail.Creer(9, TypePoste.Mecanique, "Vidange", libelle, consigne, securite, 10);

    [Fact]
    public void Les_etapes_prennent_les_valeurs_du_moteur()
    {
        var etapes = EtapesVidange.Personnaliser([Etape("Versée : {litres} de {huile}", "{outils}"), Etape("Bouchon : {couple-bouchon}"), Etape("Couvercle : {couvercle}")], Vidange(Valeurs()));
        // Pas encore comparé au carnet : la quantité n'est pas un ordre.
        Assert.Equal(["Versée : environ 4,5 L, à confirmer à la jauge de 5W-30 RN17", "Bouchon : 20 N·m", "Couvercle : douille de 27 mm"], etapes.Select(e => e.Libelle));
        Assert.Contains("seringue", etapes[0].Consigne);
        var verifiee = Fiche(Valeurs());
        verifiee.Verifier("Admin", DateTimeOffset.UtcNow);
        var sure = VidangePassage.Creer(Guid.NewGuid());
        sure.Choisir(verifiee, null, null, false, false, false);
        Assert.Equal("Versée : 4,5 L", EtapesVidange.Personnaliser([Etape("Versée : {litres}")], sure).Single().Libelle);
    }

    [Fact]
    public void Une_valeur_inconnue_renvoie_au_carnet()
    {
        var vidange = VidangePassage.Creer(Guid.NewGuid());
        vidange.Choisir(null, "Fiat Doblo 1.3", TypeCarburant.Diesel, false, false, false);
        Assert.Equal("Versée : la quantité du carnet, à la jauge", EtapesVidange.Personnaliser([Etape("Versée : {litres}")], vidange).Single().Libelle);
        Assert.Throws<ArgumentException>(() => vidange.Choisir(null, "Fiat Doblo", null, false, false, false));
        Assert.Throws<ArgumentException>(() => vidange.Choisir(null, " ", TypeCarburant.Diesel, false, false, false));
    }

    [Fact]
    public void Seules_les_etapes_utiles_a_la_voiture_restent()
    {
        EtapeTravail[] methode = [Etape("Air {filtre-air}"), Etape("Couvercle {couvercle}", null, true), Etape("Visser {filtre-visse}", null, true)];
        Assert.Equal("Couvercle douille de 27 mm", EtapesVidange.Personnaliser(methode, Vidange(Valeurs())).Single().Libelle);
        Assert.Equal(["Air référence à chercher au catalogue", "Visser douille de 27 mm"],
            EtapesVidange.Personnaliser(methode, Vidange(Valeurs(type: TypeFiltreHuile.Visse), air: true)).Select(e => e.Libelle));
        // Type inconnu : les deux façons sont montrées, celle qui ne va pas peut être écartée.
        Assert.All(EtapesVidange.Personnaliser(methode, Vidange(Valeurs(type: TypeFiltreHuile.Inconnu))), e => Assert.False(e.Securite));
    }

    [Fact]
    public void Une_quantite_loin_de_la_fiche_demande_de_relire()
    {
        var vidange = Vidange(Valeurs());
        var maintenant = DateTimeOffset.UtcNow;
        Assert.Contains("4,5 L", vidange.Remplir(2m, "5W-30", "L145", false, Guid.NewGuid(), "Karim", maintenant));
        Assert.False(vidange.Remplie);
        Assert.Throws<ArgumentException>(() => vidange.Remplir(null, "5W-30", "L145", true, Guid.NewGuid(), "Karim", maintenant));
        Assert.Null(vidange.Remplir(5m, "5W-30", "L145", false, Guid.NewGuid(), "Karim", maintenant));
        Assert.Null(vidange.Remplir(2m, "5W-30", "L145", true, Guid.NewGuid(), "Karim", maintenant));
    }

    [Fact]
    public void Une_fiche_changee_redevient_a_verifier()
    {
        var fiche = Fiche(Valeurs());
        fiche.Verifier("Sami", DateTimeOffset.UtcNow);
        fiche.Modifier("Renault", "Clio V", "1.0 TCe", "H4D", TypeCarburant.Essence, 2019, null, Valeurs(), "carnet", true);
        Assert.True(fiche.Verifiee);
        fiche.Modifier("Renault", "Clio V", "1.0 TCe", "H4D", TypeCarburant.Essence, 2019, null, Valeurs(3.1m), "carnet", true);
        Assert.False(fiche.Verifiee);
        Assert.Throws<ArgumentException>(() => Fiche(Valeurs(null)).Verifier("Sami", DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => Valeurs(45m));
    }

    [Fact]
    public void Un_point_vital_ne_peut_pas_etre_ecarte()
    {
        var point = PointControle.Creer("Vidange", "Bouchon serré", [TypePoste.Mecanique], 1, vidangeSeulement: true, vital: true);
        Assert.Empty(PointControle.Applicables([point], TypePoste.Mecanique, 10));
        Assert.Single(PointControle.Applicables([point], TypePoste.Mecanique, 9, vidange: true));
        var controle = ControleQualite.Demander(Guid.NewGuid(), "Karim", DateTimeOffset.UtcNow);
        Assert.Throws<ArgumentException>(() => controle.Enregistrer([point], [new SaisiePoint(0, ResultatPoint.NonApplicable, null)]));
        controle.Enregistrer([point], [new SaisiePoint(0, ResultatPoint.Conforme, null)]);
    }
}
