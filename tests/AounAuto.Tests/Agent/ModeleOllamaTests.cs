using System.Net;
using System.Text;
using System.Text.Json;
using AounAuto.Infrastructure.Agent;

namespace AounAuto.Tests.Agent;

public class ModeleOllamaTests
{
    private sealed class FauxOllama(string reponse) : HttpMessageHandler
    {
        public string? Url { get; private set; }
        public JsonElement Corps { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri!.ToString();
            Corps = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement.Clone();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reponse, Encoding.UTF8, "application/json") };
        }
    }

    private static ModeleOllama Modele(FauxOllama faux) =>
        new(new HttpClient(faux), Microsoft.Extensions.Options.Options.Create(new OptionsAgent
        {
            UrlOllama = "http://localhost:11434",
            ModeleOllama = "llama3.1",
        }));

    private static readonly IReadOnlyList<MessageAgent> Historique =
    [
        new MessageUtilisateur("Prix du lavage ?"),
        new MessageAssistant(null, [new AppelOutil("a1", "catalogue", JsonSerializer.SerializeToElement(new { }))]),
        new ResultatsOutils([new ResultatOutil("a1", "{\"services\":[]}")]),
    ];

    [Fact]
    public async Task Ollama_envoie_outils_et_historique()
    {
        var faux = new FauxOllama("""{"message":{"role":"assistant","content":"35 DT"}}""");

        await Modele(faux).RepondreAsync("Consignes", Historique, OutilsAgent.Definitions, CancellationToken.None);

        Assert.Equal("http://localhost:11434/api/chat", faux.Url);
        Assert.Equal("llama3.1", faux.Corps.GetProperty("model").GetString());
        Assert.False(faux.Corps.GetProperty("stream").GetBoolean());
        var roles = faux.Corps.GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("role").GetString()!).ToArray();
        Assert.Equal(["system", "user", "assistant", "tool"], roles);
        var appel = faux.Corps.GetProperty("messages")[2].GetProperty("tool_calls")[0].GetProperty("function");
        Assert.Equal("catalogue", appel.GetProperty("name").GetString());
        var outil = faux.Corps.GetProperty("tools")[0];
        Assert.Equal("function", outil.GetProperty("type").GetString());
        Assert.Equal("catalogue", outil.GetProperty("function").GetProperty("name").GetString());
        Assert.Equal("object", outil.GetProperty("function").GetProperty("parameters").GetProperty("type").GetString());
    }

    [Fact]
    public async Task Ollama_lit_les_appels_d_outils()
    {
        var faux = new FauxOllama("""
            {"message":{"role":"assistant","content":"","tool_calls":[{"function":{"name":"passer_la_main","arguments":{"raison":"rdv"}}}]}}
            """);

        var reponse = await Modele(faux).RepondreAsync("Consignes", [new MessageUtilisateur("Un RDV demain ?")], OutilsAgent.Definitions, CancellationToken.None);

        var appel = Assert.Single(reponse.Appels);
        Assert.Equal("passer_la_main", appel.Nom);
        Assert.Equal("rdv", appel.Entree.GetProperty("raison").GetString());
        Assert.False(string.IsNullOrEmpty(appel.Id));
    }

    [Fact]
    public async Task Ollama_lit_le_texte()
    {
        var faux = new FauxOllama("""{"message":{"role":"assistant","content":"Bonjour !"}}""");

        var reponse = await Modele(faux).RepondreAsync("Consignes", [new MessageUtilisateur("Salut")], OutilsAgent.Definitions, CancellationToken.None);

        Assert.Equal("Bonjour !", reponse.Texte);
        Assert.Empty(reponse.Appels);
    }
}
