using System.Net;
using System.Text;
using System.Text.Json;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.Extensions.Options;

namespace AounAuto.Tests.Infrastructure;

public class EnvoiWhatsAppMetaTests
{
    /// <summary>Faux serveur Meta : garde la requête reçue et renvoie la réponse prévue.</summary>
    private sealed class FauxMeta(HttpStatusCode statut, string reponse) : HttpMessageHandler
    {
        public HttpRequestMessage? Requete { get; private set; }
        public string? Corps { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requete = request;
            Corps = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(statut) { Content = new StringContent(reponse, Encoding.UTF8, "application/json") };
        }
    }

    private static readonly OptionsWhatsApp Options = new()
    {
        Simulation = false,
        IdNumero = "123456",
        Jeton = "jeton-meta",
        VersionGraph = "v23.0",
    };

    private static EnvoiWhatsAppMeta Envoi(FauxMeta meta) =>
        new(new HttpClient(meta), Microsoft.Extensions.Options.Options.Create(Options));

    [Fact]
    public async Task Envoie_le_bon_corps_et_jeton()
    {
        var meta = new FauxMeta(HttpStatusCode.OK, """{"messages":[{"id":"wamid.1"}]}""");

        await Envoi(meta).EnvoyerTexteAsync("+21653106714", "Bonjour", CancellationToken.None);

        Assert.Equal(HttpMethod.Post, meta.Requete!.Method);
        Assert.Equal("https://graph.facebook.com/v23.0/123456/messages", meta.Requete.RequestUri!.ToString());
        Assert.Equal("Bearer", meta.Requete.Headers.Authorization!.Scheme);
        Assert.Equal("jeton-meta", meta.Requete.Headers.Authorization.Parameter);
        var corps = JsonDocument.Parse(meta.Corps!).RootElement;
        Assert.Equal("whatsapp", corps.GetProperty("messaging_product").GetString());
        Assert.Equal("21653106714", corps.GetProperty("to").GetString());
        Assert.Equal("text", corps.GetProperty("type").GetString());
        Assert.Equal("Bonjour", corps.GetProperty("text").GetProperty("body").GetString());
    }

    [Fact]
    public async Task Renvoie_identifiant_meta()
    {
        var meta = new FauxMeta(HttpStatusCode.OK, """{"messages":[{"id":"wamid.42"}]}""");

        var id = await Envoi(meta).EnvoyerTexteAsync("+21653106714", "Bonjour", CancellationToken.None);

        Assert.Equal("wamid.42", id);
    }

    [Fact]
    public async Task Erreur_meta_levee()
    {
        var meta = new FauxMeta(HttpStatusCode.BadRequest, """{"error":{"message":"Recipient not allowed"}}""");

        var erreur = await Assert.ThrowsAsync<ErreurWhatsApp>(() =>
            Envoi(meta).EnvoyerTexteAsync("+21653106714", "Bonjour", CancellationToken.None));

        Assert.Equal("Recipient not allowed", erreur.Message);
    }

    [Fact]
    public async Task Modele_envoie_nom_langue_et_parametres()
    {
        var meta = new FauxMeta(HttpStatusCode.OK, """{"messages":[{"id":"wamid.modele"}]}""");

        var id = await Envoi(meta).EnvoyerModeleAsync("+21653106714", "voiture_prete", "fr",
            ["Sami", "123 TU 4567", "35,000"], CancellationToken.None);

        Assert.Equal("wamid.modele", id);
        var corps = JsonDocument.Parse(meta.Corps!).RootElement;
        Assert.Equal("template", corps.GetProperty("type").GetString());
        Assert.Equal("21653106714", corps.GetProperty("to").GetString());
        var modele = corps.GetProperty("template");
        Assert.Equal("voiture_prete", modele.GetProperty("name").GetString());
        Assert.Equal("fr", modele.GetProperty("language").GetProperty("code").GetString());
        var parametres = modele.GetProperty("components")[0].GetProperty("parameters").EnumerateArray()
            .Select(p => p.GetProperty("text").GetString()!).ToArray();
        Assert.Equal(["Sami", "123 TU 4567", "35,000"], parametres);
    }

    [Fact]
    public async Task Modele_avec_boutons_porte_les_charges()
    {
        var meta = new FauxMeta(HttpStatusCode.OK, """{"messages":[{"id":"wamid.boutons"}]}""");

        await Envoi(meta).EnvoyerModeleAvecBoutonsAsync("+21622791940", "alerte_rdv_gerant", "fr", ["Amira"],
            ["rdv:valider:1", "rdv:refuser:1"], CancellationToken.None);

        var composants = JsonDocument.Parse(meta.Corps!).RootElement.GetProperty("template").GetProperty("components");
        Assert.Equal(3, composants.GetArrayLength());
        Assert.Equal("body", composants[0].GetProperty("type").GetString());
        for (var i = 0; i < 2; i++)
        {
            var bouton = composants[i + 1];
            Assert.Equal("button", bouton.GetProperty("type").GetString());
            Assert.Equal("quick_reply", bouton.GetProperty("sub_type").GetString());
            Assert.Equal(i.ToString(), bouton.GetProperty("index").GetString());
            Assert.Equal("payload", bouton.GetProperty("parameters")[0].GetProperty("type").GetString());
        }
        Assert.Equal("rdv:refuser:1", composants[2].GetProperty("parameters")[0].GetProperty("payload").GetString());
    }

    [Fact]
    public async Task Parametres_de_modele_nettoyes_pour_meta()
    {
        var meta = new FauxMeta(HttpStatusCode.OK, """{"messages":[{"id":"wamid.1"}]}""");

        await Envoi(meta).EnvoyerModeleAsync("+21653106714", "rdv_confirme", "fr", ["12 rue X\r\n\tAriana      Tunis", "  "], CancellationToken.None);

        var parametres = JsonDocument.Parse(meta.Corps!).RootElement.GetProperty("template").GetProperty("components")[0].GetProperty("parameters");
        Assert.Equal("12 rue X Ariana Tunis", parametres[0].GetProperty("text").GetString());
        Assert.Equal("-", parametres[1].GetProperty("text").GetString());
    }

    [Fact]
    public async Task Page_html_d_erreur_devient_erreur_whatsapp()
    {
        var meta = new FauxMeta(HttpStatusCode.BadGateway, "<html>502 Bad Gateway</html>");

        await Assert.ThrowsAsync<ErreurWhatsApp>(() =>
            Envoi(meta).EnvoyerTexteAsync("+21653106714", "Bonjour", CancellationToken.None));
    }

    private sealed class ReseauCoupe : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("Connexion impossible");
    }

    [Fact]
    public async Task Reseau_coupe_devient_erreur_whatsapp()
    {
        var envoi = new EnvoiWhatsAppMeta(new HttpClient(new ReseauCoupe()), Microsoft.Extensions.Options.Options.Create(Options));

        await Assert.ThrowsAsync<ErreurWhatsApp>(() => envoi.EnvoyerTexteAsync("+21653106714", "Bonjour", CancellationToken.None));
    }
}
