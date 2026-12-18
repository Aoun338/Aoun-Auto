using AounAuto.Diagnostic.Domaine;
using AounAuto.Diagnostic.IA;

namespace AounAuto.Tests.Diagnostic;

public class DiagnosticDomaineTests
{
    [Theory]
    [InlineData("245 TU 1234", "245TU1234")]
    [InlineData("245 تونس 1234", "245TU1234")]
    [InlineData("rs-12345", "RS12345")]
    public void Plaque_normalisee(string saisie, string attendu) => Assert.Equal(attendu, Plaque.Normaliser(saisie));

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("1234567890123456")]
    public void Plaque_invalide(string saisie) => Assert.Null(Plaque.Normaliser(saisie));

    [Fact]
    public void Serie_de_la_plaque_seulement_pour_les_plaques_TU()
    {
        Assert.Equal(245, Plaque.Serie("245TU1234"));
        Assert.Null(Plaque.Serie("RS12345"));
    }

    [Fact]
    public void Vin_valide_donne_le_constructeur()
    {
        var vin = Vin.Lire("wvw zzz 1k z6w 123456");
        Assert.True(vin.FormatValide);
        Assert.Equal("WVWZZZ1KZ6W123456", vin.Vin);
        Assert.Equal("Volkswagen", vin.Constructeur);
        Assert.Equal("Europe", vin.PaysOuRegion);
    }

    [Theory]
    [InlineData("WVWZZZ1KZ6W12345")] // 16 caractères
    [InlineData("WVWZZZ1KZ6W12345O")] // lettre O interdite
    public void Vin_invalide(string saisie)
    {
        var vin = Vin.Lire(saisie);
        Assert.False(vin.FormatValide);
        Assert.NotNull(vin.Erreur);
    }

    [Fact]
    public void Constructeur_inconnu_reste_inconnu() => Assert.Null(Vin.Lire("XTA21099012345678").Constructeur);

    [Fact]
    public void Anonymiseur_retire_plaque_vin_telephone_et_courriel()
    {
        var texte = Anonymiseur.Nettoyer("Client 245TU1234, VIN VF1RFB00X56789012, tél. +216 22 791 940, mail a.b@exemple.tn", ["245TU1234"]);
        Assert.DoesNotContain("245TU1234", texte);
        Assert.DoesNotContain("56789012", texte);
        Assert.DoesNotContain("791", texte);
        Assert.DoesNotContain("@", texte);
        Assert.Contains("VF1RFB00X56", texte); // début du VIN gardé : constructeur et modèle, pas le numéro de série
    }

    private static Observation Obs(TypeObservation type, string texte) => new() { Type = type, Texte = texte };

    [Fact]
    public void Valeur_sans_source_remplacee_et_hypothese_sans_preuve_faible()
    {
        var reponse = new ReponseModele
        {
            Resume = "Test",
            Hypotheses =
            [
                new() { Composant = "Sonde lambda", Niveau = "forte", PreuvesPour = [],
                    Test = new() { Description = "Mesurer la tension", ValeurAttendue = "0,1 à 0,9 V" } },
                new() { Composant = "Fuite d'air", Niveau = "forte", PreuvesPour = ["P0171"],
                    Test = new() { Description = "Test fumigène", ValeurAttendue = "Aucune fumée", SourceValeur = "Méthode atelier" } },
            ],
        };
        var resultat = VerificationAnalyse.Verifier(reponse, [Obs(TypeObservation.CodeDefaut, "P0171")], "");
        Assert.Equal("faible", resultat.Hypotheses[0].Niveau);
        Assert.Equal(VerificationAnalyse.ValeurNonSourcee, resultat.Hypotheses[0].ValeurAttendue);
        Assert.False(resultat.Hypotheses[0].ValeurSourcee);
        Assert.Equal("forte", resultat.Hypotheses[1].Niveau);
        Assert.True(resultat.Hypotheses[1].ValeurSourcee);
        Assert.All(resultat.Hypotheses, h => Assert.StartsWith("Hypothèse technique", h.Statut));
        Assert.Equal(2, resultat.Controles.Count);
    }

    [Fact]
    public void Conclusion_refusee_sans_mesure_acceptee_avec()
    {
        var reponse = new ReponseModele { Resume = "x", ConclusionPossible = true, Conclusion = "Débitmètre HS" };
        var sans = VerificationAnalyse.Verifier(reponse, [Obs(TypeObservation.CodeDefaut, "P0101")], "");
        Assert.False(sans.ConclusionPossible);
        Assert.Null(sans.Conclusion);
        Assert.Contains(sans.Controles, c => c.StartsWith("Conclusion refusée"));

        var avec = VerificationAnalyse.Verifier(reponse, [Obs(TypeObservation.Mesure, "Débit d'air au ralenti")], "");
        Assert.True(avec.ConclusionPossible);
        Assert.Equal("Débitmètre HS", avec.Conclusion);
    }

    [Fact]
    public void Au_plus_cinq_hypotheses()
    {
        var reponse = new ReponseModele { Hypotheses = Enumerable.Range(1, 8).Select(i => new HypotheseModele { Composant = $"C{i}", PreuvesPour = ["x"] }).ToList() };
        Assert.Equal(VerificationAnalyse.HypothesesMaximum, VerificationAnalyse.Verifier(reponse, [], "").Hypotheses.Count);
    }

    [Fact]
    public void Reponse_illisible_sans_hypothese()
    {
        Assert.Null(VerificationAnalyse.Lire("pas de json"));
        Assert.Empty(VerificationAnalyse.Verifier(null, [], "").Hypotheses);
        Assert.NotNull(VerificationAnalyse.Lire("Voici : {\"resume\":\"ok\"} fin"));
    }

    [Fact]
    public void Avertissements_de_securite_par_mots_cles()
    {
        Assert.Contains(VerificationAnalyse.Securite("bruit au freinage", []), a => a.StartsWith("Freinage"));
        Assert.Contains(VerificationAnalyse.Securite("voyant ABS allumé", []), a => a.StartsWith("Freinage"));
        Assert.Empty(VerificationAnalyse.Securite("client absent, ralenti instable", []));
        Assert.Contains(VerificationAnalyse.Securite("Témoin airbag", []), a => a.StartsWith("Airbag"));
    }
}
