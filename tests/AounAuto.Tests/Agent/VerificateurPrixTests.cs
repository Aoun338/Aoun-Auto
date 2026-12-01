using AounAuto.Infrastructure.Agent;

namespace AounAuto.Tests.Agent;

public class VerificateurPrixTests
{
    private static readonly ArticleConnu[] Articles =
    [
        new("Lavage simple extérieur", 20m, 30),
        new("Lavage complet (intérieur + extérieur)", 35m, 60),
        new("Polissage complet (correction multi-étapes + protection)", 500m, 600),
        new("Nettoyage siège bébé", 15m, null),
        new("Traitement céramique", null, null),
    ];

    private static string? Verifier(string reponse, bool catalogue = true, bool voiture = false, params decimal[] montantsClient) =>
        VerificateurPrix.PremierProbleme(reponse, Articles, montantsClient, catalogue, voiture);

    [Theory]
    // Vu en vrai avec Ollama : 15 DT est le prix d'une option, pas celui du lavage.
    [InlineData("Le lavage simple extérieur coûte 15 DT.")]
    [InlineData("Lavage complet : 20 DT")]
    [InlineData("- Lavage simple extérieur : 35 DT\n- Lavage complet : 20 DT")]
    [InlineData("Lavage simple exterieur 20 DT, lavage complet 20 DT")]
    [InlineData("Traitement céramique : 500 DT")]
    [InlineData("Pour 15 DT, le lavage simple extérieur est à vous.")]
    [InlineData("Le lavage simple extérieur prend environ 15 minutes.")]
    [InlineData("Cela coûte 42 DT.")]
    public void Prix_ou_duree_d_un_autre_article_bloque(string reponse) => Assert.NotNull(Verifier(reponse));

    [Theory]
    [InlineData("Lavage simple extérieur : 20 DT (30 min)")]
    [InlineData("- Lavage simple extérieur : 20,000 DT\n- Lavage complet (intérieur + extérieur) : 35 DT\n- Nettoyage siège bébé : 15 DT")]
    [InlineData("Le polissage complet coûte 500 DT et dure 600 minutes.")]
    [InlineData("Nous sommes ouverts de 08:00 à 18:00.")]
    [InlineData("Cela coûte 35 DT.")]
    public void Bons_prix_acceptes(string reponse) => Assert.Null(Verifier(reponse));

    [Fact]
    public void Prix_juste_mais_catalogue_non_consulte_bloque() =>
        Assert.NotNull(Verifier("Lavage simple extérieur : 20 DT", catalogue: false));

    [Fact]
    public void Montant_de_la_voiture_accepte_seulement_si_ma_voiture_est_consultee()
    {
        Assert.Null(Verifier("Votre lavage complet : 47,500 DT", catalogue: false, voiture: true, 47.5m));
        Assert.NotNull(Verifier("Vous devez 47,500 DT", catalogue: true, voiture: false, 47.5m));
        Assert.NotNull(Verifier("Vous devez 51 DT", catalogue: false, voiture: true, 47.5m));
    }
}
