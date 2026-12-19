using System.Net;
using System.Text;
using System.Text.Json;
using AounAuto.Diagnostic.IA;
using Microsoft.Extensions.Options;

namespace AounAuto.Tests.Diagnostic;

public class OllamaDiagnosticTests
{
    private sealed class FauxOllama(HttpStatusCode statut, string reponse) : HttpMessageHandler
    {
        public string? Url { get; private set; }
        public JsonElement Corps { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri!.ToString();
            if (request.Content is not null)
                Corps = JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellationToken)).RootElement.Clone();
            return new HttpResponseMessage(statut) { Content = new StringContent(reponse, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class Fabrique(HttpMessageHandler gestionnaire) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(gestionnaire);
    }

    private static readonly IOptions<OptionsDiagnostic> Reglages = Options.Create(new OptionsDiagnostic { UrlOllama = "http://pc:11434/" });

    private static readonly DossierPreuves Dossier = new(
        [new ChampPreuve("Marque", "Peugeot", "confirmé par l'atelier", true, false)], "Ralenti instable", 150000,
        [new FaitPreuve("CodeDefaut", "P0300", null, null, "AvantReparation")], [], []);

    [Fact]
    public async Task Analyse_envoie_consignes_dossier_et_schema()
    {
        var faux = new FauxOllama(HttpStatusCode.OK, """{"message":{"role":"assistant","content":"{\"resume\":\"ok\"}"},"prompt_eval_count":900,"eval_count":120}""");
        var sortie = await new ModeleOllamaDiagnostic(new HttpClient(faux), Reglages).AnalyserAsync(Dossier, CancellationToken.None);

        Assert.Equal("http://pc:11434/api/chat", faux.Url);
        Assert.Equal("gemma4:e4b", faux.Corps.GetProperty("model").GetString());
        Assert.False(faux.Corps.GetProperty("stream").GetBoolean());
        Assert.Equal(JsonValueKind.Object, faux.Corps.GetProperty("format").ValueKind);
        var messages = faux.Corps.GetProperty("messages");
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Contains("P0300", messages[1].GetProperty("content").GetString());
        Assert.Equal("{\"resume\":\"ok\"}", sortie.Texte);
        Assert.Equal((900, 120, 0m), (sortie.JetonsEntree, sortie.JetonsSortie, sortie.CoutUsd));
    }

    [Fact]
    public async Task Carte_grise_envoie_l_image()
    {
        var faux = new FauxOllama(HttpStatusCode.OK, """{"message":{"content":"{}"}}""");
        await new ModeleOllamaDiagnostic(new HttpClient(faux), Reglages).LireCarteGriseAsync([1, 2, 3], "image/png", CancellationToken.None);
        Assert.Equal(Convert.ToBase64String([1, 2, 3]), faux.Corps.GetProperty("messages")[1].GetProperty("images")[0].GetString());
    }

    [Fact]
    public async Task Ollama_absent_donne_une_erreur_claire()
    {
        var faux = new FauxOllama(HttpStatusCode.NotFound, """{"error":"model 'gemma4:e4b' not found"}""");
        var erreur = await Assert.ThrowsAsync<ErreurModele>(() => new ModeleOllamaDiagnostic(new HttpClient(faux), Reglages).AnalyserAsync(Dossier, CancellationToken.None));
        Assert.Contains("Ollama", erreur.Message);
    }

    [Fact]
    public async Task Etat_liste_les_modeles_manquants()
    {
        var faux = new FauxOllama(HttpStatusCode.OK, """{"models":[{"name":"llama3.1:latest"}]}""");
        var etat = await new EtatOllama(new Fabrique(faux), Reglages).VerifierAsync(CancellationToken.None);
        Assert.True(etat.Joignable);
        Assert.Equal(["gemma4:e4b"], etat.ModelesManquants);

        var installe = new FauxOllama(HttpStatusCode.OK, """{"models":[{"name":"gemma4:e4b"}]}""");
        Assert.Empty((await new EtatOllama(new Fabrique(installe), Reglages).VerifierAsync(CancellationToken.None)).ModelesManquants);
    }

    [Fact]
    public async Task Etat_ollama_injoignable()
    {
        var etat = await new EtatOllama(new Fabrique(new FauxOllama(HttpStatusCode.InternalServerError, "")), Reglages).VerifierAsync(CancellationToken.None);
        Assert.False(etat.Joignable);
    }

    [Theory]
    [InlineData("llama3.1:latest", "llama3.1", true)]
    [InlineData("gemma4:e4b", "gemma4:e2b", false)]
    public void Meme_modele(string installe, string attendu, bool meme) => Assert.Equal(meme, EtatOllama.MemeModele(installe, attendu));
}
