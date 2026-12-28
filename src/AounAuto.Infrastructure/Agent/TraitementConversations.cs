using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.Agent;

/// <summary>
/// Traite en arrière-plan les conversations qui viennent de recevoir un message, une à la fois.
/// La file est en mémoire : au démarrage, les messages restés sans réponse à cause d'un arrêt y sont remis.
/// </summary>
public sealed class TraitementConversations(FileMessagesEntrants file, IServiceScopeFactory scopes, IConfiguration configuration,
    TimeProvider horloge, ILogger<TraitementConversations> journal) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (configuration.GetValue("Agent:RepriseAuDemarrage", true))
            await ReprendreAsync(stoppingToken);
        await foreach (var conversationId in file.Lecteur.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AgentWhatsApp>().TraiterAsync(conversationId, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                journal.LogError(e, "Traitement de la conversation {Conversation} impossible", conversationId);
            }
        }
    }

    /// <summary>
    /// Conversations tenues par l'agent dont le dernier message vient du client et n'a pas été traité.
    /// Au-delà de 24 h, WhatsApp refuse une réponse libre : elles ne sont pas reprises.
    /// </summary>
    private async Task ReprendreAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AounAutoDbContext>();
            var limite = horloge.GetUtcNow() - MessagesClient.FenetreReponse;
            var oubliees = await db.Conversations.AsNoTracking()
                .Where(c => c.Statut == StatutConversation.Agent && c.DernierMessageClientLe > limite)
                .Where(c => db.Messages.Any(m => m.ConversationId == c.Id && m.Sens == SensMessage.Entrant
                    && (c.DernierEntrantTraiteLe == null || m.RecuLe > c.DernierEntrantTraiteLe)
                    && !db.Messages.Any(s => s.ConversationId == c.Id && s.Sens == SensMessage.Sortant && s.RecuLe > m.RecuLe)))
                .OrderBy(c => c.DernierMessageClientLe).Select(c => c.Id).ToListAsync(ct);
            foreach (var id in oubliees)
                file.Ajouter(id);
            if (oubliees.Count > 0)
                journal.LogInformation("{Nombre} conversation(s) restée(s) sans réponse remise(s) en file", oubliees.Count);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            journal.LogError(e, "Reprise des conversations sans réponse impossible");
        }
    }
}
