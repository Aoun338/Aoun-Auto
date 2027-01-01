using System.Text.Json;
using AounAuto.Domain.Vidanges;
using AounAuto.Infrastructure.Agent;

namespace AounAuto.Tests.Domain;

/// <summary>Ce qui entre dans une fiche trouvée par l'IA : jamais une valeur douteuse.</summary>
public class RechercheFicheTests
{
    private static readonly VoitureRecherchee Doblo = VoitureRecherchee.Creer("Fiat", "Doblo", "1.3 Multijet 95", TypeCarburant.Diesel, 2014);
    private const string Notice = "https://public.servicebox.peugeot.com/notice.pdf";

    private static ReleveFiche L(string valeur, string lien, bool meme = true) => new(DonneeFiche.Litres, valeur, lien, meme);

    private static FicheMoteur Assembler(params ReleveFiche[] releves) => AssemblageFiche.Assembler(Doblo, releves)!;

    [Fact]
    public void Un_document_du_constructeur_passe_avant_les_autres_sites()
    {
        var fiche = Assembler(L("4,8 L", "https://blog.example/a"), L("4,8", "https://forum.example/b"), L("3.2 litres", Notice));
        Assert.Equal((3.2m, NiveauSource.Constructeur), (fiche.Valeurs.Litres!.Value, fiche.Valeurs.NiveauLitres!.Value));
        Assert.False(fiche.Verifiee);
        Assert.Equal(3, fiche.SourcesLues.Count);
        Assert.Equal(NiveauSource.MemeMoteur, Assembler(L("3,2", Notice, meme: false)).Valeurs.NiveauLitres);
        Assert.Null(Assembler(L("3,2", Notice), L("3,9", "https://www.fiat.com/notice")).Valeurs.Litres);
    }

    [Fact]
    public void Sans_constructeur_il_faut_deux_sites_d_accord()
    {
        var seul = Assembler(L("3,2", "https://blog.example/a"), L("3,2", "https://blog.example/b"));
        Assert.Null(seul.Valeurs.Litres);
        Assert.Contains("Un seul site", seul.Valeurs.NoteLitres);
        var accord = Assembler(L("3,2", "https://blog.example/a"), L("3,0", "https://forum.example/b"));
        Assert.Equal((3.0m, NiveauSource.NonOfficiel), (accord.Valeurs.Litres!.Value, accord.Valeurs.NiveauLitres!.Value));
        var desaccord = Assembler(L("3,2", "https://blog.example/a"), L("4,5", "https://forum.example/b"));
        Assert.Null(desaccord.Valeurs.Litres);
        Assert.Contains("de 3,2 à 4,5 L", desaccord.Valeurs.NoteLitres);
    }

    [Fact]
    public void Huile_et_filtre_suivent_la_meme_prudence()
    {
        ReleveFiche R(DonneeFiche d, string v, string site) => new(d, v, $"https://{site}/x", true);
        var fiche = Assembler(R(DonneeFiche.Viscosite, "SAE 5w30", "a.example"), R(DonneeFiche.Viscosite, "5W-30", "b.example"),
            R(DonneeFiche.Norme, "9.55535-S1", "a.example"), R(DonneeFiche.FiltreHuile, "MISFAT L104", "a.example"));
        Assert.Equal(("5W-30", null, "L104"), (fiche.Valeurs.Viscosite, fiche.Valeurs.Norme, fiche.Valeurs.FiltreHuile));
        Assert.Null(Assembler(R(DonneeFiche.FiltreHuile, "L104", "a.example"), R(DonneeFiche.FiltreHuile, "L157", "b.example")).Valeurs.FiltreHuile);
        Assert.Null(AssemblageFiche.Assembler(Doblo, []));
        Assert.Null(AssemblageFiche.Assembler(Doblo, [L("45", "https://a.example/x"), L("3,2", "javascript:alert(1)")]));
    }

    [Fact]
    public void Le_nom_de_domaine_decide_du_site_officiel()
    {
        Assert.True(AssemblageFiche.EstConstructeur("https://cdn.group.renault.com/x.pdf"));
        Assert.False(AssemblageFiche.EstConstructeur("https://renault.com.example.org/x"));
        Assert.False(AssemblageFiche.EstConstructeur("https://faux-renault.com/x"));
    }

    [Fact]
    public void Un_lien_invente_par_l_ia_est_jete()
    {
        var resultat = JsonDocument.Parse("""{"type":"web_search_tool_result","content":[{"url":"https://site.example/huile?a=1&b=2","title":"x"}]}""").RootElement;
        var vus = RechercheFicheClaude.Liens(resultat).ToHashSet();
        var entree = JsonDocument.Parse("""
            {"valeurs":[{"donnee":"Litres","valeur":"3,2","lien":"https://site.example/huile?a=1&b=2","meme_voiture":true},
                        {"donnee":"Litres","valeur":"3,2","lien":"https://jamais-vu.example/","meme_voiture":true},
                        {"donnee":"Puissance","valeur":"95","lien":"https://site.example/huile?a=1&b=2","meme_voiture":true}]}
            """).RootElement;
        Assert.Equal("3,2", Assert.Single(RechercheFicheClaude.Releves(entree, vus)).Valeur);
    }
}
