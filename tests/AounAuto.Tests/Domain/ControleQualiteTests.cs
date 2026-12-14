using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;

namespace AounAuto.Tests.Domain;

public class ControleQualiteTests
{
    private static readonly DateTimeOffset Le = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    private static List<PointControle> Points()
    {
        var remise = PointControle.Creer("Remise au client", "Objets du client présents", [], 10);
        var exterieur = PointControle.Creer("Extérieur", "Vitres sans trace", [TypePoste.Lavage, TypePoste.Detailing], 20);
        var mecanique = PointControle.Creer("Mécanique", "Aucune fuite", [TypePoste.Mecanique], 30);
        typeof(PointControle).GetProperty(nameof(PointControle.Id))!.SetValue(remise, 1);
        typeof(PointControle).GetProperty(nameof(PointControle.Id))!.SetValue(exterieur, 2);
        typeof(PointControle).GetProperty(nameof(PointControle.Id))!.SetValue(mecanique, 3);
        return [remise, exterieur, mecanique];
    }

    [Fact]
    public void Liste_selon_le_poste_avec_les_points_communs()
    {
        var lavage = PointControle.Applicables(Points(), TypePoste.Lavage);
        var mecanique = PointControle.Applicables(Points(), TypePoste.Mecanique);

        Assert.Equal([1, 2], lavage.Select(p => p.Id));
        Assert.Equal([1, 3], mecanique.Select(p => p.Id));
    }

    [Fact]
    public void Point_inactif_ne_compte_plus()
    {
        var points = Points();
        points[1].Modifier("Extérieur", "Vitres sans trace", [TypePoste.Lavage], 20, actif: false);

        Assert.Equal([1], PointControle.Applicables(points, TypePoste.Lavage).Select(p => p.Id));
    }

    [Fact]
    public void Valider_demande_tous_les_points_conformes()
    {
        var applicables = PointControle.Applicables(Points(), TypePoste.Lavage);
        var controle = ControleQualite.Demander(Guid.NewGuid(), "Ali", Le);

        controle.Enregistrer(applicables, [new SaisiePoint(1, ResultatPoint.Conforme, null)]);
        var manque = Assert.Throws<ArgumentException>(() => controle.Valider(applicables, "Nour", null, Le));
        Assert.Contains("1 point", manque.Message);

        controle.Enregistrer(applicables, [new(1, ResultatPoint.Conforme, null), new(2, ResultatPoint.NonApplicable, null)]);
        controle.Valider(applicables, "Nour", null, Le);

        Assert.Equal(StatutControle.Valide, controle.Statut);
        Assert.Equal("Nour", controle.ControlePar);
    }

    [Fact]
    public void Defaut_renvoie_en_retouche_puis_nouveau_tour()
    {
        var applicables = PointControle.Applicables(Points(), TypePoste.Lavage);
        var controle = ControleQualite.Demander(Guid.NewGuid(), "Ali", Le);
        controle.Enregistrer(applicables, [new(1, ResultatPoint.Conforme, null), new(2, ResultatPoint.NonConforme, "Traces côté passager")]);

        Assert.Throws<ArgumentException>(() => controle.Valider(applicables, "Nour", null, Le));
        controle.DemanderRetouche("Nour", "Reprendre la vitre", Le);

        Assert.Equal(StatutControle.ARetoucher, controle.Statut);
        Assert.Equal("Traces côté passager", Assert.Single(controle.Defauts).Note);

        controle.Redemander("Ali", Le.AddMinutes(10));
        Assert.Equal(StatutControle.AControler, controle.Statut);
        Assert.Equal(2, controle.Tour);
    }

    [Fact]
    public void Retouche_sans_defaut_ni_remarque_refusee()
    {
        var controle = ControleQualite.Demander(Guid.NewGuid(), "Ali", Le);

        Assert.Throws<ArgumentException>(() => controle.DemanderRetouche("Nour", " ", Le));
    }

    [Fact]
    public void Point_hors_liste_refuse()
    {
        var applicables = PointControle.Applicables(Points(), TypePoste.Lavage);
        var controle = ControleQualite.Demander(Guid.NewGuid(), "Ali", Le);

        Assert.Throws<ArgumentException>(() => controle.Enregistrer(applicables, [new SaisiePoint(3, ResultatPoint.Conforme, null)]));
    }

    [Fact]
    public void Controle_valide_ne_change_plus()
    {
        var applicables = PointControle.Applicables(Points(), TypePoste.Mecanique);
        var controle = ControleQualite.Demander(Guid.NewGuid(), null, Le);
        controle.Enregistrer(applicables, [new(1, ResultatPoint.Conforme, null), new(3, ResultatPoint.Conforme, null)]);
        controle.Valider(applicables, "Nour", null, Le);

        Assert.Throws<InvalidOperationException>(() => controle.Enregistrer(applicables, []));
        Assert.Throws<InvalidOperationException>(() => controle.Redemander("Ali", Le));
    }

    [Fact]
    public void Acces_mecanique_valable_le_jour_meme_seulement()
    {
        var jour = new DateOnly(2026, 12, 14);
        var demande = DemandeAccesMecanique.Creer(Guid.NewGuid(), "Ali", "Karim absent", jour, Le);

        demande.Decider(true, "Sami", jour, Le);

        Assert.True(demande.OuvertLe(jour));
        Assert.False(demande.OuvertLe(jour.AddDays(1)));
        Assert.Throws<InvalidOperationException>(() => demande.Decider(false, "Sami", jour, Le));
        demande.Retirer("Sami", Le);
        Assert.False(demande.OuvertLe(jour));
    }

    [Fact]
    public void Demande_d_hier_ne_s_accepte_plus()
    {
        var jour = new DateOnly(2026, 12, 14);
        var demande = DemandeAccesMecanique.Creer(Guid.NewGuid(), "Ali", null, jour, Le);

        Assert.Throws<InvalidOperationException>(() => demande.Decider(true, "Sami", jour.AddDays(1), Le));
    }
}
