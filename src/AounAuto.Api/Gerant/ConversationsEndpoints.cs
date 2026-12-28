using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record ConversationResume(
    Guid Id, string? Client, string Telephone, StatutConversation Statut,
    string? DernierMessage, DateTimeOffset DernierMessageLe, string? RaisonATraiter, bool FenetreOuverte,
    bool DernierNonLivre = false);

public sealed record MessageDto(Guid Id, SensMessage Sens, AuteurMessage Auteur, string Texte, DateTimeOffset Le, string? EchecLivraison = null);

public sealed record ConversationDetail(ConversationResume Conversation, IReadOnlyList<MessageDto> Messages);

public sealed record ReponseGerant(string? Texte);

/// <summary>Boîte de réception WhatsApp du gérant.</summary>
public static class ConversationsEndpoints
{
    /// <summary>Règle Meta : réponse libre seulement dans les 24 h qui suivent le dernier message du client.</summary>
    public static readonly TimeSpan FenetreReponse = MessagesClient.FenetreReponse;

    public static IEndpointRouteBuilder MapConversations(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant/conversations").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Messages)).WithTags("Gérant");

        groupe.MapGet("", async (AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            var conversations = await db.Conversations.AsNoTracking().Include(c => c.Client)
                .OrderByDescending(c => c.DernierMessageLe).Take(200).ToListAsync(ct);
            var ids = conversations.Select(c => c.Id).ToList();
            var derniers = await db.Messages.AsNoTracking()
                .Where(m => ids.Contains(m.ConversationId))
                .GroupBy(m => m.ConversationId)
                .Select(g => g.OrderByDescending(m => m.Le).Select(m => new { m.ConversationId, m.Texte, NonLivre = m.EchecLivraison != null }).First())
                .ToDictionaryAsync(m => m.ConversationId, ct);

            return conversations
                .OrderBy(c => c.Statut == StatutConversation.ATraiter ? 0 : 1)
                .ThenByDescending(c => c.DernierMessageLe)
                .Select(c => Resume(c, derniers.GetValueOrDefault(c.Id)?.Texte, maintenant)
                    with { DernierNonLivre = derniers.GetValueOrDefault(c.Id)?.NonLivre == true })
                .ToList();
        });

        groupe.MapGet("/{id:guid}", async (Guid id, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var conversation = await db.Conversations.AsNoTracking().Include(c => c.Client).SingleOrDefaultAsync(c => c.Id == id, ct);
            if (conversation is null)
                return Results.NotFound();
            var messages = await db.Messages.AsNoTracking()
                .Where(m => m.ConversationId == id)
                .OrderByDescending(m => m.Le).Take(100)
                .Select(m => new MessageDto(m.Id, m.Sens, m.Auteur, m.Texte, m.Le, m.EchecLivraison))
                .ToListAsync(ct);
            messages.Reverse();
            return Results.Ok(new ConversationDetail(
                Resume(conversation, messages.LastOrDefault()?.Texte, horloge.GetUtcNow()), messages));
        });

        groupe.MapPost("/{id:guid}/reponse", async (Guid id, ReponseGerant reponse, AounAutoDbContext db,
            IEnvoiWhatsApp envoi, TimeProvider horloge, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(reponse.Texte))
                return Results.BadRequest(new { erreur = "Le message est vide." });
            var conversation = await db.Conversations.Include(c => c.Client).SingleOrDefaultAsync(c => c.Id == id, ct);
            if (conversation is null)
                return Results.NotFound();
            var maintenant = horloge.GetUtcNow();
            if (!FenetreOuverte(conversation, maintenant))
                return Results.Conflict(new
                {
                    erreur = "Le client n'a pas écrit depuis plus de 24 h : WhatsApp n'autorise qu'un modèle de message validé. Appelez-le ou attendez qu'il écrive.",
                });

            string? idMeta;
            try
            {
                idMeta = await envoi.EnvoyerTexteAsync(conversation.Client.Telephone, reponse.Texte.Trim(), ct);
            }
            catch (ErreurWhatsApp e)
            {
                return Results.Problem($"WhatsApp a refusé le message : {e.Message}", statusCode: StatusCodes.Status502BadGateway);
            }

            db.Messages.Add(new MessageWhatsApp
            {
                ConversationId = id,
                Sens = SensMessage.Sortant,
                Auteur = AuteurMessage.Gerant,
                Texte = reponse.Texte.Trim(),
                IdMeta = idMeta,
                Le = maintenant,
                RecuLe = maintenant,
            });
            // Le gérant a pris la main : l'agent se tait dans cette conversation.
            conversation.Statut = StatutConversation.Gerant;
            conversation.DernierMessageLe = maintenant;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        groupe.MapPost("/{id:guid}/rendre-a-l-agent", async (Guid id, AounAutoDbContext db, CancellationToken ct) =>
        {
            var conversation = await db.Conversations.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (conversation is null)
                return Results.NotFound();
            conversation.Statut = StatutConversation.Agent;
            conversation.RaisonATraiter = null;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    private static bool FenetreOuverte(Conversation c, DateTimeOffset maintenant) =>
        c.DernierMessageClientLe is { } dernier && maintenant - dernier < FenetreReponse;

    private static ConversationResume Resume(Conversation c, string? dernierMessage, DateTimeOffset maintenant) =>
        new(c.Id, c.Client.Nom, c.Client.Telephone, c.Statut, dernierMessage, c.DernierMessageLe, c.RaisonATraiter,
            FenetreOuverte(c, maintenant));
}
