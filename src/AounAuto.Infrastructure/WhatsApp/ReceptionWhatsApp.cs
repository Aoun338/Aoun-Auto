using System.Threading.Channels;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AounAuto.Infrastructure.WhatsApp;

/// <summary>File des conversations qui ont reçu un message et attendent l'agent.</summary>
public sealed class FileMessagesEntrants
{
    private readonly Channel<Guid> _file = Channel.CreateUnbounded<Guid>();

    public ChannelReader<Guid> Lecteur => _file.Reader;

    public void Ajouter(Guid conversationId) => _file.Writer.TryWrite(conversationId);
}

/// <summary>Enregistre un message entrant : crée le client et sa conversation au premier message.</summary>
public sealed class ReceptionWhatsApp(AounAutoDbContext db, TimeProvider horloge)
{
    private static readonly HashSet<string> MotsStop = new(StringComparer.OrdinalIgnoreCase) { "stop", "arrêt", "arret", "stop offres" };

    /// <returns>L'id de la conversation, ou null si ce message (même id Meta) est déjà enregistré.</returns>
    public async Task<Guid?> EnregistrerAsync(string telephoneE164, string? nom, string idMeta, string texte, DateTimeOffset le, CancellationToken ct)
    {
        // Deux premiers messages simultanés d'un nouveau client peuvent créer le client en même temps :
        // le second essai retrouve alors le client créé par l'autre.
        for (var essai = 1; ; essai++)
        {
            try
            {
                return await EssayerAsync(telephoneE164, nom, idMeta, texte, le, ct);
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg)
            {
                db.ChangeTracker.Clear();
                if (pg.ConstraintName?.Contains("IdMeta", StringComparison.OrdinalIgnoreCase) == true)
                    return null; // Meta a renvoyé le même message en parallèle : il est déjà enregistré.
                if (essai >= 3)
                    throw;
            }
        }
    }

    private async Task<Guid?> EssayerAsync(string telephoneE164, string? nom, string idMeta, string texte, DateTimeOffset le, CancellationToken ct)
    {
        if (await db.Messages.AnyAsync(m => m.IdMeta == idMeta, ct))
            return null;

        var client = await db.Clients.SingleOrDefaultAsync(c => c.Telephone == telephoneE164, ct);
        if (client is null)
        {
            client = new Client { Telephone = telephoneE164, Nom = nom, CreeLe = horloge.GetUtcNow() };
            db.Clients.Add(client);
        }
        else if (client.Nom is null && nom is not null)
        {
            client.Nom = nom;
        }
        // « STOP » : le client ne reçoit plus les offres (règle Meta pour les messages marketing) ni les demandes d'avis.
        if (MotsStop.Contains(texte.Trim()))
        {
            // « stop offres » vise seulement les offres.
            client.RefuseDemandesAvis |= !texte.Contains("offres", StringComparison.OrdinalIgnoreCase);
            if (client.AccepteOffres)
                (client.AccepteOffres, client.AccepteOffresLe) = (false, horloge.GetUtcNow());
        }

        var conversation = await db.Conversations.SingleOrDefaultAsync(c => c.ClientId == client.Id, ct);
        if (conversation is null)
        {
            conversation = new Conversation { Client = client, Statut = StatutConversation.Agent };
            db.Conversations.Add(conversation);
        }
        // Un message renvoyé en retard par Meta ne doit pas faire reculer la fenêtre de 24 h.
        if (conversation.DernierMessageLe < le)
            conversation.DernierMessageLe = le;
        if (conversation.DernierMessageClientLe is null || conversation.DernierMessageClientLe < le)
            conversation.DernierMessageClientLe = le;

        db.Messages.Add(new MessageWhatsApp
        {
            ConversationId = conversation.Id,
            Sens = SensMessage.Entrant,
            Auteur = AuteurMessage.Client,
            Texte = texte,
            IdMeta = idMeta,
            Le = le,
            RecuLe = horloge.GetUtcNow(),
        });

        await db.SaveChangesAsync(ct);
        return conversation.Id;
    }
}
