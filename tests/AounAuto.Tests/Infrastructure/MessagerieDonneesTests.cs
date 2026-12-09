using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Reglages;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Infrastructure;

[Collection("Base")]
public class MessagerieDonneesTests(BaseDeTestFixture baseDeTest)
{
    [Fact]
    public async Task Telephone_client_unique()
    {
        await using var db = baseDeTest.CreerContexte();
        db.Clients.Add(new Client { Telephone = "+21698000001", CreeLe = DateTimeOffset.UtcNow });
        db.Clients.Add(new Client { Telephone = "+21698000001", CreeLe = DateTimeOffset.UtcNow });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task IdMeta_unique()
    {
        await using var db = baseDeTest.CreerContexte();
        var client = new Client { Telephone = "+21698000002", CreeLe = DateTimeOffset.UtcNow };
        var conversation = new Conversation { Client = client, Statut = StatutConversation.Agent, DernierMessageLe = DateTimeOffset.UtcNow };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync();
        db.Messages.Add(NouveauMessage(conversation.Id, "wamid.double"));
        db.Messages.Add(NouveauMessage(conversation.Id, "wamid.double"));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Drapeau_agent_actif_par_defaut()
    {
        await using var db = baseDeTest.CreerContexte();

        var drapeau = await db.FonctionsActivables.SingleAsync(f => f.Cle == FonctionActivable.AgentWhatsApp);

        Assert.True(drapeau.Active);
    }

    private static MessageWhatsApp NouveauMessage(Guid conversationId, string idMeta) => new()
    {
        ConversationId = conversationId,
        Sens = SensMessage.Entrant,
        Auteur = AuteurMessage.Client,
        Texte = "Bonjour",
        IdMeta = idMeta,
        Le = DateTimeOffset.UtcNow,
    };
}
