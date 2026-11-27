using AounAuto.Infrastructure.WhatsApp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.Agent;

/// <summary>Traite en arrière-plan les conversations qui viennent de recevoir un message, une à la fois.</summary>
public sealed class TraitementConversations(FileMessagesEntrants file, IServiceScopeFactory scopes,
    ILogger<TraitementConversations> journal) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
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
}
