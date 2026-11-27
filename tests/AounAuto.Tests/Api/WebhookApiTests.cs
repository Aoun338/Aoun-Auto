using System.Net;
using System.Security.Cryptography;
using System.Text;
using AounAuto.Domain.Messagerie;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class WebhookApiTests(BaseDeTestFixture baseDeTest)
{
    /// <summary>Corps envoyé par Meta pour un message texte entrant.</summary>
    public static string CorpsMessage(string numeroSansPlus, string idMeta, string texte, string nom = "Sami") => $$$"""
        {"object":"whatsapp_business_account","entry":[{"id":"1","changes":[{"field":"messages","value":{
          "messaging_product":"whatsapp","metadata":{"phone_number_id":"123"},
          "contacts":[{"profile":{"name":"{{{nom}}}"},"wa_id":"{{{numeroSansPlus}}}"}],
          "messages":[{"from":"{{{numeroSansPlus}}}","id":"{{{idMeta}}}","timestamp":"1764270000","type":"text","text":{"body":"{{{texte}}}"}}]}}]}]}
        """;

    public static async Task<HttpResponseMessage> PosterAsync(HttpClient client, string corps, string? signature = null)
    {
        var requete = new HttpRequestMessage(HttpMethod.Post, "/api/whatsapp/webhook")
        {
            Content = new StringContent(corps, Encoding.UTF8, "application/json"),
        };
        requete.Headers.Add("X-Hub-Signature-256", signature ?? Signer(corps));
        return await client.SendAsync(requete);
    }

    public static string Signer(string corps) =>
        "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(ApiFactory.SecretAppWhatsApp), Encoding.UTF8.GetBytes(corps)));

    [Fact]
    public async Task Verification_jeton_correct_renvoie_challenge()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await factory.CreateClient().GetAsync(
            $"/api/whatsapp/webhook?hub.mode=subscribe&hub.verify_token={ApiFactory.JetonVerificationWhatsApp}&hub.challenge=12345");

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal("12345", await reponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Verification_jeton_faux_403()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await factory.CreateClient().GetAsync(
            "/api/whatsapp/webhook?hub.mode=subscribe&hub.verify_token=faux&hub.challenge=12345");

        Assert.Equal(HttpStatusCode.Forbidden, reponse.StatusCode);
    }

    [Fact]
    public async Task Signature_fausse_401_rien_enregistre()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await PosterAsync(factory.CreateClient(), CorpsMessage("21698100001", "wamid.sig", "Bonjour"), "sha256=00");

        Assert.Equal(HttpStatusCode.Unauthorized, reponse.StatusCode);
        await using var db = baseDeTest.CreerContexte();
        Assert.False(await db.Messages.AnyAsync(m => m.IdMeta == "wamid.sig"));
    }

    [Fact]
    public async Task Message_texte_cree_client_et_conversation()
    {
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await PosterAsync(factory.CreateClient(), CorpsMessage("21698100002", "wamid.cree", "Combien le lavage ?", "Amira"));

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        await using var db = baseDeTest.CreerContexte();
        var client = await db.Clients.SingleAsync(c => c.Telephone == "+21698100002");
        Assert.Equal("Amira", client.Nom);
        var conversation = await db.Conversations.SingleAsync(c => c.ClientId == client.Id);
        Assert.NotNull(conversation.DernierMessageClientLe);
        var message = await db.Messages.SingleAsync(m => m.IdMeta == "wamid.cree");
        Assert.Equal(conversation.Id, message.ConversationId);
        Assert.Equal(SensMessage.Entrant, message.Sens);
        Assert.Equal("Combien le lavage ?", message.Texte);
    }

    [Fact]
    public async Task Meme_message_deux_fois_un_seul_enregistrement()
    {
        using var factory = new ApiFactory(baseDeTest);
        var client = factory.CreateClient();
        var corps = CorpsMessage("21698100003", "wamid.double", "Bonjour");

        Assert.Equal(HttpStatusCode.OK, (await PosterAsync(client, corps)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PosterAsync(client, corps)).StatusCode);

        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(1, await db.Messages.CountAsync(m => m.IdMeta == "wamid.double"));
    }

    [Fact]
    public async Task Reaction_ignoree()
    {
        using var factory = new ApiFactory(baseDeTest);
        const string corps = """
            {"object":"whatsapp_business_account","entry":[{"id":"1","changes":[{"field":"messages","value":{
              "messaging_product":"whatsapp","metadata":{"phone_number_id":"123"},
              "contacts":[{"profile":{"name":"Sami"},"wa_id":"21698100006"}],
              "messages":[{"from":"21698100006","id":"wamid.reaction","timestamp":"1764270000","type":"reaction",
                "reaction":{"message_id":"wamid.x","emoji":"👍"}}]}}]}]}
            """;

        Assert.Equal(HttpStatusCode.OK, (await PosterAsync(factory.CreateClient(), corps)).StatusCode);

        await using var db = baseDeTest.CreerContexte();
        Assert.False(await db.Messages.AnyAsync(m => m.IdMeta == "wamid.reaction"));
    }

    [Fact]
    public async Task Deux_premiers_messages_simultanes_d_un_nouveau_client_enregistres()
    {
        // Deux webhooks en parallèle pour un numéro jamais vu : aucun message ne doit être perdu.
        for (var essai = 0; essai < 5; essai++)
        {
            var numero = $"2169{Random.Shared.Next(1000000, 9999999)}";
            using var factory = new ApiFactory(baseDeTest);
            var client = factory.CreateClient();

            await Task.WhenAll(
                PosterAsync(client, CorpsMessage(numero, $"wamid.p1-{numero}", "Bonjour")),
                PosterAsync(client, CorpsMessage(numero, $"wamid.p2-{numero}", "Vous êtes ouverts ?")));

            await using var db = baseDeTest.CreerContexte();
            Assert.Equal(2, await db.Messages.CountAsync(m => m.IdMeta == $"wamid.p1-{numero}" || m.IdMeta == $"wamid.p2-{numero}"));
        }
    }

    [Fact]
    public async Task Message_recu_l_agent_repond_en_arriere_plan()
    {
        using var factory = new ApiFactory(baseDeTest);

        await PosterAsync(factory.CreateClient(), CorpsMessage("21698100005", "wamid.agent", "Bonjour"));

        await using var db = baseDeTest.CreerContexte();
        MessageWhatsApp? reponse = null;
        for (var i = 0; i < 50 && reponse is null; i++)
        {
            await Task.Delay(100);
            reponse = await db.Messages.AsNoTracking()
                .Where(m => m.Sens == SensMessage.Sortant && db.Conversations.Any(c => c.Id == m.ConversationId && c.Client.Telephone == "+21698100005"))
                .FirstOrDefaultAsync();
        }
        Assert.NotNull(reponse);
        Assert.Equal(ApiFactory.ReponseAgentTest, reponse.Texte);
        Assert.Equal(AuteurMessage.Agent, reponse.Auteur);
    }

    [Fact]
    public async Task Statut_de_livraison_ignore()
    {
        using var factory = new ApiFactory(baseDeTest);
        const string corps = """
            {"object":"whatsapp_business_account","entry":[{"id":"1","changes":[{"field":"messages","value":{
              "messaging_product":"whatsapp","metadata":{"phone_number_id":"123"},
              "statuses":[{"id":"wamid.statut","status":"delivered","recipient_id":"21698100004"}]}}]}]}
            """;

        var reponse = await PosterAsync(factory.CreateClient(), corps);

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        await using var db = baseDeTest.CreerContexte();
        Assert.False(await db.Clients.AnyAsync(c => c.Telephone == "+21698100004"));
    }
}
