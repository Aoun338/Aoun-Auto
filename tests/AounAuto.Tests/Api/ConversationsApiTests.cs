using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class ConversationsApiTests(BaseDeTestFixture baseDeTest)
{
    private async Task<Guid> Conversation(StatutConversation statut, TimeSpan ageDernierMessageClient, string? raison = null)
    {
        await using var db = baseDeTest.CreerContexte();
        var dernier = DateTimeOffset.UtcNow - ageDernierMessageClient;
        var conversation = new Conversation
        {
            Client = new Client { Telephone = $"+2169{Random.Shared.Next(1000000, 9999999)}", Nom = "Client test", CreeLe = dernier },
            Statut = statut,
            DernierMessageLe = dernier,
            DernierMessageClientLe = dernier,
            RaisonATraiter = raison,
        };
        db.Conversations.Add(conversation);
        db.Messages.Add(new MessageWhatsApp
        {
            ConversationId = conversation.Id, Sens = SensMessage.Entrant, Auteur = AuteurMessage.Client,
            Texte = "Bonjour", IdMeta = $"wamid.{Guid.NewGuid():N}", Le = dernier,
        });
        await db.SaveChangesAsync();
        return conversation.Id;
    }

    private static async Task<HttpClient> ClientGerant(ApiFactory factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await ApiFactory.ConnecterAsync(client, ApiFactory.TelephoneGerant));
        return client;
    }

    [Fact]
    public async Task Liste_a_traiter_d_abord()
    {
        var recente = await Conversation(StatutConversation.Agent, TimeSpan.FromSeconds(1));
        var aTraiter = await Conversation(StatutConversation.ATraiter, TimeSpan.FromHours(2), "réclamation");
        using var factory = new ApiFactory(baseDeTest);

        var liste = await (await ClientGerant(factory)).GetFromJsonAsync<JsonElement[]>("/api/gerant/conversations");

        var ids = liste!.Select(c => c.GetProperty("id").GetGuid()).ToList();
        Assert.True(ids.IndexOf(aTraiter) < ids.IndexOf(recente));
        var element = liste!.Single(c => c.GetProperty("id").GetGuid() == aTraiter);
        Assert.Equal("ATraiter", element.GetProperty("statut").GetString());
        Assert.Equal("réclamation", element.GetProperty("raisonATraiter").GetString());
        Assert.Equal("Bonjour", element.GetProperty("dernierMessage").GetString());
    }

    [Fact]
    public async Task Detail_avec_messages()
    {
        var id = await Conversation(StatutConversation.Agent, TimeSpan.FromMinutes(1));
        using var factory = new ApiFactory(baseDeTest);

        var detail = await (await ClientGerant(factory)).GetFromJsonAsync<JsonElement>($"/api/gerant/conversations/{id}");

        var message = Assert.Single(detail.GetProperty("messages").EnumerateArray());
        Assert.Equal("Bonjour", message.GetProperty("texte").GetString());
        Assert.Equal("Client", message.GetProperty("auteur").GetString());
    }

    [Fact]
    public async Task Reponse_du_gerant_envoyee_et_agent_en_pause()
    {
        var id = await Conversation(StatutConversation.ATraiter, TimeSpan.FromHours(1));
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await (await ClientGerant(factory)).PostAsJsonAsync($"/api/gerant/conversations/{id}/reponse",
            new { texte = "Bonjour, je vous appelle dans 5 minutes." });

        Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);
        await using var db = baseDeTest.CreerContexte();
        Assert.Equal(StatutConversation.Gerant, (await db.Conversations.SingleAsync(c => c.Id == id)).Statut);
        var envoye = await db.Messages.SingleAsync(m => m.ConversationId == id && m.Sens == SensMessage.Sortant);
        Assert.Equal(AuteurMessage.Gerant, envoye.Auteur);
        Assert.StartsWith("sim-", envoye.IdMeta);
    }

    [Fact]
    public async Task Reponse_apres_24h_409()
    {
        var id = await Conversation(StatutConversation.ATraiter, TimeSpan.FromHours(25));
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await (await ClientGerant(factory)).PostAsJsonAsync($"/api/gerant/conversations/{id}/reponse", new { texte = "Bonjour" });

        Assert.Equal(HttpStatusCode.Conflict, reponse.StatusCode);
        await using var db = baseDeTest.CreerContexte();
        Assert.False(await db.Messages.AnyAsync(m => m.ConversationId == id && m.Sens == SensMessage.Sortant));
    }

    [Fact]
    public async Task Reponse_vide_400()
    {
        var id = await Conversation(StatutConversation.ATraiter, TimeSpan.FromHours(1));
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await (await ClientGerant(factory)).PostAsJsonAsync($"/api/gerant/conversations/{id}/reponse", new { texte = "  " });

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    [Fact]
    public async Task Rendre_a_l_agent()
    {
        var id = await Conversation(StatutConversation.Gerant, TimeSpan.FromHours(1), "réclamation");
        using var factory = new ApiFactory(baseDeTest);

        var reponse = await (await ClientGerant(factory)).PostAsync($"/api/gerant/conversations/{id}/rendre-a-l-agent", null);

        Assert.Equal(HttpStatusCode.NoContent, reponse.StatusCode);
        await using var db = baseDeTest.CreerContexte();
        var conversation = await db.Conversations.SingleAsync(c => c.Id == id);
        Assert.Equal(StatutConversation.Agent, conversation.Statut);
        Assert.Null(conversation.RaisonATraiter);
    }

    [Fact]
    public async Task Employe_403()
    {
        using var factory = new ApiFactory(baseDeTest);
        const string telephone = "+21699000004";
        using (var scope = factory.Services.CreateScope())
        {
            var utilisateurs = scope.ServiceProvider.GetRequiredService<UserManager<Utilisateur>>();
            if (await utilisateurs.FindByNameAsync(telephone) is null)
            {
                var employe = new Utilisateur { UserName = telephone, PhoneNumber = telephone, NomAffiche = "Employé" };
                await utilisateurs.CreateAsync(employe);
                await utilisateurs.AddToRoleAsync(employe, Roles.Employe);
            }
        }
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await ApiFactory.ConnecterAsync(client, telephone));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/gerant/conversations")).StatusCode);
    }
}
