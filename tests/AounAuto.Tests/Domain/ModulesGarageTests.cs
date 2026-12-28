using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Reglages;

namespace AounAuto.Tests.Domain;

public class ModulesGarageTests
{
    [Fact]
    public void Chaque_acces_sauf_l_atelier_depend_d_un_seul_interrupteur()
    {
        foreach (var droit in Modules.Tous.Where(m => m.Cle != Modules.Atelier))
            Assert.Single(ModulesGarage.Tous, e => e.Droits.Contains(droit.Cle));
        Assert.DoesNotContain(ModulesGarage.Tous, e => e.Droits.Contains(Modules.Atelier));
        Assert.Equal(ModulesGarage.Tous.Count, ModulesGarage.Tous.Select(e => e.Cle).Distinct().Count());
    }

    [Fact]
    public void Lavage_detailing_vidange_garde_le_poste_mecanique_sous_le_nom_vidange()
    {
        var etat = new EtatModules([ModulesGarage.Mecanique]);
        Assert.Equal([Categorie.Lavage, Categorie.Detailing, Categorie.Vidange], etat.Categories);
        Assert.Equal([TypePoste.Lavage, TypePoste.Detailing, TypePoste.Mecanique], etat.Postes);
        Assert.Equal("Vidange", etat.NomPoste(TypePoste.Mecanique));
        Assert.Equal(["Lavage", "Detailing", "Vidange"], etat.NomsActivites());
    }

    [Fact]
    public void Sans_vidange_ni_mecanique_le_poste_et_son_acces_disparaissent()
    {
        var etat = new EtatModules([ModulesGarage.Mecanique, ModulesGarage.Vidange]);
        Assert.DoesNotContain(TypePoste.Mecanique, etat.Postes);
        Assert.False(etat.DroitOuvert(Modules.AccesMecanique));
        Assert.True(etat.DroitOuvert(Modules.Postes));
    }

    [Fact]
    public void Achats_et_stock_ferme_tous_ses_acces()
    {
        var etat = new EtatModules([ModulesGarage.AchatsStock]);
        Assert.All(Modules.Tous, m => Assert.Equal(m.Groupe != Modules.GroupeAchats, etat.DroitOuvert(m.Cle)));
    }
}
